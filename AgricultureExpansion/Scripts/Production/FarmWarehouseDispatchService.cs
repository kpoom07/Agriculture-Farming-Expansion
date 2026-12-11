#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Production
{
    public sealed class FarmDispatchResult
    {
        public int TotalUnitsDispatched { get; set; }
        public int BoxesUsed { get; set; }
        public float TotalRevenueEarned { get; set; }
        public bool DestinationWarehouseFull { get; set; }
        public bool MissingVehicle { get; set; }
        public bool MissingDriver { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Handles physical vehicle + on-shift driver produce dispatch from a Farm building
    /// (Entities.Warehouse) to a player-selected Destination Warehouse (ba:businesstype_warehouse).
    /// Zero teleport/free goods: strictly transfers real CargoInstance boxes bounded by
    /// the assigned/parked delivery vehicle's GetMaxCargoSize() and destination shelf capacity.
    /// </summary>
    public sealed class FarmWarehouseDispatchService
    {
        public const string ImporterExportAddressKey = "__IMPORTER_EXPORT__";
        public const string ImporterExportDisplayName = "Import / Export (ขายส่งท่าเรือ)";

        public static bool IsImporterExportDestination(string? addressKey)
            => string.Equals(addressKey, ImporterExportAddressKey, StringComparison.OrdinalIgnoreCase);

        private readonly FarmConfigDatabase _config;
        private readonly List<string> _dispatchableOutputIds;
        private readonly HashSet<string> _processedOutputIds;

        private static readonly HashSet<string> NeverDispatchItemIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "ba:itemname_water",
            "agrifarm:itemname_nutrientsolution",
            "agrifarm:itemname_fertilizer",
            "agrifarm:itemname_poultryfeed",
            "agrifarm:itemname_livestockfeed",
            "agrifarm:itemname_pigfeed",
            "agrifarm:itemname_pestcontrol",
            "agrifarm:itemname_emptybottle",
            "agrifarm:itemname_eggcartonempty",
            "agrifarm:itemname_manure",
            "agrifarm:itemname_washedproduce",
            "agrifarm:itemname_pasteurizedmilk",
            "agrifarm:itemname_pressedjuice",
            "agrifarm:itemname_gradedeggs"
        };

        public FarmWarehouseDispatchService(FarmConfigDatabase config)
        {
            _config = config;
            _dispatchableOutputIds = BuildDispatchableOutputItemIds(config, out _processedOutputIds);
        }

        private static List<string> BuildDispatchableOutputItemIds(FarmConfigDatabase config, out HashSet<string> processedOutputs)
        {
            var processedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var inputsToExclude = new HashSet<string>(NeverDispatchItemIds, StringComparer.OrdinalIgnoreCase);
            foreach (var c in config.Crops)
            {
                if (!string.IsNullOrWhiteSpace(c.SeedItemId))
                    inputsToExclude.Add(c.SeedItemId);
            }
            foreach (var a in config.Animals)
            {
                if (a.FeedItemIds == null) continue;
                foreach (var f in a.FeedItemIds)
                {
                    if (!string.IsNullOrWhiteSpace(f))
                        inputsToExclude.Add(f);
                }
            }

            var ordered = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void TryAdd(string? itemId, bool isProcessed)
            {
                if (string.IsNullOrWhiteSpace(itemId))
                    return;
                if (inputsToExclude.Contains(itemId!))
                    return;
                if (isProcessed)
                    processedSet.Add(itemId!);
                if (seen.Add(itemId!))
                    ordered.Add(itemId!);
            }

            // Finished processed goods first (higher value), then fresh produce & animal outputs
            foreach (var r in config.Recipes)
            {
                TryAdd(r.OutputItemId, isProcessed: true);
                TryAdd(r.ByproductItemId, isProcessed: true);
            }
            foreach (var c in config.Crops)
                TryAdd(c.OutputItemId, isProcessed: false);
            foreach (var a in config.Animals)
            {
                TryAdd(a.OutputItemId, isProcessed: false);
                TryAdd(a.ByproductItemId, isProcessed: false);
            }

            processedOutputs = processedSet;
            return ordered;
        }

        public static bool IsDriverCapableSkill(string? skillName)
        {
            if (string.IsNullOrWhiteSpace(skillName))
                return false;

            string s = skillName!.ToLowerInvariant();
            return s.Contains("driver") ||
                   s.Contains("delivery") ||
                   s.Contains("warehouse") ||
                   s.Contains("logistics") ||
                   string.Equals(s, GameSkillRegistrar.SkillWarehouseWorker, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Syncs the farm's vehicle count, active driver count, per-trip box capacity,
        /// and validates its selected Destination Warehouse against live player buildings.
        /// </summary>
        public void SyncLogisticsSnapshot(FarmFacilityData farm, IFarmWorldAdapter world, bool requireStaff)
        {
            var vehicles = world.GetFarmVehicles(farm.AddressKey);
            var staff = world.GetEmployeesAtAddress(farm.AddressKey);

            farm.AssignedVehicleCount = vehicles.Count;
            farm.TotalVehicleCargoBoxes = vehicles.Sum(v => Math.Max(0, v.MaxCargoBoxes));

            // Count all assigned drivers (both slot-bound drivers & driver-capable farm staff), regardless of current shift hour
            var allAssignedDriverIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var v in vehicles)
            {
                if (!string.IsNullOrWhiteSpace(v.AssignedDriverId))
                    allAssignedDriverIds.Add(v.AssignedDriverId);
            }
            foreach (var e in staff)
            {
                if (!string.IsNullOrWhiteSpace(e.EmployeeId) && IsDriverCapableSkill(e.PrimarySkillName))
                    allAssignedDriverIds.Add(e.EmployeeId);
            }
            farm.AssignedDriverCount = allAssignedDriverIds.Count;

            // Validate selected destination warehouse (or special Import/Export wholesale selling destination)
            if (IsImporterExportDestination(farm.DestinationWarehouseAddressKey))
            {
                farm.DestinationWarehouseName = ImporterExportDisplayName;
            }
            else if (!string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey))
            {
                var warehouses = world.GetPlayerDestinationWarehouses();
                var dest = warehouses.FirstOrDefault(w =>
                    string.Equals(w.AddressKey, farm.DestinationWarehouseAddressKey, StringComparison.OrdinalIgnoreCase));
                if (dest != null)
                {
                    farm.DestinationWarehouseName = dest.BusinessName;
                }
                else
                {
                    // Warehouse was sold or converted away
                    farm.DestinationWarehouseAddressKey = string.Empty;
                    farm.DestinationWarehouseName = string.Empty;
                    farm.AutoDispatchToWarehouse = false;
                }
            }
            else
            {
                farm.DestinationWarehouseName = string.Empty;
            }

            ComputeActiveDispatchFleet(vehicles, staff, requireStaff, out int activeDrivers, out int activeBoxesPerTrip);
            farm.ActiveDriverCount = activeDrivers;
            farm.ActiveVehicleCargoBoxesPerTrip = activeBoxesPerTrip;
        }

        private static void ComputeActiveDispatchFleet(
            List<FarmVehicleSnapshot> vehicles,
            List<FarmEmployeeSnapshot> staff,
            bool requireStaff,
            out int activeDriverCount,
            out int activeCargoBoxesPerTrip)
        {
            activeDriverCount = 0;
            activeCargoBoxesPerTrip = 0;

            if (vehicles.Count == 0)
                return;

            if (!requireStaff)
            {
                activeCargoBoxesPerTrip = vehicles.Sum(v => Math.Max(0, v.MaxCargoBoxes));
                activeDriverCount = vehicles.Count;
                return;
            }

            var usedDriverIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var vehiclesNeedingDriver = new List<FarmVehicleSnapshot>();

            // Pass 1: Vehicles with an explicitly assigned slot driver who is currently working
            foreach (var v in vehicles)
            {
                if (v.MaxCargoBoxes <= 0)
                    continue;

                if (!string.IsNullOrWhiteSpace(v.AssignedDriverId) && v.IsDriverWorkingNow)
                {
                    usedDriverIds.Add(v.AssignedDriverId);
                    activeDriverCount++;
                    activeCargoBoxesPerTrip += v.MaxCargoBoxes;
                }
                else
                {
                    vehiclesNeedingDriver.Add(v);
                }
            }

            if (vehiclesNeedingDriver.Count == 0)
                return;

            // Pass 2: Match remaining parked/unassigned vehicles to on-shift driver-capable farm staff
            // (prioritize dedicated drivers / warehouse workers first)
            var freeDrivers = staff
                .Where(e => !e.IsAbsent && e.IsWorkingNow &&
                            !usedDriverIds.Contains(e.EmployeeId) &&
                            IsDriverCapableSkill(e.PrimarySkillName))
                .ToList();

            // Prefer larger vehicles first when drivers are scarce
            foreach (var v in vehiclesNeedingDriver.OrderByDescending(x => x.MaxCargoBoxes))
            {
                if (freeDrivers.Count == 0)
                    break;

                var drv = freeDrivers[0];
                freeDrivers.RemoveAt(0);
                usedDriverIds.Add(drv.EmployeeId);
                activeDriverCount++;
                activeCargoBoxesPerTrip += v.MaxCargoBoxes;
            }
        }

        /// <summary>
        /// Executes one hourly delivery dispatch from <paramref name="farm"/> to its selected
        /// Destination Warehouse or Import/Export wholesale buyer using active farm delivery vehicles and on-shift drivers.
        /// </summary>
        public FarmDispatchResult ProcessHourlyDispatch(
            FarmFacilityData farm,
            IFarmWorldAdapter world,
            bool requireStaff,
            IFarmEconomyAdapter? economy = null,
            int currentDay = 1)
        {
            var result = new FarmDispatchResult();

            if (!farm.AutoDispatchToWarehouse || string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey))
                return result;

            bool isImporterExport = IsImporterExportDestination(farm.DestinationWarehouseAddressKey);
            WarehouseDestinationSnapshot? dest = null;

            if (isImporterExport)
            {
                farm.DestinationWarehouseName = ImporterExportDisplayName;
            }
            else
            {
                if (string.Equals(farm.AddressKey, farm.DestinationWarehouseAddressKey, StringComparison.OrdinalIgnoreCase))
                    return result;

                var warehouses = world.GetPlayerDestinationWarehouses();
                dest = warehouses.FirstOrDefault(w =>
                    string.Equals(w.AddressKey, farm.DestinationWarehouseAddressKey, StringComparison.OrdinalIgnoreCase));
                if (dest == null || dest.IsTemporarilyClosed)
                    return result;

                farm.DestinationWarehouseName = dest.BusinessName;
            }

            if (farm.AssignedVehicleCount <= 0)
            {
                result.MissingVehicle = true;
                result.Summary = "No delivery vehicle at farm";
                farm.LastDispatchSummary = result.Summary;
                return result;
            }

            if (requireStaff && farm.ActiveDriverCount <= 0)
            {
                result.MissingDriver = true;
                result.Summary = "Waiting for on-shift driver";
                farm.LastDispatchSummary = result.Summary;
                return result;
            }

            int remainingBoxes = farm.ActiveVehicleCargoBoxesPerTrip;
            if (remainingBoxes <= 0)
                return result;

            var localReserves = BuildLocalProcessingReserveMap(farm);
            var dispatchedParts = new List<string>();
            float totalExportRevenue = 0f;

            foreach (var itemId in _dispatchableOutputIds)
            {
                if (remainingBoxes <= 0)
                    break;

                if (farm.DispatchMode == FarmDispatchMode.ProcessedOnly && !_processedOutputIds.Contains(itemId))
                    continue;

                if (farm.DispatchMode == FarmDispatchMode.KeepProcessingInputs && localReserves.ContainsKey(itemId))
                    continue;

                int stock = world.GetPhysicalItemStock(farm.AddressKey, itemId);
                if (stock <= 0)
                    continue;

                int reserve = localReserves.TryGetValue(itemId, out var rQty) ? rQty : 0;
                int sendable = stock - reserve;
                if (sendable <= 0)
                    continue;

                int boxSize = Math.Max(1, world.GetItemBoxSize(itemId));
                int maxUnitsByCargo = remainingBoxes * boxSize;
                int unitsToTry = Math.Min(sendable, maxUnitsByCargo);
                if (unitsToTry <= 0)
                    continue;

                float wholesalePrice = world.GetItemWholesalePrice(itemId);
                int moved;

                if (isImporterExport)
                {
                    moved = world.TryConsumePhysicalItemStock(farm.AddressKey, itemId, unitsToTry);
                    if (moved <= 0)
                        continue;

                    totalExportRevenue += moved * wholesalePrice;
                }
                else
                {
                    // Deposit into destination first to confirm real shelf space, then consume from farm
                    int deposited = world.TryDepositPhysicalItemStock(dest!.AddressKey, itemId, unitsToTry, wholesalePrice);
                    if (deposited <= 0)
                    {
                        result.DestinationWarehouseFull = true;
                        continue;
                    }

                    int consumed = world.TryConsumePhysicalItemStock(farm.AddressKey, itemId, deposited);
                    if (consumed < deposited)
                    {
                        // Defensive rollback so total world stock is never duplicated
                        int excess = deposited - consumed;
                        world.TryConsumePhysicalItemStock(dest.AddressKey, itemId, excess);
                        deposited = consumed;
                    }

                    if (deposited <= 0)
                        continue;

                    moved = deposited;
                }

                int boxesUsed = Math.Max(1, (int)Math.Ceiling((double)moved / boxSize));
                remainingBoxes = Math.Max(0, remainingBoxes - boxesUsed);
                result.BoxesUsed += boxesUsed;
                result.TotalUnitsDispatched += moved;
                farm.TodayUnitsDispatched += moved;
                farm.TodayKpi.TotalUnitsDispatched += moved;

                if (dispatchedParts.Count < 3)
                    dispatchedParts.Add($"{moved}x {itemId}");
            }

            if (isImporterExport && totalExportRevenue > 0f)
            {
                economy?.TryEarnMoney(totalExportRevenue, "agrifarm_export_sales", currentDay, showNotification: false);
                result.TotalRevenueEarned = totalExportRevenue;
                farm.TodayExportRevenue += totalExportRevenue;
            }

            if (result.TotalUnitsDispatched > 0)
            {
                result.Summary = isImporterExport
                    ? $"ขาย Import/Export {result.TotalUnitsDispatched} ชิ้น ({result.BoxesUsed} กล่อง) +${totalExportRevenue:N0}"
                    : $"Sent {result.TotalUnitsDispatched} units ({result.BoxesUsed} boxes) -> {dest!.BusinessName}";
                farm.LastDispatchSummary = result.Summary;
            }
            else if (result.DestinationWarehouseFull && dest != null)
            {
                result.Summary = $"Destination full: {dest.BusinessName}";
                farm.LastDispatchSummary = result.Summary;
            }

            return result;
        }

        /// <summary>
        /// Reserves up to 2 batches of any produce item that is actively consumed by an enabled
        /// ProcessingMachine inside the same farm so auto-dispatch doesn't starve local processing.
        /// </summary>
        private Dictionary<string, int> BuildLocalProcessingReserveMap(FarmFacilityData farm)
        {
            var reserves = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var st in farm.Stations)
            {
                if (!st.IsEnabled || st.Kind != StationKind.ProcessingMachine || string.IsNullOrWhiteSpace(st.SelectedRecipeId))
                    continue;

                var recipe = _config.GetRecipe(st.SelectedRecipeId);
                if (recipe?.Inputs == null)
                    continue;

                foreach (var ing in recipe.Inputs)
                {
                    if (ing.Quantity <= 0)
                        continue;

                    int needed = ing.Quantity * 2;
                    foreach (var candId in ing.GetAllAcceptedItemIds())
                    {
                        reserves[candId] = (reserves.TryGetValue(candId, out var cur) ? cur : 0) + needed;
                    }
                }
            }

            return reserves;
        }
    }
}
