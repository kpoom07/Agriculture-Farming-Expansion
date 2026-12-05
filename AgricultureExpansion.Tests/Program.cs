#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgricultureExpansion.Biosecurity;
using AgricultureExpansion.Core;
using AgricultureExpansion.Education;
using AgricultureExpansion.Farming;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Tests
{
    internal sealed class MockEconomyAdapter : IFarmEconomyAdapter
    {
        public bool IsAvailable => true;
        public float Money { get; set; } = 50000f;
        public List<(float Amount, string Key)> Transactions { get; } = new();

        public float GetPlayerMoney() => Money;

        public bool TrySpendMoney(float amount, string transactionKey, int gameDay, bool showNotification = true)
        {
            if (amount <= 0f) return true;
            if (Money < amount) return false;
            Money -= amount;
            Transactions.Add((amount, transactionKey));
            return true;
        }
    }

    internal sealed class MockWorldAdapter : IFarmWorldAdapter
    {
        public bool IsAvailable => true;
        public List<FarmBuildingSnapshot> Farms { get; } = new();
        public Dictionary<string, List<FarmEmployeeSnapshot>> StaffByAddr { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Dictionary<string, int>> StorageByAddr { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> StorageCapByAddr { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool StaffWorkingNow { get; set; } = true;

        public void AddStock(string addr, string itemId, int amount)
        {
            if (!StorageByAddr.TryGetValue(addr, out var dict))
            {
                dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                StorageByAddr[addr] = dict;
            }
            dict[itemId] = (dict.TryGetValue(itemId, out var cur) ? cur : 0) + amount;
        }

        public List<FarmBuildingSnapshot> GetPlayerFarms() => Farms;

        public List<FarmEmployeeSnapshot> GetEmployeesAtAddress(string addressKey)
            => StaffByAddr.TryGetValue(addressKey, out var list) ? list : new List<FarmEmployeeSnapshot>();

        public bool IsFarmActivelyStaffedNow(string addressKey, int currentHour, bool requireShift)
            => !requireShift || StaffWorkingNow;

        public int GetPhysicalItemStock(string addressKey, string itemId)
        {
            if (StorageByAddr.TryGetValue(addressKey, out var dict) && dict.TryGetValue(itemId, out var qty))
                return qty;
            return 0;
        }

        public int TryConsumePhysicalItemStock(string addressKey, string itemId, int amount)
        {
            if (amount <= 0) return 0;
            if (!StorageByAddr.TryGetValue(addressKey, out var dict) || !dict.TryGetValue(itemId, out var cur) || cur <= 0)
                return 0;

            int take = Math.Min(amount, cur);
            dict[itemId] = cur - take;
            return take;
        }

        public int TryDepositPhysicalItemStock(string addressKey, string itemId, int amount, float unitWholesalePrice)
        {
            if (amount <= 0) return 0;
            int cap = StorageCapByAddr.TryGetValue(addressKey, out var c) ? c : 1000;
            int currentTotal = StorageByAddr.TryGetValue(addressKey, out var dict) ? dict.Values.Sum() : 0;
            int space = Math.Max(0, cap - currentTotal);
            int deposit = Math.Min(amount, space);
            if (deposit > 0)
                AddStock(addressKey, itemId, deposit);
            return deposit;
        }

        public bool HasAllPhysicalInputs(string addressKey, IReadOnlyList<RecipeIngredient> ingredients)
        {
            foreach (var ing in ingredients)
            {
                if (GetPhysicalItemStock(addressKey, ing.ItemId) < ing.Quantity)
                    return false;
            }
            return true;
        }

        public bool TryConsumeAllPhysicalInputsAtomic(string addressKey, IReadOnlyList<RecipeIngredient> ingredients)
        {
            if (!HasAllPhysicalInputs(addressKey, ingredients))
                return false;

            foreach (var ing in ingredients)
                TryConsumePhysicalItemStock(addressKey, ing.ItemId, ing.Quantity);

            return true;
        }

        public CompatibilitySnapshot GetCompatibilityInfo() => new() { IsRLODetected = false, StatusSummary = "Vanilla Rules Active" };
    }

    internal sealed class MockEducationAdapter : IEducationAdapter
    {
        public bool IsRLOEducationDetected { get; set; }
        public string ProviderSummary => IsRLOEducationDetected ? "RLO Co-Existence" : "Standalone";
        public bool IsPlayerAtUniversityCampus { get; set; }
        public bool IsPlayerAtHomeComputer { get; set; }
    }

    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new Exception("ASSERTION FAILED: " + message);
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine($"[PASS] {name}");
                _passed++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FAIL] {name}: {ex.Message}");
                _failed++;
            }
        }

        public static int Main()
        {
            string modRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "AgricultureExpansion"));
            FarmConfigLoader.ClearCache();
            var config = FarmConfigLoader.LoadOrGetCached(modRoot);

            RunTest("1. ConfigLoader loads all crops, animals, recipes, equipment, balance", () =>
            {
                Assert(config.Crops.Count == 14, $"Expected 14 crops, got {config.Crops.Count}");
                Assert(config.Animals.Count == 6, $"Expected 6 animals, got {config.Animals.Count}");
                Assert(config.Recipes.Count == 14, $"Expected 14 recipes, got {config.Recipes.Count}");
                Assert(config.Equipment.Count == 23, $"Expected 23 equipment, got {config.Equipment.Count}");
                Assert(config.Courses.Count == 40, $"Expected 40 university courses, got {config.Courses.Count}");
                Assert(config.Degrees.Count == 4, $"Expected 4 bachelor degrees, got {config.Degrees.Count}");
                Assert(config.Balance.SchemaVersion == 1, "Expected balance schema version 1");
            });

            RunTest("2. POC A - Hydroponics consumes real seeds/water/nutrients and harvests Lettuce into storage", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "101|industrial_st";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "GreenWave Hydro",
                    Kind = FarmBusinessKind.HydroponicFarm,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "rack_1", EquipmentId = "hydroponic_rack", Kind = StationKind.CropStation },
                        new() { InstanceId = "wt_1", EquipmentId = "water_tank", Kind = StationKind.Support },
                        new() { InstanceId = "nt_1", EquipmentId = "nutrient_tank", Kind = StationKind.Support },
                        new() { InstanceId = "led_1", EquipmentId = "led_grow_light", Kind = StationKind.Support },
                        new() { InstanceId = "clim_1", EquipmentId = "climate_control", Kind = StationKind.Support },
                        new() { InstanceId = "stor_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage }
                    }
                });
                world.StaffByAddr[addr] = new List<FarmEmployeeSnapshot>
                {
                    new() { EmployeeId = "emp1", FullName = "Alice", HourlyWage = 24f, AssignedWeeklyHours = 40, IsWorkingNow = true }
                };

                // Without seeds, nothing plants
                coord.ProcessHourlyTick(save, 1, 8, 1.0f, true);
                var farm = save.Farms[0];
                var rack = farm.Stations[0];
                Assert(!rack.IsSeeded && rack.WorkState == StationWorkState.WaitingForInputs, "Rack should wait for seeds");

                // Add real seeds, water, nutrients
                world.AddStock(addr, "ba:itemname_lettuceseeds", 5);
                world.AddStock(addr, CropSimulationService.WaterItemId, 50);
                world.AddStock(addr, CropSimulationService.NutrientItemId, 50);

                // Run 72+ hours (3 days)
                int totalHarvested = 0;
                for (int h = 9; h < 90; h++)
                {
                    var s = coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, true);
                    totalHarvested += s.TotalHarvested;
                }

                Assert(totalHarvested > 0, "Expected lettuce harvest > 0");
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_lettuce") >= totalHarvested, "Lettuce must be deposited in physical storage");
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_lettuceseeds") < 5, "Real seeds must be consumed");
                Assert(world.GetPhysicalItemStock(addr, CropSimulationService.WaterItemId) < 50, "Real water must be consumed");
            });

            RunTest("3. Orchard Perennial Tree matures and regrows without consuming new saplings", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "202|orchard_rd";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "Indoor Apple Orchard",
                    Kind = FarmBusinessKind.Orchard,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "orch_1", EquipmentId = "orchard_planter", Kind = StationKind.OrchardStation },
                        new() { InstanceId = "stor_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage }
                    }
                });
                world.AddStock(addr, "ba:itemname_appleseeds", 4);
                world.AddStock(addr, CropSimulationService.WaterItemId, 200);
                world.AddStock(addr, CropSimulationService.FertilizerItemId, 200);

                int harvested = 0;
                for (int h = 0; h < 360; h++)
                {
                    harvested += coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, false).TotalHarvested;
                }

                var orch = save.Farms[0].Stations[0];
                Assert(orch.IsMaturePerennial, "Apple tree should become mature perennial");
                Assert(harvested >= 40, $"Expected multiple harvests from perennial regrowth, got {harvested}");
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_appleseeds") == 0, "Saplings consumed only once for initial planting");
            });

            RunTest("4. POC B - Livestock Chicken Coop & Dairy Cow & Meat Cow Butchery Rule", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "303|barn_way";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "Sunny Barn",
                    Kind = FarmBusinessKind.PoultryFarm,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "coop_1", EquipmentId = "chicken_pen", Kind = StationKind.LivestockPen },
                        new() { InstanceId = "meat_1", EquipmentId = "livestock_pen", Kind = StationKind.LivestockPen },
                        new() { InstanceId = "stor_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage }
                    }
                });
                coord.SyncWithNativeWorld(save, 1);

                var farm = save.Farms[0];
                var coop = farm.Stations.First(s => s.InstanceId == "coop_1");
                var meatPen = farm.Stations.First(s => s.InstanceId == "meat_1");

                Assert(coord.Livestock.TryPurchaseAnimals(farm, coop, "chicken", 4, econ, 1, out _), "Should buy 4 chickens");
                Assert(coord.Livestock.TryPurchaseAnimals(farm, meatPen, "meat_cow", 1, econ, 1, out _), "Should buy 1 meat cow");

                // Stock vanilla cornkernels as poultry feed + livestock feed + water
                world.AddStock(addr, "ba:itemname_cornkernels", 100);
                world.AddStock(addr, "agrifarm:itemname_livestockfeed", 100);
                world.AddStock(addr, "ba:itemname_water", 200);

                for (int h = 0; h < 200; h++)
                {
                    coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, false);
                }

                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_eggs") > 0, "Chickens must deposit real Eggs into storage");
                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_manure") > 0, "Livestock must produce Manure");
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_groundbeef") == 0, "Meat cow MUST NOT produce beef without a Butchery Station!");
            });

            RunTest("5. Processing Atomic Multi-Input Protection & Compost Loop", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "404|factory_blvd";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "Valley Creamery",
                    Kind = FarmBusinessKind.ProcessingFacility,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "past_1", EquipmentId = "pasteurizer_machine", Kind = StationKind.ProcessingMachine },
                        new() { InstanceId = "comp_1", EquipmentId = "compost_bin", Kind = StationKind.ProcessingMachine },
                        new() { InstanceId = "stor_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage }
                    }
                });
                coord.SyncWithNativeWorld(save, 1);

                var past = save.Farms[0].Stations.First(s => s.InstanceId == "past_1");
                Assert(coord.Processing.ConfigureMachineRecipe(past, "bottled_milk", out _), "Should set bottled_milk recipe");

                // Provide Milk ONLY (missing Empty Bottles) -> atomic check must NOT consume any Milk!
                world.AddStock(addr, "ba:itemname_milk", 20);
                coord.ProcessHourlyTick(save, 1, 8, 1.0f, false);
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_milk") == 20, "Milk must NOT be consumed when bottles are missing");

                // Now add Empty Bottles + Manure + Water
                world.AddStock(addr, "agrifarm:itemname_emptybottle", 10);
                world.AddStock(addr, "agrifarm:itemname_manure", 16);
                world.AddStock(addr, "ba:itemname_water", 10);

                for (int h = 9; h < 20; h++)
                    coord.ProcessHourlyTick(save, 1, h, 1.0f, false);

                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_bottledmilk") == 10, "Should deposit 10x Bottled Milk");
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_milk") == 10, "Should consume exactly 10x Milk");
                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_fertilizer") >= 4, "Compost Bin should convert Manure into Organic Fertilizer");
            });

            RunTest("6. POC C - Pest Risk Outbreak & Real Pest Control Spray Treatment", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "505|bio_ln";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "BioTest Farm",
                    Kind = FarmBusinessKind.GreenhouseFarm,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "rack_1", EquipmentId = "hydroponic_rack", Kind = StationKind.CropStation }
                    }
                });
                coord.SyncWithNativeWorld(save, 1);

                var farm = save.Farms[0];
                farm.CleanlinessScore = 25f;
                farm.PestRiskScore = 80f;

                var rng = new Random(42);
                bool outbreak = false;
                for (int d = 2; d <= 6 && !outbreak; d++)
                    outbreak = coord.Biosecurity.ProcessDailyBiosecurity(farm, d, 1.0f, true, rng);
                Assert(outbreak, "High risk + low cleanliness must trigger outbreak within a few days");
                Assert(farm.Stations[0].ActiveIssue != BiosecurityIssueType.None, "Station must have active biosecurity issue");
                Assert(farm.Alerts.Any(a => a.Severity == FarmAlertSeverity.Critical), "Critical alert must be raised");

                // Without spray, treatment fails
                Assert(!coord.Biosecurity.TryTreatStationIssue(farm, farm.Stations[0], world, out _), "Treatment must fail without spray");

                // Add spray and treat
                world.AddStock(addr, PestAndDiseaseService.PestControlItemId, 2);
                Assert(coord.Biosecurity.TryTreatStationIssue(farm, farm.Stations[0], world, out _), "Treatment must succeed with spray");
                Assert(farm.Stations[0].ActiveIssue == BiosecurityIssueType.None, "Issue must be cleared");
                Assert(world.GetPhysicalItemStock(addr, PestAndDiseaseService.PestControlItemId) == 1, "Exactly 1 spray consumed");
            });

            RunTest("7. Save/Load Roundtrip, Idempotent Tick Guard, Daily Upkeep & Repair", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "606|save_st";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "Persist Farm",
                    Kind = FarmBusinessKind.HydroponicFarm,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "rack_1", EquipmentId = "vertical_rack", Kind = StationKind.CropStation }
                    }
                });

                var d1 = coord.ProcessDailyTick(save, 5, true, false, 1.0f);
                Assert(d1.Processed && d1.TotalUpkeepCharged > 0f, "Daily upkeep must charge once");

                // Duplicate daily tick for same day must be ignored
                var d1Dup = coord.ProcessDailyTick(save, 5, true, false, 1.0f);
                Assert(!d1Dup.Processed && d1Dup.TotalUpkeepCharged == 0f, "Duplicate daily tick must be a no-op");

                // Repair damaged station
                save.Farms[0].Stations[0].Condition = 10f;
                Assert(coord.TryRepairStation(save.Farms[0], save.Farms[0].Stations[0], 5, out _), "Repair should succeed");
                Assert(save.Farms[0].Stations[0].Condition == 100f, "Condition restored to 100%");

                // Roundtrip JSON
                string json = FarmSaveManager.Serialize(save);
                var restored = FarmSaveManager.DeserializeAndMigrate(json);
                Assert(restored.SchemaVersion == 2 && restored.Farms.Count == 1 && restored.LastProcessedDay == 5, "Save/Load roundtrip mismatch");
            });

            RunTest("8. Section 23 - Dynamic AI Competitors, Shared Market Elasticity, Share & Bankruptcy", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();

                coord.Competitors.EnsureInitialized(save, 1);
                Assert(save.Competitors.Count == 6, $"Expected 6 competitor profiles, got {save.Competitors.Count}");
                Assert(save.MarketSnapshots.Count >= 8, "Expected tracked market products");

                // Simulate 5 days with player supplying 120 lettuce/day
                var playerSupply = new Dictionary<string, int> { ["ba:itemname_lettuce"] = 120 };
                for (int d = 1; d <= 5; d++)
                    coord.Competitors.ProcessDailyMarketAndCompetitors(save, d, true, 1.0f, playerSupply);

                var lettuceMarket = save.MarketSnapshots.First(m => m.ProductId == "ba:itemname_lettuce");
                Assert(lettuceMarket.PlayerDailySales > 0 && lettuceMarket.CompetitorDailySales > 0, "Both player and AI must compete for sales");
                Assert(Math.Abs((lettuceMarket.PlayerMarketSharePct + lettuceMarket.CompetitorMarketSharePct) - 100f) <= 0.5f, "Market share must sum to ~100%");

                // Force sustained loss on one competitor to verify closure rule
                var victim = save.Competitors[0];
                victim.CashBalance = 10f;
                victim.ConsecutiveLossDays = config.CompetitorSettings.ConsecutiveLossDaysForClosure;
                coord.Competitors.ProcessDailyMarketAndCompetitors(save, 6, true, 1.0f, playerSupply);
                Assert(victim.LifecycleStatus == CompetitorLifecycleStatus.Closed, "Bankrupt competitor must close cleanly");
            });

            RunTest("9. Section 24 - Agricultural University POC (HRT201 On-Campus/Online, HW, Practical, Exam, Retake, Loan)", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var eduAdapter = new MockEducationAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ, eduAdapter);
                var save = new FarmSaveData();

                // Prerequisite check: HRT201 requires HRT101
                Assert(!coord.University.TryEnrollCourse(save.Education, "HRT201", LearningMethod.OnCampus, false, 1, out _), "HRT201 must block without HRT101");

                // Enroll & Pass HRT101 via Education Loan (Day 1 = Mon 11:00-13:00, On-Campus)
                Assert(coord.University.TryEnrollCourse(save.Education, "HRT101", LearningMethod.OnCampus, true, 1, out _), "Should enroll HRT101 with loan");
                Assert(save.Education.OutstandingLoanBalance > 0f, "Education loan must create balance");

                // Enforce campus location for On-Campus class
                eduAdapter.IsPlayerAtUniversityCampus = false;
                Assert(!coord.University.TryAttendScheduledClass(save.Education, "HRT101", 1, 11, 5, true, out _), "On-Campus attendance must fail when away from campus");

                eduAdapter.IsPlayerAtUniversityCampus = true;
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT101", 1, 11, 5, true, out _), "Attend HRT101 Class 1");
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT101", 8, 11, 10, true, out _), "Attend HRT101 Class 2");
                Assert(coord.University.TryTakeExam(save.Education, "HRT101", false, 85f, true, out _), "Take HRT101 Midterm");
                Assert(coord.University.TryTakeExam(save.Education, "HRT101", true, 90f, true, out _), "Take HRT101 Final");
                Assert(coord.University.IsCoursePassed(save.Education, "HRT101"), "HRT101 should be passed");

                // Now enroll in POC course HRT201 Online (Day 2 = Tue 13:00-15:00)
                Assert(coord.University.TryEnrollCourse(save.Education, "HRT201", LearningMethod.Online, false, 9, out _), "Should enroll HRT201 Online");

                // Online requires Home Computer
                eduAdapter.IsPlayerAtHomeComputer = false;
                Assert(!coord.University.TryAttendScheduledClass(save.Education, "HRT201", 9, 13, 5, true, out _), "Online class must require Home Computer");

                eduAdapter.IsPlayerAtHomeComputer = true;
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT201", 9, 13, 5, true, out _), "Attend HRT201 Class 1");
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT201", 16, 13, 5, true, out _), "Attend HRT201 Class 2");
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT201", 23, 13, 5, true, out _), "Attend HRT201 Class 3");

                var hrt201 = save.Education.Enrollments.First(e => e.CourseId == "HRT201");
                Assert(hrt201.Assignments.Count == 3 && hrt201.Assignments[0].Title.Contains("NFT"), "HRT201 must release progressive NFT assignments");
                Assert(coord.University.TrySubmitAssignment(save.Education, "HRT201", hrt201.Assignments[0].AssignmentId, 10, 92f, out _), "Submit HW1");

                // Practical training requires a real hydroponic_rack in a player farm
                Assert(!coord.University.TryCompletePracticalTraining(save, "HRT201", out _), "Practical must fail without hydroponic_rack");
                save.Farms.Add(new FarmFacilityData
                {
                    AddressKey = "1|farm",
                    Stations = new List<FarmStationState> { new() { InstanceId = "r1", EquipmentId = "hydroponic_rack", IsEnabled = true } }
                });
                Assert(coord.University.TryCompletePracticalTraining(save, "HRT201", out _), "Practical must pass with active hydroponic_rack");

                // Fail first attempt (low exam score) -> 0 credits -> Retake -> Pass!
                Assert(coord.University.TryTakeExam(save.Education, "HRT201", false, 20f, false, out _), "Low Midterm");
                Assert(coord.University.TryTakeExam(save.Education, "HRT201", true, 15f, false, out _), "Low Final");
                Assert(hrt201.Status == CourseEnrollmentStatus.Failed && hrt201.CreditsEarned == 0, "Failed course must grant 0 credits");

                // Retake HRT201
                Assert(coord.University.TryEnrollCourse(save.Education, "HRT201", LearningMethod.Online, false, 24, out _), "Retake HRT201 must succeed");
                Assert(hrt201.RetakeCount == 1, "Retake count must increment");
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT201", 30, 13, 0, true, out _), "Retake Class 1");
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT201", 37, 13, 0, true, out _), "Retake Class 2");
                Assert(coord.University.TryAttendScheduledClass(save.Education, "HRT201", 44, 13, 0, true, out _), "Retake Class 3");
                Assert(coord.University.TryCompletePracticalTraining(save, "HRT201", out _), "Retake Practical");
                Assert(coord.University.TryTakeExam(save.Education, "HRT201", false, 88f, false, out _), "Retake Midterm");
                Assert(coord.University.TryTakeExam(save.Education, "HRT201", true, 92f, false, out _), "Retake Final");
                Assert(coord.University.IsCoursePassed(save.Education, "HRT201") && hrt201.CreditsEarned == 4, "Retake must pass and award 4 credits");
            });

            Console.WriteLine($"\n=== Test Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }
    }
}
