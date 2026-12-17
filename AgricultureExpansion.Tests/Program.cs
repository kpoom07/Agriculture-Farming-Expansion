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
using AgricultureExpansion.Production;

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

        public bool TryEarnMoney(float amount, string transactionKey, int gameDay, bool showNotification = true)
        {
            if (amount <= 0f) return true;
            Money += amount;
            Transactions.Add((amount, transactionKey));
            return true;
        }
    }

    internal sealed class MockWorldAdapter : IFarmWorldAdapter
    {
        public bool IsAvailable => true;
        public List<FarmBuildingSnapshot> Farms { get; } = new();
        public List<WarehouseDestinationSnapshot> DestinationWarehouses { get; } = new();
        public Dictionary<string, List<FarmVehicleSnapshot>> VehiclesByAddr { get; } = new(StringComparer.OrdinalIgnoreCase);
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

        public List<WarehouseDestinationSnapshot> GetPlayerDestinationWarehouses() => DestinationWarehouses;

        public List<FarmVehicleSnapshot> GetFarmVehicles(string addressKey)
            => VehiclesByAddr.TryGetValue(addressKey, out var list) ? list : new List<FarmVehicleSnapshot>();

        public int GetItemBoxSize(string itemId) => 20;

        public float GetItemWholesalePrice(string itemId) => 8f;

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
                Assert(config.Recipes.Count == 27, $"Expected 27 recipes, got {config.Recipes.Count}");
                Assert(config.Equipment.Count == 36, $"Expected 36 equipment, got {config.Equipment.Count}");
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
                Assert(save.Competitors.Count == 0, $"Expected 0 competitors immediately on load, got {save.Competitors.Count}");
                Assert(save.MarketSnapshots.Count >= 10, "Expected tracked market products");

                // Simulate days progressing so competitors enter gradually over time with player supplying 120 lettuce/day
                var playerSupply = new Dictionary<string, int> { ["ba:itemname_lettuce"] = 120 };
                for (int d = 2; d <= 6; d++)
                    coord.Competitors.ProcessDailyMarketAndCompetitors(save, d, true, 1.0f, playerSupply);

                var lettuceMarket = save.MarketSnapshots.First(m => m.ProductId == "ba:itemname_lettuce");
                Assert(lettuceMarket.PlayerDailySales > 0 && lettuceMarket.CompetitorDailySales > 0, "Both player and AI must compete for sales");
                Assert(Math.Abs((lettuceMarket.PlayerMarketSharePct + lettuceMarket.CompetitorMarketSharePct) - 100f) <= 0.5f, "Market share must sum to ~100%");

                for (int d = 7; d <= 28; d++)
                    coord.Competitors.ProcessDailyMarketAndCompetitors(save, d, true, 1.0f, playerSupply);

                Assert(save.Competitors.Count == 8, $"Expected 8 competitor profiles after playing forward, got {save.Competitors.Count}");
                Assert(save.Competitors.Any(c => c.BusinessType == FarmBusinessKind.PoultryFarm), "Expected PoultryFarm competitor");
                Assert(save.Competitors.Any(c => c.BusinessType == FarmBusinessKind.DairyFarm), "Expected DairyFarm competitor");
                Assert(save.Competitors.Any(c => c.BusinessType == FarmBusinessKind.LivestockFarm), "Expected LivestockFarm competitor");

                // Force sustained loss on an active competitor to verify closure rule
                var victim = save.Competitors.First(c => c.LifecycleStatus != CompetitorLifecycleStatus.Closed);
                victim.CashBalance = -5000f;
                victim.UnsoldInventory = 0;
                victim.ConsecutiveLossDays = config.CompetitorSettings.ConsecutiveLossDaysForClosure;
                coord.Competitors.ProcessDailyMarketAndCompetitors(save, 29, true, 1.0f, playerSupply);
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

            RunTest("10. Physical Rival Farm & Livestock Ranch Gradual Entry, Takeover & Closure", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var rivalWorld = new MockRivalWorldAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ, null, rivalWorld);
                var save = new FarmSaveData();

                // Simulate loading an existing save on Day 40 — must NOT spawn any rival farms immediately!
                coord.Competitors.EnsureInitialized(save, 40);
                Assert(save.Competitors.Count == 0 && rivalWorld.ActiveFacilities.Count == 0,
                    "Loading an existing save must not immediately spawn or lease rival farms");

                // Play 1 day forward (Day 41) — still before the 3-day entry interval
                coord.Competitors.ProcessDailyMarketAndCompetitors(save, 41, true, 1.0f);
                Assert(save.Competitors.Count == 0 && rivalWorld.ActiveFacilities.Count == 0,
                    "No competitor should spawn before the entry interval elapses");

                // Play forward to Day 43 — first competitor opens a physical farm
                coord.Competitors.ProcessDailyMarketAndCompetitors(save, 43, true, 1.0f);
                Assert(save.Competitors.Count == 1 && rivalWorld.ActiveFacilities.Count == 1,
                    $"Expected 1 physical rival farm on Day 43, got comps={save.Competitors.Count}, facilities={rivalWorld.ActiveFacilities.Count}");

                // Play forward through Day 67 — all 8 competitors gradually open farms & livestock ranches
                for (int d = 44; d <= 67; d++)
                    coord.Competitors.ProcessDailyMarketAndCompetitors(save, d, true, 1.0f);

                Assert(save.Competitors.Count == 8, $"Expected 8 competitors launched by Day 67, got {save.Competitors.Count}");
                Assert(rivalWorld.TotalLeasedCount == 8, $"Expected 8 physical warehouses leased over time, got {rivalWorld.TotalLeasedCount}");
                Assert(save.Competitors.Where(c => c.LifecycleStatus != CompetitorLifecycleStatus.Closed)
                    .All(c => c.IsVisiblySimulated && !string.IsNullOrEmpty(c.AddressKey)),
                    "All active competitors must hold leased physical warehouses");

                // Simulate player takeover of the Livestock Ranch
                var ranch = save.Competitors.First(c => c.BusinessType == FarmBusinessKind.LivestockFarm && c.LifecycleStatus != CompetitorLifecycleStatus.Closed);
                string ranchAddr = ranch.AddressKey;
                rivalWorld.TakenOverAddresses.Add(ranchAddr);
                coord.Competitors.ReconcileExistingPhysicalFacilities(save, 68);
                Assert(ranch.LifecycleStatus == CompetitorLifecycleStatus.Closed && !ranch.IsVisiblySimulated,
                    "Taken-over rival ranch must transition to Closed without touching player building");

                // Simulate bankruptcy closure of another active competitor
                var activeComp = save.Competitors.First(c => c.LifecycleStatus != CompetitorLifecycleStatus.Closed);
                string activeAddr = activeComp.AddressKey;
                activeComp.CashBalance = 1f;
                activeComp.ConsecutiveLossDays = config.CompetitorSettings.ConsecutiveLossDaysForClosure;
                coord.Competitors.ProcessDailyMarketAndCompetitors(save, 69, true, 1.0f);
                Assert(activeComp.LifecycleStatus == CompetitorLifecycleStatus.Closed && !rivalWorld.ActiveFacilities.ContainsKey(activeAddr),
                    "Bankrupt rival farm must release its physical warehouse");
            });

            RunTest("11. Native Game Storage Shelves Policy (Zero Custom Shelf Mesh, Full Native Mapping)", () =>
            {
                var rackDef = config.GetEquipment("farm_storage_rack");
                var coldDef = config.GetEquipment("farm_cold_storage");
                Assert(rackDef != null && rackDef.IsStorageShelf && rackDef.NativeItemName == "ba:itemname_palletshelf",
                    "farm_storage_rack must resolve directly to native ba:itemname_palletshelf");
                Assert(coldDef != null && coldDef.IsStorageShelf && coldDef.NativeItemName == "ba:itemname_industrialfridge",
                    "farm_cold_storage must resolve directly to native ba:itemname_industrialfridge");

                Assert(GameEquipmentRegistrar.ResolvePlacementItemName("farm_storage_rack", config) == "ba:itemname_palletshelf",
                    "Placement resolver must return native Pallet Shelf");
                Assert(GameEquipmentRegistrar.ResolvePlacementItemName("farm_cold_storage", config) == "ba:itemname_industrialfridge",
                    "Placement resolver must return native Industrial Fridge");

                Assert(GameFarmWorldAdapter.TryClassifyNativeFarmItem("ba:itemname_storageshelf", out var m1) && m1 == "farm_storage_rack",
                    "Native Storage Shelf must classify as farm_storage_rack");
                Assert(GameFarmWorldAdapter.TryClassifyNativeFarmItem("ba:itemname_woodenproductcrate", out var m2) && m2 == "farm_storage_rack",
                    "Native Wooden Product Crate must classify as farm_storage_rack");
                Assert(GameFarmWorldAdapter.TryClassifyNativeFarmItem("ba:itemname_industrialfreezer", out var m3) && m3 == "farm_cold_storage",
                    "Native Industrial Freezer must classify as farm_cold_storage");
                Assert(GameFarmWorldAdapter.TryClassifyNativeFarmItem("ba:itemname_conveyorbelt", out var m4) && m4 == "conveyor_belt",
                    "Native Conveyor Belt must classify as conveyor_belt for line bridging");
            });

            RunTest("12. Connected Multi-Stage Produce Production Line (DWC -> Veg Washer -> Conveyor -> Bagging -> Native Shelf)", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "707|line_way";

                // Place stations end-to-end along +X (RotationY = 0 => OutPort = +W/2, InPort = -W/2):
                // DWC Table (W=2.0 at X=0 -> Out=+1.0) -> Veg Washer (W=2.0 at X=2.0 -> In=+1.0, Out=+3.0)
                // -> Conveyor Belt (W=2.0 at X=4.0 -> In=+3.0, Out=+5.0) -> Bagging Machine (W=2.2 at X=6.1 -> In=+5.0, Out=+7.2)
                // -> Native Pallet Shelf (at X=8.6) + Piped Water Tank & Fertilizer Mixer near DWC Table!
                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "FreshLine Produce Co.",
                    Kind = FarmBusinessKind.ProcessingFacility,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "wt_1", EquipmentId = "water_tank", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -1.6f, PositionZ = 0f },
                        new() { InstanceId = "fmx_1", EquipmentId = "fertilizer_mixer", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 0f, PositionZ = -1.6f },
                        new() { InstanceId = "dwc_1", EquipmentId = "dwc_table", Kind = StationKind.CropStation, HasWorldTransform = true, PositionX = 0f, PositionZ = 0f },
                        new() { InstanceId = "wash_1", EquipmentId = "vegetable_washer", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 2.0f, PositionZ = 0f },
                        new() { InstanceId = "conv_1", EquipmentId = "conveyor_belt", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 4.0f, PositionZ = 0f },
                        new() { InstanceId = "bag_1", EquipmentId = "bagging_machine", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 6.1f, PositionZ = 0f },
                        new() { InstanceId = "native_shelf_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage, HasWorldTransform = true, PositionX = 8.6f, PositionZ = 0f }
                    }
                });

                coord.SyncWithNativeWorld(save, 1);
                var farm = save.Farms[0];
                Assert(farm.ActiveProductionLineCount == 1, $"Expected 1 connected production line, got {farm.ActiveProductionLineCount}");

                var dwc = farm.Stations.First(s => s.InstanceId == "dwc_1");
                var washer = farm.Stations.First(s => s.InstanceId == "wash_1");
                var bagger = farm.Stations.First(s => s.InstanceId == "bag_1");

                Assert(dwc.LineId == "L1" && dwc.LineStageIndex == 1 && dwc.LineTotalStages == 3, "DWC must be Stage 1/3 of Line L1");
                Assert(washer.LineId == "L1" && washer.LineStageIndex == 2 && washer.DownstreamStationId == "bag_1",
                    "Washer must bridge across Conveyor Belt directly to Bagging Machine (Stage 2/3)");
                Assert(bagger.LineId == "L1" && bagger.LineStageIndex == 3 && bagger.HasAdjacentOutputStorage,
                    "Bagging Machine must be Stage 3/3 and detect adjacent Native Pallet Shelf");
                Assert(dwc.ConnectedPipeSupportCount >= 2, "DWC must detect piped Water Tank and Fertilizer Mixer");
                Assert(ProductionLineService.GetLineSpeedMultiplier(washer) > 1.25f, "Connected middle machine must receive inline speed bonus");

                Assert(coord.Processing.ConfigureMachineRecipe(washer, "wash_grade_vegetables", out _), "Configure Stage 1 recipe");
                Assert(coord.Processing.ConfigureMachineRecipe(bagger, "line_pack_washed_veg", out _), "Configure Stage 2 recipe");

                world.AddStock(addr, "ba:itemname_lettuceseeds", 10);
                world.AddStock(addr, CropSimulationService.WaterItemId, 100);
                world.AddStock(addr, CropSimulationService.NutrientItemId, 100);

                for (int h = 0; h < 90; h++)
                    coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, false);

                int packedVeg = world.GetPhysicalItemStock(addr, "agrifarm:itemname_packedveg");
                Assert(packedVeg >= 12, $"Connected line should harvest Lettuce -> Wash -> Conveyor -> Pack into Native Shelf, got {packedVeg}x packedveg");
            });

            RunTest("13. Connected Dairy Line (Pasteurizer -> Bottle Filler & Cheese Vat -> Native Industrial Fridge)", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "808|dairy_line";

                // Milk Tank (-1.6) -> Pasteurizer (W=1.8 at X=0 -> Out=+0.9) -> Bottle Filler (W=2.4 at X=2.1 -> In=+0.9, Out=+3.3) -> Native Industrial Fridge (X=4.8)
                // Plus standalone Cheese Vat producing Goat Cheese!
                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "CreamLine Dairy",
                    Kind = FarmBusinessKind.ProcessingFacility,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "mtk_1", EquipmentId = "milk_tank", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -1.6f, PositionZ = 0f },
                        new() { InstanceId = "past_1", EquipmentId = "pasteurizer_machine", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 0f, PositionZ = 0f },
                        new() { InstanceId = "fill_1", EquipmentId = "bottle_filler", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 2.1f, PositionZ = 0f },
                        new() { InstanceId = "vat_1", EquipmentId = "cheese_vat", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 0f, PositionZ = 1.6f },
                        new() { InstanceId = "fridge_1", EquipmentId = "farm_cold_storage", Kind = StationKind.Storage, HasWorldTransform = true, PositionX = 4.8f, PositionZ = 0f }
                    }
                });

                coord.SyncWithNativeWorld(save, 1);
                var farm = save.Farms[0];
                var past = farm.Stations.First(s => s.InstanceId == "past_1");
                var filler = farm.Stations.First(s => s.InstanceId == "fill_1");
                var vat = farm.Stations.First(s => s.InstanceId == "vat_1");

                Assert(past.LineId == "L1" && filler.LineId == "L1", "Pasteurizer and Bottle Filler must form connected Line L1");
                Assert(coord.Processing.ConfigureMachineRecipe(past, "bulk_pasteurize_milk", out _), "Set bulk_pasteurize_milk");
                Assert(coord.Processing.ConfigureMachineRecipe(filler, "line_fill_bottled_milk", out _), "Set line_fill_bottled_milk");
                Assert(coord.Processing.ConfigureMachineRecipe(vat, "goat_cheese", out _), "Set goat_cheese on Cheese Vat");

                // Add Raw Milk + Goat Milk, but NO Empty Bottles yet -> Pasteurizer hands off inline to Filler buffer, Filler waits safely without losing buffer!
                world.AddStock(addr, "ba:itemname_milk", 10);
                world.AddStock(addr, "agrifarm:itemname_goatmilk", 10);

                for (int h = 0; h < 6; h++)
                    coord.ProcessHourlyTick(save, 1, h, 1.0f, false);

                Assert(filler.InlineBufferCount == 12 && filler.InlineBufferItemId == "agrifarm:itemname_pasteurizedmilk",
                    $"Expected 12x pasteurized milk handed directly onto Bottle Filler inline buffer, got {filler.InlineBufferCount}");
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_cheese") == 7, "Cheese Vat should deposit 7x Goat Cheese onto Native Fridge");

                // Now supply Empty Bottles -> Bottle Filler consumes from its inline buffer + shelf bottles atomically!
                world.AddStock(addr, "agrifarm:itemname_emptybottle", 10);
                for (int h = 6; h < 10; h++)
                    coord.ProcessHourlyTick(save, 1, h, 1.0f, false);

                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_bottledmilk") == 12,
                    "Connected Dairy Line should produce 12x Bottled Milk (+20% line yield) into Native Industrial Fridge");
                Assert(filler.InlineBufferCount == 2, "Remaining 2x inline buffer preserved cleanly for next batch");
            });

            RunTest("14. Dedicated Pig Barn Pen (pig_pen) & Butchery Pork/Manure Production", () =>
            {
                var pigPenDef = config.GetEquipment("pig_pen");
                Assert(pigPenDef != null && pigPenDef.StationKind == "LivestockPen", "pig_pen must be registered as LivestockPen");

                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "909|swine_ln";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "RosyPig Ranch",
                    Kind = FarmBusinessKind.LivestockFarm,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "pigpen_1", EquipmentId = "pig_pen", Kind = StationKind.LivestockPen },
                        new() { InstanceId = "butch_1", EquipmentId = "butchery_station", Kind = StationKind.ProcessingMachine },
                        new() { InstanceId = "stor_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage }
                    }
                });
                coord.SyncWithNativeWorld(save, 1);

                var farm = save.Farms[0];
                var pigPen = farm.Stations.First(s => s.InstanceId == "pigpen_1");
                var butchery = farm.Stations.First(s => s.InstanceId == "butch_1");

                Assert(coord.Livestock.TryPurchaseAnimals(farm, pigPen, "pig", 2, econ, 1, out _), "Should buy 2 pigs into pig_pen");

                world.AddStock(addr, "agrifarm:itemname_pigfeed", 100);
                world.AddStock(addr, "ba:itemname_water", 100);

                // First simulate without active butchery station -> pork must NOT appear!
                butchery.IsEnabled = false;
                for (int h = 0; h < 160; h++)
                    coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, false);

                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_pork") == 0,
                    "Pig pen MUST NOT produce pork without an active Butchery Station");

                // Enable butchery station and continue -> pork & manure must be deposited
                butchery.IsEnabled = true;
                for (int h = 160; h < 200; h++)
                    coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, false);

                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_pork") > 0,
                    "pig_pen with active butchery_station must deposit Fresh Pork Cuts into storage");
                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_manure") > 0,
                    "pig_pen must produce Manure by-product");
            });

            RunTest("15. Mandatory Crop Line Connections (Disconnected Blocked -> Connected Row Shares Water & Nutrients)", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "910|hydro_line";

                // Initially disconnected: Water Tank & Nutrient Tank placed far away (X=10) from Racks & Orchard Planter (X=0..2)
                var rack1 = new PlacedStationSnapshot { InstanceId = "rack_1", EquipmentId = "hydroponic_rack", Kind = StationKind.CropStation, HasWorldTransform = true, PositionX = 0f, PositionZ = 0f };
                var rack2 = new PlacedStationSnapshot { InstanceId = "rack_2", EquipmentId = "vertical_rack", Kind = StationKind.CropStation, HasWorldTransform = true, PositionX = 2.1f, PositionZ = 0f };
                var orch = new PlacedStationSnapshot { InstanceId = "orch_1", EquipmentId = "orchard_planter", Kind = StationKind.OrchardStation, HasWorldTransform = true, PositionX = 0f, PositionZ = 5.0f };
                var wt = new PlacedStationSnapshot { InstanceId = "wt_1", EquipmentId = "water_tank", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 10f, PositionZ = 0f };
                var nt = new PlacedStationSnapshot { InstanceId = "nt_1", EquipmentId = "nutrient_tank", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 10f, PositionZ = 1.2f };
                var shelf = new PlacedStationSnapshot { InstanceId = "stor_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage, HasWorldTransform = true, PositionX = 4.5f, PositionZ = 0f };

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "StrictHydro Line",
                    Kind = FarmBusinessKind.HydroponicFarm,
                    PlacedStations = new List<PlacedStationSnapshot> { rack1, rack2, orch, wt, nt, shelf }
                });
                world.AddStock(addr, "ba:itemname_lettuceseeds", 20);
                world.AddStock(addr, "ba:itemname_appleseeds", 10);
                world.AddStock(addr, CropSimulationService.WaterItemId, 200);
                world.AddStock(addr, CropSimulationService.NutrientItemId, 200);
                world.AddStock(addr, CropSimulationService.FertilizerItemId, 200);

                coord.ProcessHourlyTick(save, 1, 8, 1.0f, false, requireConnectedLines: true);
                var farm = save.Farms[0];
                var r1 = farm.Stations.First(s => s.InstanceId == "rack_1");
                var r2 = farm.Stations.First(s => s.InstanceId == "rack_2");
                var o1 = farm.Stations.First(s => s.InstanceId == "orch_1");

                Assert(r1.WorkState == StationWorkState.MissingConnection && !r1.IsSeeded, "Disconnected rack_1 must be blocked with MissingConnection");
                Assert(r2.WorkState == StationWorkState.MissingConnection && !r2.IsSeeded, "Disconnected rack_2 must be blocked with MissingConnection");
                Assert(o1.WorkState == StationWorkState.MissingConnection && !o1.IsSeeded, "Disconnected orchard_planter must be blocked with MissingConnection");
                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_lettuceseeds") == 20, "Disconnected racks must not consume seeds");

                // Connect Water Tank (-3.0) -> Nutrient Tank (-1.8) -> Rack 1 (0.0) -> Rack 2 (2.1) in one physical line!
                wt.PositionX = -3.0f; wt.PositionZ = 0f;
                nt.PositionX = -1.8f; nt.PositionZ = 0f;

                int harvested = 0;
                for (int h = 9; h < 110; h++)
                    harvested += coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, false, requireConnectedLines: true).TotalHarvested;

                Assert(r1.HasConnectedWaterSupply && r1.HasConnectedNutrientSupply, "rack_1 must receive water + nutrients from connected tanks");
                Assert(r2.HasConnectedWaterSupply && r2.HasConnectedNutrientSupply, "rack_2 connected downstream of rack_1 must share water + nutrients across the line");
                Assert(o1.WorkState == StationWorkState.MissingConnection, "orch_1 still far away must stay MissingConnection");
                Assert(harvested > 0 && world.GetPhysicalItemStock(addr, "ba:itemname_lettuce") > 0, "Connected crop line must grow and harvest Lettuce");
            });

            RunTest("16. Mandatory Livestock Barn Connections (Cow Pen -> Troughs/Milker, Pig Pen -> Troughs/Butchery)", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "911|barn_line";

                var cowPen = new PlacedStationSnapshot { InstanceId = "cow_1", EquipmentId = "dairy_cow_pen", Kind = StationKind.LivestockPen, HasWorldTransform = true, PositionX = 0f, PositionZ = 0f };
                var pigPen = new PlacedStationSnapshot { InstanceId = "pig_1", EquipmentId = "pig_pen", Kind = StationKind.LivestockPen, HasWorldTransform = true, PositionX = 0f, PositionZ = 6.0f };
                var feedTrough = new PlacedStationSnapshot { InstanceId = "feed_1", EquipmentId = "feed_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 12f, PositionZ = 0f };
                var waterTrough = new PlacedStationSnapshot { InstanceId = "water_1", EquipmentId = "water_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 12f, PositionZ = 2f };
                var milker = new PlacedStationSnapshot { InstanceId = "milk_1", EquipmentId = "milking_machine", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 12f, PositionZ = 4f };
                var butchery = new PlacedStationSnapshot { InstanceId = "butch_1", EquipmentId = "butchery_station", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 12f, PositionZ = 6f };
                var fridge = new PlacedStationSnapshot { InstanceId = "fridge_1", EquipmentId = "farm_cold_storage", Kind = StationKind.Storage, HasWorldTransform = true, PositionX = 6.5f, PositionZ = 0f };

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "Connected Livestock Co.",
                    Kind = FarmBusinessKind.LivestockFarm,
                    PlacedStations = new List<PlacedStationSnapshot> { cowPen, pigPen, feedTrough, waterTrough, milker, butchery, fridge }
                });
                coord.SyncWithNativeWorld(save, 1);

                var farm = save.Farms[0];
                var cowState = farm.Stations.First(s => s.InstanceId == "cow_1");
                var pigState = farm.Stations.First(s => s.InstanceId == "pig_1");
                Assert(coord.Livestock.TryPurchaseAnimals(farm, cowState, "dairy_cow", 1, econ, 1, out _), "Buy 1 dairy cow");
                Assert(coord.Livestock.TryPurchaseAnimals(farm, pigState, "pig", 2, econ, 1, out _), "Buy 2 pigs");

                world.AddStock(addr, "agrifarm:itemname_livestockfeed", 200);
                world.AddStock(addr, "agrifarm:itemname_pigfeed", 200);
                world.AddStock(addr, "ba:itemname_water", 300);

                // Disconnected state -> both pens blocked with MissingConnection
                coord.ProcessHourlyTick(save, 1, 8, 1.0f, false, requireConnectedLines: true);
                Assert(cowState.WorkState == StationWorkState.MissingConnection, "Disconnected dairy_cow_pen must report MissingConnection");
                Assert(pigState.WorkState == StationWorkState.MissingConnection, "Disconnected pig_pen must report MissingConnection");
                Assert(cowState.MissingConnectionsSummary.Contains("รางน้ำสัตว์") && cowState.MissingConnectionsSummary.Contains("เครื่องรีดนม"),
                    $"Expected dairy missing summary, got '{cowState.MissingConnectionsSummary}'");
                Assert(pigState.MissingConnectionsSummary.Contains("สถานีชำแหละ"),
                    $"Expected pig missing summary, got '{pigState.MissingConnectionsSummary}'");

                // Connect Dairy Barn Row: Feed Trough (-3.8) -> Water Trough (-2.2) -> Dairy Cow Pen (0.0) -> Milking Machine (2.7)
                feedTrough.PositionX = -3.8f; feedTrough.PositionZ = 0f;
                waterTrough.PositionX = -2.2f; waterTrough.PositionZ = 0f;
                milker.PositionX = 2.7f; milker.PositionZ = 0f;

                // Connect Pig Barn Row using another Feed+Water trough pair + Conveyor + Butchery Station!
                var pigFeed = new PlacedStationSnapshot { InstanceId = "feed_2", EquipmentId = "feed_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -3.6f, PositionZ = 6.0f };
                var pigWater = new PlacedStationSnapshot { InstanceId = "water_2", EquipmentId = "water_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -2.1f, PositionZ = 6.0f };
                var pigConv = new PlacedStationSnapshot { InstanceId = "conv_p", EquipmentId = "conveyor_belt", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 2.25f, PositionZ = 6.0f };
                butchery.PositionX = 4.25f; butchery.PositionZ = 6.0f;
                world.Farms[0].PlacedStations.Add(pigFeed);
                world.Farms[0].PlacedStations.Add(pigWater);
                world.Farms[0].PlacedStations.Add(pigConv);

                for (int h = 9; h < 200; h++)
                    coord.ProcessHourlyTick(save, 1 + (h / 24), h % 24, 1.0f, false, requireConnectedLines: true);

                Assert(world.GetPhysicalItemStock(addr, "ba:itemname_milk") > 0, "Connected Dairy Cow Barn line must produce Milk");
                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_pork") > 0, "Connected Pig Barn -> Conveyor -> Butchery line must produce Pork");
            });

            RunTest("17. Mandatory Multi-Stage Processing Line Enforcement (Disconnected Stage 2 Blocked -> Connected Line Runs)", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();
                string addr = "912|proc_line";

                var past = new PlacedStationSnapshot { InstanceId = "past_1", EquipmentId = "pasteurizer_machine", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 0f, PositionZ = 0f };
                var conv = new PlacedStationSnapshot { InstanceId = "conv_1", EquipmentId = "conveyor_belt", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 1.9f, PositionZ = 0f };
                var filler = new PlacedStationSnapshot { InstanceId = "fill_1", EquipmentId = "bottle_filler", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 8.0f, PositionZ = 0f };
                var fridge = new PlacedStationSnapshot { InstanceId = "fridge_1", EquipmentId = "farm_cold_storage", Kind = StationKind.Storage, HasWorldTransform = true, PositionX = 6.2f, PositionZ = 0f };

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = addr,
                    BusinessName = "StrictDairy Line",
                    Kind = FarmBusinessKind.ProcessingFacility,
                    PlacedStations = new List<PlacedStationSnapshot> { past, conv, filler, fridge }
                });
                coord.SyncWithNativeWorld(save, 1);

                var pastState = save.Farms[0].Stations.First(s => s.InstanceId == "past_1");
                var fillerState = save.Farms[0].Stations.First(s => s.InstanceId == "fill_1");
                Assert(coord.Processing.ConfigureMachineRecipe(pastState, "bulk_pasteurize_milk", out _), "Set Stage 1 recipe");
                Assert(coord.Processing.ConfigureMachineRecipe(fillerState, "line_fill_bottled_milk", out _), "Set Stage 2 line recipe");

                world.AddStock(addr, "ba:itemname_milk", 20);
                world.AddStock(addr, "agrifarm:itemname_emptybottle", 20);
                world.AddStock(addr, "agrifarm:itemname_pasteurizedmilk", 10);

                // Bottle Filler disconnected at X=8.0 -> MUST block with MissingConnection!
                coord.ProcessHourlyTick(save, 1, 8, 1.0f, false, requireConnectedLines: true);
                Assert(fillerState.WorkState == StationWorkState.MissingConnection,
                    "Disconnected Stage 2 Bottle Filler must block with MissingConnection even if shelf has intermediate goods");
                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_bottledmilk") == 0, "No bottled milk produced while disconnected");

                // Connect Bottle Filler right onto Conveyor OutPort (conv X=1.9, W=2.0 -> Out=2.9; filler W=2.4 -> center=4.1 -> In=2.9!)
                filler.PositionX = 4.1f;
                for (int h = 9; h < 16; h++)
                    coord.ProcessHourlyTick(save, 1, h, 1.0f, false, requireConnectedLines: true);

                Assert(fillerState.LineId == "L1" && fillerState.UpstreamStationId == "past_1", "Bottle Filler must link to Pasteurizer via Conveyor");
                Assert(world.GetPhysicalItemStock(addr, "agrifarm:itemname_bottledmilk") >= 12,
                    "Connected Pasteurizer -> Conveyor -> Bottle Filler -> Fridge line must produce Bottled Milk");
            });

            RunTest("18. Native FurnitureRequirement Evaluator (All 9 AgriRequirementKind Disconnected vs Connected)", () =>
            {
                // Verify all 9 requirement kinds return false when isolated and true when connected to required stations
                var rack = new PlacedStationSnapshot { InstanceId = "r1", EquipmentId = "hydroponic_rack", Kind = StationKind.CropStation, HasWorldTransform = true, PositionX = 0f, PositionZ = 0f };
                var cowPen = new PlacedStationSnapshot { InstanceId = "c1", EquipmentId = "dairy_cow_pen", Kind = StationKind.LivestockPen, HasWorldTransform = true, PositionX = 0f, PositionZ = 6f };
                var pigPen = new PlacedStationSnapshot { InstanceId = "p1", EquipmentId = "pig_pen", Kind = StationKind.LivestockPen, HasWorldTransform = true, PositionX = 0f, PositionZ = 12f };
                var washer = new PlacedStationSnapshot { InstanceId = "w1", EquipmentId = "vegetable_washer", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 0f, PositionZ = 18f };
                var filler = new PlacedStationSnapshot { InstanceId = "f1", EquipmentId = "bottle_filler", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 0f, PositionZ = 24f };
                var compost = new PlacedStationSnapshot { InstanceId = "m1", EquipmentId = "compost_bin", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 0f, PositionZ = 30f };

                var isolated = new List<PlacedStationSnapshot> { rack, cowPen, pigPen, washer, filler, compost };

                Assert(ProductionLineService.EvaluateItemClusterConnections("r1", isolated, config, out var rFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WaterSupply, rFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.NutrientSupply, rFlags),
                    "Isolated crop rack must fail WaterSupply & NutrientSupply requirements");
                Assert(ProductionLineService.EvaluateItemClusterConnections("c1", isolated, config, out var cFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WaterTrough, cFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.FeedTrough, cFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.MilkingStation, cFlags),
                    "Isolated dairy cow pen must fail WaterTrough, FeedTrough, MilkingStation requirements");
                Assert(ProductionLineService.EvaluateItemClusterConnections("p1", isolated, config, out var pFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.ButcheryStation, pFlags),
                    "Isolated pig pen must fail ButcheryStation requirement");
                Assert(ProductionLineService.EvaluateItemClusterConnections("w1", isolated, config, out var wFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WasherWaterOrUpstream, wFlags),
                    "Isolated vegetable washer must fail WasherWaterOrUpstream requirement");
                Assert(ProductionLineService.EvaluateItemClusterConnections("f1", isolated, config, out var fFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.ProcessingLineConnection, fFlags),
                    "Isolated bottle filler must fail ProcessingLineConnection requirement");
                Assert(ProductionLineService.EvaluateItemClusterConnections("m1", isolated, config, out var mFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.CompostConnection, mFlags),
                    "Isolated compost bin must fail CompostConnection requirement");

                // Connect required partners directly beside each item
                var connected = new List<PlacedStationSnapshot>(isolated)
                {
                    new() { InstanceId = "wt1", EquipmentId = "water_tank", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -1.6f, PositionZ = 0f },
                    new() { InstanceId = "nt1", EquipmentId = "nutrient_tank", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 1.6f, PositionZ = 0f },
                    new() { InstanceId = "wt_c", EquipmentId = "water_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -2.2f, PositionZ = 6f },
                    new() { InstanceId = "ft_c", EquipmentId = "feed_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -3.8f, PositionZ = 6f },
                    new() { InstanceId = "mk_c", EquipmentId = "milking_machine", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 2.6f, PositionZ = 6f },
                    new() { InstanceId = "wt_p", EquipmentId = "water_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -2.1f, PositionZ = 12f },
                    new() { InstanceId = "ft_p", EquipmentId = "feed_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -3.6f, PositionZ = 12f },
                    new() { InstanceId = "bt_p", EquipmentId = "butchery_station", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 2.3f, PositionZ = 12f },
                    new() { InstanceId = "wt_w", EquipmentId = "water_tank", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -1.6f, PositionZ = 18f },
                    new() { InstanceId = "cnv_f", EquipmentId = "conveyor_belt", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -2.2f, PositionZ = 24f },
                    new() { InstanceId = "shf_m", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage, HasWorldTransform = true, PositionX = 1.8f, PositionZ = 30f }
                };

                Assert(ProductionLineService.EvaluateItemClusterConnections("r1", connected, config, out rFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WaterSupply, rFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.NutrientSupply, rFlags),
                    "Connected crop rack must pass WaterSupply & NutrientSupply");
                Assert(ProductionLineService.EvaluateItemClusterConnections("c1", connected, config, out cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WaterTrough, cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.FeedTrough, cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.MilkingStation, cFlags),
                    "Connected dairy cow pen must pass WaterTrough, FeedTrough, MilkingStation");
                Assert(ProductionLineService.EvaluateItemClusterConnections("p1", connected, config, out pFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.ButcheryStation, pFlags),
                    "Connected pig pen must pass ButcheryStation");
                Assert(ProductionLineService.EvaluateItemClusterConnections("w1", connected, config, out wFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WasherWaterOrUpstream, wFlags),
                    "Connected vegetable washer must pass WasherWaterOrUpstream");
                Assert(ProductionLineService.EvaluateItemClusterConnections("f1", connected, config, out fFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.ProcessingLineConnection, fFlags),
                    "Connected bottle filler must pass ProcessingLineConnection");
                Assert(ProductionLineService.EvaluateItemClusterConnections("m1", connected, config, out mFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.CompostConnection, mFlags),
                    "Connected compost bin must pass CompostConnection");
            });

            RunTest("19. Around-Zone Perimeter Placement & Nearby Milking/Butchery Radius", () =>
            {
                // Dairy cow pen at (0,0): troughs placed around front/back inside the 1.65m green zone,
                // while milking machine is placed anywhere nearby (5.5m away, not touching!)
                var cowPen = new PlacedStationSnapshot { InstanceId = "c_zone", EquipmentId = "dairy_cow_pen", Kind = StationKind.LivestockPen, HasWorldTransform = true, PositionX = 0f, PositionZ = 0f };
                var feedFront = new PlacedStationSnapshot { InstanceId = "ft_front", EquipmentId = "feed_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 0f, PositionZ = 2.0f };
                var waterBack = new PlacedStationSnapshot { InstanceId = "wt_back", EquipmentId = "water_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 0f, PositionZ = -2.0f };
                var milkerNearby = new PlacedStationSnapshot { InstanceId = "mk_near", EquipmentId = "milking_machine", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 5.0f, PositionZ = 3.0f };

                var scene = new List<PlacedStationSnapshot> { cowPen, feedFront, waterBack, milkerNearby };
                Assert(ProductionLineService.EvaluateItemClusterConnections("c_zone", scene, config, out var cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.FeedTrough, cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WaterTrough, cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.MilkingStation, cFlags),
                    "Dairy pen with troughs around it + milking machine nearby (<=7.5m) must pass all requirements");

                // Move milking machine too far away (12m) -> MilkingStation must fail while troughs still pass
                milkerNearby.PositionX = 12.0f;
                milkerNearby.PositionZ = 0f;
                Assert(ProductionLineService.EvaluateItemClusterConnections("c_zone", scene, config, out cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.FeedTrough, cFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WaterTrough, cFlags) &&
                       !ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.MilkingStation, cFlags),
                    "Dairy pen must fail MilkingStation when milking machine is too far (>7.5m)");

                // Pig pen with troughs around it + Butchery Station placed nearby (5m away) -> both pen & butchery pass
                var pigPen = new PlacedStationSnapshot { InstanceId = "p_zone", EquipmentId = "pig_pen", Kind = StationKind.LivestockPen, HasWorldTransform = true, PositionX = 0f, PositionZ = 15f };
                var pFeed = new PlacedStationSnapshot { InstanceId = "p_ft", EquipmentId = "feed_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = -2.4f, PositionZ = 15f };
                var pWater = new PlacedStationSnapshot { InstanceId = "p_wt", EquipmentId = "water_trough", Kind = StationKind.Support, HasWorldTransform = true, PositionX = 0f, PositionZ = 17.0f };
                var butchNear = new PlacedStationSnapshot { InstanceId = "b_near", EquipmentId = "butchery_station", Kind = StationKind.ProcessingMachine, HasWorldTransform = true, PositionX = 5.0f, PositionZ = 17.0f };
                var pigScene = new List<PlacedStationSnapshot> { pigPen, pFeed, pWater, butchNear };

                Assert(ProductionLineService.EvaluateItemClusterConnections("p_zone", pigScene, config, out var pFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.FeedTrough, pFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.WaterTrough, pFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.ButcheryStation, pFlags),
                    "Pig pen with troughs around it + butchery nearby (<=7.5m) must pass all requirements");
                Assert(ProductionLineService.EvaluateItemClusterConnections("b_near", pigScene, config, out var bFlags) &&
                       ProductionLineService.EvaluateRequirementFlags(AgriRequirementKind.ProcessingLineConnection, bFlags),
                    "Nearby Butchery Station within 7.5m of pig pen must not show missing connection warning");
            });

            RunTest("20. Farm-to-Warehouse Vehicle + On-Shift Driver Auto-Dispatch (Per-Farm, Output-Only, Capacity-Bounded)", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter();
                var coord = new FarmSimulationCoordinator(config, world, econ);
                var save = new FarmSaveData();

                const string farmAddr = "10|Farm Way";
                const string whAddr = "99|Central Logistics Blvd";

                world.Farms.Add(new FarmBuildingSnapshot
                {
                    AddressKey = farmAddr,
                    BusinessName = "Green Valley Farm",
                    BusinessTypeName = GameBusinessTypeRegistrar.FarmAndLivestockType,
                    Kind = FarmBusinessKind.HydroponicFarm,
                    PlacedStations = new List<PlacedStationSnapshot>
                    {
                        new() { InstanceId = "rack_1", EquipmentId = "farm_storage_rack", Kind = StationKind.Storage }
                    }
                });

                world.DestinationWarehouses.Add(new WarehouseDestinationSnapshot
                {
                    AddressKey = whAddr,
                    BusinessName = "Central Distribution Hub",
                    Neighborhood = "Garment District",
                    StorageShelfCount = 4
                });

                // Stock both raw inputs (must NEVER be dispatched) and finished produce (must be dispatched)
                world.AddStock(farmAddr, "ba:itemname_lettuceseeds", 50);
                world.AddStock(farmAddr, "ba:itemname_water", 100);
                world.AddStock(farmAddr, "agrifarm:itemname_nutrientsolution", 40);
                world.AddStock(farmAddr, "agrifarm:itemname_manure", 30);
                world.AddStock(farmAddr, "ba:itemname_lettuce", 100); // 5 boxes of 20
                world.StorageCapByAddr[whAddr] = 1000;

                coord.SyncWithNativeWorld(save, currentDay: 1);
                var farm = save.Farms[0];
                farm.DestinationWarehouseAddressKey = whAddr;
                farm.AutoDispatchToWarehouse = true;

                // 1. No vehicle -> must NOT dispatch
                var tick1 = coord.ProcessHourlyTick(save, currentDay: 1, currentHour: 8, growthSpeedMultiplier: 1f, requireStaff: true);
                Assert(tick1.TotalDispatched == 0, "Must not dispatch when no vehicle is at the farm");
                Assert(world.GetPhysicalItemStock(whAddr, "ba:itemname_lettuce") == 0, "Warehouse must remain empty without vehicle");

                // 2. Add delivery van (2 boxes = 40 units per trip), but NO driver working -> must NOT dispatch
                world.VehiclesByAddr[farmAddr] = new List<FarmVehicleSnapshot>
                {
                    new()
                    {
                        VehicleId = "van_1",
                        VehicleTypeName = "ba:vehicletype_van",
                        MaxCargoBoxes = 2,
                        IsFromSlot = false
                    }
                };
                world.StaffByAddr[farmAddr] = new List<FarmEmployeeSnapshot>
                {
                    new()
                    {
                        EmployeeId = "drv_1",
                        FullName = "Alex Driver",
                        PrimarySkillName = "ba:skill_driver",
                        IsWorkingNow = false
                    }
                };
                var tick2 = coord.ProcessHourlyTick(save, currentDay: 1, currentHour: 9, growthSpeedMultiplier: 1f, requireStaff: true);
                Assert(tick2.TotalDispatched == 0, "Must not dispatch when driver is off-shift");

                // 3. Driver clocks in -> must dispatch exactly 2 boxes (40 units) of lettuce, leaving all raw inputs untouched
                world.StaffByAddr[farmAddr][0].IsWorkingNow = true;
                var tick3 = coord.ProcessHourlyTick(save, currentDay: 1, currentHour: 10, growthSpeedMultiplier: 1f, requireStaff: true);
                Assert(tick3.TotalDispatched == 40, $"Expected 40 units dispatched (2 boxes x 20), got {tick3.TotalDispatched}");
                Assert(world.GetPhysicalItemStock(whAddr, "ba:itemname_lettuce") == 40, "Warehouse should receive 40 lettuce");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_lettuce") == 60, "Farm should have 60 lettuce left");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_lettuceseeds") == 50, "Seeds must never be dispatched");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_water") == 100, "Water must never be dispatched");
                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_nutrientsolution") == 40, "Nutrients must never be dispatched");
                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_manure") == 30, "Manure must never be dispatched");

                // 4. Destination warehouse almost full (cap 50, already has 40 -> only 10 space left) -> zero item loss
                world.StorageCapByAddr[whAddr] = 50;
                var tick4 = coord.ProcessHourlyTick(save, currentDay: 1, currentHour: 11, growthSpeedMultiplier: 1f, requireStaff: true);
                Assert(tick4.TotalDispatched == 10, $"Expected 10 units dispatched up to warehouse cap, got {tick4.TotalDispatched}");
                Assert(world.GetPhysicalItemStock(whAddr, "ba:itemname_lettuce") == 50, "Warehouse should be capped at 50");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_lettuce") == 50, "Farm should retain remaining 50 with zero loss");

                // 5. KeepProcessingInputs & ProcessedOnly modes (Egg Cartons 20 + Fresh Eggs 500 + Active Egg Washer)
                world.StorageCapByAddr[whAddr] = 2000;
                world.VehiclesByAddr[farmAddr][0].MaxCargoBoxes = 10; // Large truck (200 units capacity)
                world.AddStock(farmAddr, "agrifarm:itemname_eggcarton", 20);
                world.AddStock(farmAddr, "agrifarm:itemname_eggs", 500);
                farm.Stations.Add(new FarmStationState
                {
                    InstanceId = "egg_wash_1",
                    EquipmentId = "egg_collection_table",
                    Kind = StationKind.ProcessingMachine,
                    IsEnabled = true,
                    SelectedRecipeId = "grade_clean_eggs"
                });

                // KeepProcessingInputs: ships 20 egg cartons + 50 lettuce (not processed), keeps ALL 500 eggs in farm!
                farm.DispatchMode = FarmDispatchMode.KeepProcessingInputs;
                coord.Dispatch.SyncLogisticsSnapshot(farm, world, requireStaff: true);
                var resKeep = coord.Dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true);
                Assert(world.GetPhysicalItemStock(whAddr, "agrifarm:itemname_eggcarton") == 20, "KeepProcessingInputs must ship 20 egg cartons");
                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_eggs") == 500, "KeepProcessingInputs must keep all 500 eggs for egg washer");
                Assert(world.GetPhysicalItemStock(whAddr, "agrifarm:itemname_eggs") == 0, "KeepProcessingInputs must not ship fresh eggs when egg washer is active");

                // ProcessedOnly: ships ONLY processed goods (ignores raw lettuce & raw eggs)
                world.AddStock(farmAddr, "ba:itemname_lettuce", 40);
                world.AddStock(farmAddr, "agrifarm:itemname_eggcarton", 15);
                farm.DispatchMode = FarmDispatchMode.ProcessedOnly;
                var resProc = coord.Dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true);
                Assert(resProc.TotalUnitsDispatched == 15, $"ProcessedOnly must ship only 15 egg cartons, got {resProc.TotalUnitsDispatched}");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_lettuce") == 40, "ProcessedOnly must not ship raw lettuce");
                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_eggs") == 500, "ProcessedOnly must not ship raw eggs");

                // 6. Export directly to Import/Export destination -> consumes produce and earns wholesale money
                float moneyBefore = econ.Money;
                world.AddStock(farmAddr, "agrifarm:itemname_eggcarton", 25);
                farm.DestinationWarehouseAddressKey = FarmWarehouseDispatchService.ImporterExportAddressKey;
                farm.DispatchMode = FarmDispatchMode.ProcessedOnly;
                coord.Dispatch.SyncLogisticsSnapshot(farm, world, requireStaff: true);
                var resExport = coord.Dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true, econ, currentDay: 1);
                Assert(resExport.TotalUnitsDispatched == 25, $"Expected 25 egg cartons exported to Import/Export, got {resExport.TotalUnitsDispatched}");
                Assert(resExport.TotalRevenueEarned == 25 * 8f, $"Expected $200 export revenue, got {resExport.TotalRevenueEarned}");
                Assert(Math.Abs((econ.Money - moneyBefore) - 200f) < 0.01f, "Player money must increase by export revenue");
                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_eggcarton") == 0, "Exported egg cartons must be consumed from farm");
            });

            RunTest("Operator skill % scales processing speed and output", () =>
            {
                var proc = new ProcessingService(config);
                Assert(Math.Abs(proc.GetOperatorSpeedMultiplier(-1f) - 1f) < 0.001f, "Unknown skill must be neutral speed");
                Assert(Math.Abs(proc.GetOperatorSpeedMultiplier(0f) - config.Balance.OperatorSkillSpeedAtZero) < 0.001f, "0% skill speed");
                Assert(Math.Abs(proc.GetOperatorSpeedMultiplier(100f) - config.Balance.OperatorSkillSpeedAtMax) < 0.001f, "100% skill speed");
                Assert(proc.GetOperatorOutputMultiplier(100f) > proc.GetOperatorOutputMultiplier(20f), "Higher skill must yield more output");

                (int hours, int produced) RunCheese(float skill)
                {
                    var world = new MockWorldAdapter();
                    string addr = "skill|test_st";
                    var farm = new FarmFacilityData { AddressKey = addr, StorageRackCount = 4 };
                    var m = new FarmStationState { InstanceId = "pz", EquipmentId = "pasteurizer_machine", Kind = StationKind.ProcessingMachine };
                    farm.Stations.Add(m);
                    world.AddStock(addr, "ba:itemname_milk", 12);
                    Assert(proc.ConfigureMachineRecipe(m, "artisan_cheese", out var err), err);
                    for (int h = 1; h <= 24; h++)
                    {
                        int got = proc.ProcessHourlyMachineTick(farm, m, world, 1f, requireStaff: true, requireConnectedLines: false, operatorSkillPct: skill);
                        if (got > 0) return (h, got);
                    }
                    return (99, 0);
                }

                var low = RunCheese(10f);
                var high = RunCheese(100f);
                Assert(high.produced > 0 && low.produced > 0, $"Both runs must finish (low={low.produced}, high={high.produced})");
                Assert(high.hours < low.hours, $"100% operator must finish faster ({high.hours}h vs {low.hours}h)");
                Assert(high.produced > low.produced, $"100% operator must produce more ({high.produced} vs {low.produced})");

                var staff = new List<FarmEmployeeSnapshot>
                {
                    new() { IsWorkingNow = true, PrimarySkillName = "agrifarm:skill_farmworker", PrimarySkillPct = 90f },
                    new() { IsWorkingNow = true, PrimarySkillName = "agrifarm:skill_packagingworker", PrimarySkillPct = 70f },
                    new() { IsWorkingNow = true, PrimarySkillName = "ba:skill_cleaning", PrimarySkillPct = 5f },
                    new() { IsWorkingNow = false, PrimarySkillName = "agrifarm:skill_farmworker", PrimarySkillPct = 0f },
                };
                float avg = FarmSimulationCoordinator.ComputeOperatorAverageSkill(staff);
                Assert(Math.Abs(avg - 80f) < 0.01f, $"Operator avg must exclude cleaners/off-shift, got {avg}");
                Assert(FarmSimulationCoordinator.ComputeOperatorAverageSkill(new List<FarmEmployeeSnapshot>()) < 0f, "No staff -> -1");
            });

            RunTest("22. Storage Tab Per-Item Dispatch Routing (Keep / Warehouse / Importer) & Per-Trip Unit Caps", () =>
            {
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter { Money = 1000f };
                var dispatch = new FarmWarehouseDispatchService(config);

                string farmAddr = "500|orchard_rd";
                string whAddr = "900|central_wh";
                world.DestinationWarehouses.Add(new WarehouseDestinationSnapshot
                {
                    AddressKey = whAddr,
                    BusinessName = "Meridian Warehouse",
                    StorageShelfCount = 20
                });
                world.VehiclesByAddr[farmAddr] = new List<FarmVehicleSnapshot>
                {
                    new()
                    {
                        VehicleId = "truck_1",
                        MaxCargoBoxes = 20,
                        AssignedDriverId = "drv_1",
                        AssignedDriverName = "Alex",
                        IsDriverWorkingNow = true
                    }
                };

                world.AddStock(farmAddr, "ba:itemname_cheese", 100);
                world.AddStock(farmAddr, "ba:itemname_tomato", 80);
                world.AddStock(farmAddr, "ba:itemname_lettuce", 60);

                var farm = new FarmFacilityData
                {
                    FarmId = "farm_storage_test",
                    AddressKey = farmAddr,
                    BusinessName = "Premier Orchard",
                    DestinationWarehouseAddressKey = whAddr,
                    AutoDispatchToWarehouse = true
                };

                FarmWarehouseDispatchService.SetItemRule(farm, "ba:itemname_cheese", ItemDispatchAction.SendToWarehouse, 30);
                FarmWarehouseDispatchService.SetItemRule(farm, "ba:itemname_tomato", ItemDispatchAction.SellToImporter, 25);
                FarmWarehouseDispatchService.SetItemRule(farm, "ba:itemname_lettuce", ItemDispatchAction.KeepInFarm, 0);

                dispatch.SyncLogisticsSnapshot(farm, world, requireStaff: true);
                var res = dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true, econ, currentDay: 3);

                Assert(world.GetPhysicalItemStock(whAddr, "ba:itemname_cheese") == 30,
                    $"Expected 30 cheese in warehouse, got {world.GetPhysicalItemStock(whAddr, "ba:itemname_cheese")}");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese") == 70,
                    $"Expected 70 cheese remaining in farm, got {world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese")}");

                Assert(world.GetPhysicalItemStock(whAddr, "ba:itemname_tomato") == 0,
                    "Tomatoes routed to Importer must not enter warehouse");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_tomato") == 55,
                    $"Expected 55 tomatoes remaining in farm (80 - 25), got {world.GetPhysicalItemStock(farmAddr, "ba:itemname_tomato")}");
                Assert(Math.Abs(res.TotalRevenueEarned - (25 * 8f)) < 0.01f,
                    $"Expected $200 importer revenue, got ${res.TotalRevenueEarned}");
                Assert(Math.Abs(econ.Money - 1200f) < 0.01f,
                    $"Expected player money $1200, got ${econ.Money}");

                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_lettuce") == 60,
                    $"Lettuce set to KeepInFarm must remain 60, got {world.GetPhysicalItemStock(farmAddr, "ba:itemname_lettuce")}");
                Assert(res.TotalUnitsDispatched == 55,
                    $"Expected 55 total units dispatched (30 + 25), got {res.TotalUnitsDispatched}");

                // Importer-only dispatch works even when no destination warehouse is selected
                farm.DestinationWarehouseAddressKey = string.Empty;
                farm.DestinationWarehouseName = string.Empty;
                dispatch.SyncLogisticsSnapshot(farm, world, requireStaff: true);
                var res2 = dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true, econ, currentDay: 3);
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_tomato") == 30,
                    $"Expected 30 tomatoes left after second importer round (55 - 25), got {world.GetPhysicalItemStock(farmAddr, "ba:itemname_tomato")}");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese") == 70,
                    "Cheese (SendToWarehouse) must remain untouched when no warehouse is selected");
                Assert(res2.TotalUnitsDispatched == 25,
                    $"Expected 25 units dispatched in importer-only round, got {res2.TotalUnitsDispatched}");

                // Save/Load roundtrip preserves ItemDispatchRules (including KeepInFarmLimit)
                FarmWarehouseDispatchService.SetItemRule(farm, "ba:itemname_tomato", ItemDispatchAction.SellToImporter, 25, keepInFarmLimit: 10);
                var save = new FarmSaveData();
                save.Farms.Add(farm);
                var loaded = FarmSaveManager.DeserializeAndMigrate(FarmSaveManager.Serialize(save));
                var loadedRule = FarmWarehouseDispatchService.GetItemRule(loaded.Farms[0], "ba:itemname_tomato");
                Assert(loadedRule != null && loadedRule.Action == ItemDispatchAction.SellToImporter && loadedRule.MaxUnitsPerTrip == 25 && loadedRule.KeepInFarmLimit == 10,
                    "Save/Load roundtrip must preserve per-item dispatch rule, MaxUnitsPerTrip & KeepInFarmLimit");
            });

            RunTest("23. Keep-In-Farm Limit sells/dispatches only excess above threshold", () =>
            {
                var dispatch = new FarmWarehouseDispatchService(config);
                var world = new MockWorldAdapter();
                var econ = new MockEconomyAdapter { Money = 500f };

                string farmAddr = "farm_keep_limit_01";
                string whAddr = "wh_keep_limit_01";
                world.DestinationWarehouses.Add(new WarehouseDestinationSnapshot
                {
                    AddressKey = whAddr,
                    BusinessName = "Overflow WH",
                    StorageShelfCount = 100
                });
                world.VehiclesByAddr[farmAddr] = new List<FarmVehicleSnapshot>
                {
                    new()
                    {
                        VehicleId = "veh_keep_1",
                        MaxCargoBoxes = 50,
                        AssignedDriverId = "drv_keep_1",
                        AssignedDriverName = "Sam",
                        IsDriverWorkingNow = true
                    }
                };

                // 1200 milk: keep at most 500 in farm, sell excess (700) to Importer
                world.AddStock(farmAddr, "agrifarm:itemname_milk", 1200);
                // 450 manure: keep at most 500 in farm -> below limit, must sell 0
                world.AddStock(farmAddr, "agrifarm:itemname_manure", 450);
                // 300 cheese: keep at most 100 in farm, send excess to warehouse with max 80/trip
                world.AddStock(farmAddr, "ba:itemname_cheese", 300);

                var farm = new FarmFacilityData
                {
                    FarmId = "farm_keep_test",
                    AddressKey = farmAddr,
                    BusinessName = "Dairy Reserve Farm",
                    DestinationWarehouseAddressKey = whAddr,
                    AutoDispatchToWarehouse = true
                };

                FarmWarehouseDispatchService.SetItemRule(farm, "agrifarm:itemname_milk", ItemDispatchAction.SellToImporter, 0, keepInFarmLimit: 500);
                FarmWarehouseDispatchService.SetItemRule(farm, "agrifarm:itemname_manure", ItemDispatchAction.SellToImporter, 0, keepInFarmLimit: 500);
                FarmWarehouseDispatchService.SetItemRule(farm, "ba:itemname_cheese", ItemDispatchAction.SendToWarehouse, 80, keepInFarmLimit: 100);

                dispatch.SyncLogisticsSnapshot(farm, world, requireStaff: true);
                var res1 = dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true, econ, currentDay: 4);

                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_milk") == 500,
                    $"Expected 500 milk kept in farm, got {world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_milk")}");
                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_manure") == 450,
                    $"Expected 450 manure untouched (below 500 limit), got {world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_manure")}");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese") == 220,
                    $"Expected 220 cheese left in farm (300 - 80/trip cap), got {world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese")}");
                Assert(world.GetPhysicalItemStock(whAddr, "ba:itemname_cheese") == 80,
                    $"Expected 80 cheese in warehouse, got {world.GetPhysicalItemStock(whAddr, "ba:itemname_cheese")}");
                Assert(res1.TotalRevenueEarned > 0f,
                    $"Expected positive importer revenue from 700 excess milk, got ${res1.TotalRevenueEarned}");

                // Second round: milk is at 500 (no excess -> 0 sold), cheese drops 220 -> 140 -> third round 140 -> 100 (capped at keep limit)
                var res2 = dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true, econ, currentDay: 4);
                Assert(world.GetPhysicalItemStock(farmAddr, "agrifarm:itemname_milk") == 500,
                    "Milk at 500 must not be sold further");
                Assert(res2.TotalRevenueEarned == 0f,
                    $"Expected $0 importer revenue when stock <= keep limit, got ${res2.TotalRevenueEarned}");
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese") == 140,
                    $"Expected 140 cheese left after round 2, got {world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese")}");

                var res3 = dispatch.ProcessHourlyDispatch(farm, world, requireStaff: true, econ, currentDay: 4);
                Assert(world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese") == 100,
                    $"Expected 100 cheese kept in farm after round 3 (only 40 excess sent), got {world.GetPhysicalItemStock(farmAddr, "ba:itemname_cheese")}");
                Assert(world.GetPhysicalItemStock(whAddr, "ba:itemname_cheese") == 200,
                    $"Expected 200 total cheese sent to warehouse, got {world.GetPhysicalItemStock(whAddr, "ba:itemname_cheese")}");
            });

            Console.WriteLine($"\n=== Test Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }
    }

    internal sealed class MockRivalWorldAdapter : IRivalWorldAdapter
    {
        public bool IsAvailable => true;
        public Dictionary<string, string> ActiveFacilities { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> TakenOverAddresses { get; } = new(StringComparer.OrdinalIgnoreCase);
        public int EquipmentSyncCount { get; private set; }
        public int TotalLeasedCount { get; private set; }
        private int _nextAddr = 100;

        public RivalFacilityLeaseResult TryLeaseFacilityForCompetitor(CompetitorCompanyData comp, int currentDay)
        {
            TotalLeasedCount++;
            int num = _nextAddr++;
            string key = $"{num}|Industrial Ave";
            ActiveFacilities[key] = GameBusinessTypeRegistrar.GetBusinessTypeName(comp.BusinessType);
            return new RivalFacilityLeaseResult
            {
                Success = true,
                AddressKey = key,
                AddressDisplay = $"{num} Industrial Ave",
                Neighborhood = "Garment District",
                OwnerRivalId = $"rival_{num}",
                OwnerRivalName = $"Rival #{num}",
                DailyRent = 420f
            };
        }

        public RivalFacilityStatus CheckFacilityStatus(string addressKey, string expectedBusinessTypeName)
        {
            if (TakenOverAddresses.Contains(addressKey))
                return RivalFacilityStatus.TakenOverByPlayer;
            if (!ActiveFacilities.TryGetValue(addressKey, out var bt))
                return RivalFacilityStatus.Vacated;
            return string.Equals(bt, expectedBusinessTypeName, StringComparison.OrdinalIgnoreCase)
                ? RivalFacilityStatus.ActiveRival
                : RivalFacilityStatus.Vacated;
        }

        public bool TrySyncFacilityEquipment(CompetitorCompanyData comp)
        {
            EquipmentSyncCount++;
            return true;
        }

        public bool TryCloseFacility(string addressKey)
        {
            return ActiveFacilities.Remove(addressKey);
        }
    }
}
