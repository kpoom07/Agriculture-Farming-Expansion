#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgricultureExpansion.Biosecurity;
using AgricultureExpansion.Core;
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
                Assert(config.Balance.SchemaVersion == 1, "Expected schema version 1");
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
                Assert(restored.SchemaVersion == 1 && restored.Farms.Count == 1 && restored.LastProcessedDay == 5, "Save/Load roundtrip mismatch");
            });

            Console.WriteLine($"\n=== Test Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }
    }
}
