#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Biosecurity;
using AgricultureExpansion.Competition;
using AgricultureExpansion.Education;
using AgricultureExpansion.Farming;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Livestock;
using AgricultureExpansion.Models;
using AgricultureExpansion.Production;

namespace AgricultureExpansion.Core
{
    public sealed class FarmTickSummary
    {
        public bool Processed { get; set; }
        public int TotalHarvested { get; set; }
        public int TotalProcessed { get; set; }
        public int TotalDispatched { get; set; }
        public bool AnyStorageFull { get; set; }
        public bool AnyPestOutbreak { get; set; }
        public float TotalUpkeepCharged { get; set; }
        public int CompetitorNewsCount { get; set; }
    }

    /// <summary>
    /// Master coordinator synchronizing physical world state (placed stations & hired staff)
    /// and running idempotent hourly/daily simulation ticks.
    /// </summary>
    public sealed class FarmSimulationCoordinator
    {
        public FarmConfigDatabase Config { get; }
        public IFarmWorldAdapter World { get; }
        public IFarmEconomyAdapter Economy { get; }
        public IEducationAdapter EducationAdapter { get; }
        public CropSimulationService Crops { get; }
        public LivestockSimulationService Livestock { get; }
        public ProcessingService Processing { get; }
        public FarmWarehouseDispatchService Dispatch { get; }
        public PestAndDiseaseService Biosecurity { get; }
        public CompetitorAIService Competitors { get; }
        public AgriUniversityService University { get; }

        public FarmSimulationCoordinator(
            FarmConfigDatabase config,
            IFarmWorldAdapter world,
            IFarmEconomyAdapter economy,
            IEducationAdapter? educationAdapter = null,
            IRivalWorldAdapter? rivalWorldAdapter = null)
        {
            Config = config;
            World = world;
            Economy = economy;
            EducationAdapter = educationAdapter ?? new AgriEducationAdapter();
            Crops = new CropSimulationService(config);
            Livestock = new LivestockSimulationService(config);
            Processing = new ProcessingService(config);
            Dispatch = new FarmWarehouseDispatchService(config);
            Biosecurity = new PestAndDiseaseService(config);
            Competitors = new CompetitorAIService(config, rivalWorldAdapter);
            University = new AgriUniversityService(config, economy, EducationAdapter);
        }

        public void SyncWithNativeWorld(FarmSaveData saveData, int currentDay, bool requireConnectedLines = true, bool requireStaff = true)
        {
            if (!World.IsAvailable)
                return;

            var nativeFarms = World.GetPlayerFarms();
            var activeAddresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var snap in nativeFarms)
            {
                activeAddresses.Add(snap.AddressKey);
                var farm = saveData.Farms.FirstOrDefault(f =>
                    string.Equals(f.AddressKey, snap.AddressKey, StringComparison.OrdinalIgnoreCase));

                if (farm == null)
                {
                    farm = new FarmFacilityData
                    {
                        FarmId = "farm_" + Math.Abs(snap.AddressKey.GetHashCode()),
                        AddressKey = snap.AddressKey,
                        BusinessName = snap.BusinessName,
                        BusinessTypeName = snap.BusinessTypeName,
                        Kind = snap.Kind,
                        Neighborhood = snap.Neighborhood,
                        TodayKpi = new FarmDailyKpi { Day = currentDay }
                    };
                    saveData.Farms.Add(farm);
                }
                else
                {
                    farm.BusinessName = snap.BusinessName;
                    farm.BusinessTypeName = snap.BusinessTypeName;
                    farm.Kind = snap.Kind;
                    farm.Neighborhood = snap.Neighborhood;
                }

                farm.IsTemporarilyClosed = snap.IsTemporarilyClosed;
                SyncPlacedStations(farm, snap.PlacedStations);
                SyncStaffSnapshot(farm);
                Dispatch.SyncLogisticsSnapshot(farm, World, requireStaff);
                RebuildRoutineAlerts(farm, currentDay, requireConnectedLines);
            }

            // Remove farms whose buildings were sold/closed by the player
            saveData.Farms.RemoveAll(f => !activeAddresses.Contains(f.AddressKey));
        }

        private void SyncPlacedStations(FarmFacilityData farm, List<PlacedStationSnapshot> placed)
        {
            var presentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            farm.WaterTankCount = 0;
            farm.NutrientTankCount = 0;
            farm.LedGrowLightCount = 0;
            farm.ClimateControlCount = 0;
            farm.IrrigationCount = 0;
            farm.FeedTroughCount = 0;
            farm.WaterTroughCount = 0;
            farm.MilkingMachineCount = 0;
            farm.VentilationCount = 0;
            farm.StorageRackCount = 0;
            farm.ColdStorageCount = 0;
            farm.ConveyorCount = 0;
            farm.LoadingStationCount = 0;

            foreach (var p in placed)
            {
                switch (p.EquipmentId)
                {
                    case "water_tank": farm.WaterTankCount++; break;
                    case "nutrient_tank":
                    case "fertilizer_mixer":
                        farm.NutrientTankCount++;
                        break;
                    case "led_grow_light": farm.LedGrowLightCount++; break;
                    case "climate_control": farm.ClimateControlCount++; break;
                    case "irrigation_system": farm.IrrigationCount++; break;
                    case "feed_trough": farm.FeedTroughCount++; break;
                    case "water_trough": farm.WaterTroughCount++; break;
                    case "milking_machine":
                    case "milk_tank":
                        farm.MilkingMachineCount++;
                        break;
                    case "ventilation_unit": farm.VentilationCount++; break;
                    case "farm_storage_rack": farm.StorageRackCount++; break;
                    case "farm_cold_storage": farm.ColdStorageCount++; break;
                    case "conveyor_belt": farm.ConveyorCount++; break;
                    case "loading_station":
                        farm.LoadingStationCount++;
                        farm.StorageRackCount++;
                        break;
                }

                if (p.Kind == StationKind.Support || p.Kind == StationKind.Storage)
                    continue;

                presentIds.Add(p.InstanceId);
                var existing = farm.Stations.FirstOrDefault(s =>
                    string.Equals(s.InstanceId, p.InstanceId, StringComparison.OrdinalIgnoreCase));

                if (existing == null)
                {
                    var st = new FarmStationState
                    {
                        InstanceId = p.InstanceId,
                        EquipmentId = p.EquipmentId,
                        Kind = p.Kind,
                        IsEnabled = true,
                        Condition = 100f
                    };
                    // Sensible defaults for newly placed stations (player can change anytime in Dashboard)
                    if (st.Kind == StationKind.CropStation) st.SelectedCropId = "lettuce";
                    else if (st.Kind == StationKind.OrchardStation) st.SelectedCropId = "apple_tree";
                    else if (st.EquipmentId == "compost_bin") st.SelectedRecipeId = "organic_compost";
                    farm.Stations.Add(st);
                }
            }

            // Safely remove stations whose physical furniture was picked up or demolished
            farm.Stations.RemoveAll(s => !presentIds.Contains(s.InstanceId));

            // Rebuild modular production line topology (conveyor chains, pipe manifolds, adjacent native shelves)
            ProductionLineService.RebuildTopology(farm, placed, Config);

            // Update environmental readings based on placed climate equipment
            farm.TemperatureC = farm.ClimateControlCount > 0 ? 22f : 25.5f;
            farm.HumidityPct = farm.ClimateControlCount > 0 ? 64f : 52f;
        }

        /// <summary>
        /// Skill-scaled station coverage per worker: 0% skill -> 3 stations, 100% skill -> 9 stations.
        /// </summary>
        public static float ComputeWorkerStationCapacity(float skillPct)
        {
            float clamped = Math.Max(0f, Math.Min(100f, skillPct));
            return 3f + (clamped / 100f) * 6f;
        }

        /// <summary>
        /// Average primary-skill % of on-shift machine operators. Cleaners and drivers/warehouse logistics staff
        /// are excluded unless they are the only people on shift. Returns -1 when nobody is on shift.
        /// </summary>
        public static float ComputeOperatorAverageSkill(IEnumerable<FarmEmployeeSnapshot> staff)
        {
            var onShift = staff.Where(e => !e.IsAbsent && e.IsWorkingNow).ToList();
            if (onShift.Count == 0)
                return -1f;

            var operators = onShift
                .Where(e => !(e.PrimarySkillName ?? string.Empty).ToLowerInvariant().Contains("cleaning") &&
                            !FarmWarehouseDispatchService.IsDriverCapableSkill(e.PrimarySkillName))
                .ToList();
            if (operators.Count == 0)
                operators = onShift;

            return operators.Average(e => Math.Max(0f, Math.Min(100f, e.PrimarySkillPct)));
        }

        private void SyncStaffSnapshot(FarmFacilityData farm)
        {
            var staff = World.GetEmployeesAtAddress(farm.AddressKey);
            farm.AssignedStaffCount = staff.Count;
            farm.ActiveOnShiftStaffCount = staff.Count(e => !e.IsAbsent && e.IsWorkingNow);
            farm.AssignedStaffStationCapacity = staff.Sum(e => ComputeWorkerStationCapacity(e.PrimarySkillPct));
            farm.ActiveStaffStationCapacity = staff
                .Where(e => !e.IsAbsent && e.IsWorkingNow)
                .Sum(e => ComputeWorkerStationCapacity(e.PrimarySkillPct));
            farm.ActiveOperatorAvgSkillPct = ComputeOperatorAverageSkill(staff);
            farm.DailyStaffWageEstimate = staff.Sum(e => e.HourlyWage * (e.AssignedWeeklyHours / 7f));
            farm.TodayKpi.DailyEmployeeWageEstimate = farm.DailyStaffWageEstimate;
        }

        public FarmTickSummary ProcessHourlyTick(
            FarmSaveData saveData,
            int currentDay,
            int currentHour,
            float growthSpeedMultiplier,
            bool requireStaff,
            bool requireConnectedLines = true)
        {
            var summary = new FarmTickSummary();
            int hourKey = currentDay * 24 + currentHour;
            if (hourKey <= saveData.LastProcessedHourKey)
                return summary;

            saveData.LastProcessedHourKey = hourKey;
            summary.Processed = true;

            SyncWithNativeWorld(saveData, currentDay, requireConnectedLines);
            var eduMod = University.GetEducationModifiers(saveData.Education);
            float effectiveGrowthMult = growthSpeedMultiplier * eduMod.HydroSpeedMultiplier;

            foreach (var farm in saveData.Farms)
            {
                if (farm.IsTemporarilyClosed)
                    continue;

                bool staffedNow = World.IsFarmActivelyStaffedNow(farm.AddressKey, currentHour, requireStaff);
                int activeStations = farm.Stations.Count(s => s.IsEnabled);
                int chainedStations = farm.Stations.Count(s => s.IsEnabled && !string.IsNullOrEmpty(s.LineId));
                int effectiveStationLoad = Math.Max(0, activeStations - (int)Math.Floor(chainedStations * 0.35f));
                float staffEfficiency = ComputeStaffEfficiency(farm, staffedNow, effectiveStationLoad, requireStaff);

                int runningCount = 0;
                foreach (var station in farm.Stations
                             .OrderBy(s => string.IsNullOrEmpty(s.LineId) ? 1 : 0)
                             .ThenBy(s => s.LineId)
                             .ThenBy(s => s.LineStageIndex)
                             .ThenBy(s => s.Priority))
                {
                    if (station.Kind == StationKind.CropStation || station.Kind == StationKind.OrchardStation)
                    {
                        summary.TotalHarvested += Crops.ProcessHourlyStationTick(
                            farm, station, World, currentDay, currentHour, effectiveGrowthMult, staffEfficiency, requireStaff, requireConnectedLines);
                    }
                    else if (station.Kind == StationKind.LivestockPen)
                    {
                        summary.TotalHarvested += Livestock.ProcessHourlyPenTick(
                            farm, station, World, currentHour, growthSpeedMultiplier, staffEfficiency, requireStaff, requireConnectedLines);
                    }
                    else if (station.Kind == StationKind.ProcessingMachine)
                    {
                        summary.TotalProcessed += Processing.ProcessHourlyMachineTick(
                            farm, station, World, staffEfficiency, requireStaff, requireConnectedLines, farm.ActiveOperatorAvgSkillPct);
                    }

                    if (station.WorkState == StationWorkState.Running) runningCount++;
                    if (station.WorkState == StationWorkState.StorageFull) summary.AnyStorageFull = true;
                }

                farm.TodayKpi.EquipmentUtilizationPct = activeStations > 0
                    ? (runningCount * 100f) / activeStations
                    : 0f;

                // Physical vehicle + driver produce dispatch to selected Destination Warehouse or Import/Export
                Dispatch.SyncLogisticsSnapshot(farm, World, requireStaff);
                var dispatchRes = Dispatch.ProcessHourlyDispatch(farm, World, requireStaff, Economy, currentDay);
                summary.TotalDispatched += dispatchRes.TotalUnitsDispatched;
                if (dispatchRes.DestinationWarehouseFull)
                {
                    farm.Alerts.RemoveAll(a => a.AlertId == "dispatch_dest_full");
                    farm.Alerts.Add(new FarmAlert
                    {
                        AlertId = "dispatch_dest_full",
                        Severity = FarmAlertSeverity.Warning,
                        Message = $"Destination warehouse '{farm.DestinationWarehouseName}' storage shelves are full.",
                        CreatedDay = currentDay
                    });
                }
            }

            return summary;
        }

        public FarmTickSummary ProcessDailyTick(
            FarmSaveData saveData,
            int currentDay,
            bool enableUpkeep,
            bool enablePests,
            float pestRateMultiplier,
            Random? rng = null,
            bool enableCompetitors = true,
            float competitorAggressiveness = 1.0f)
        {
            var summary = new FarmTickSummary();
            if (currentDay <= saveData.LastProcessedDay)
                return summary;

            saveData.LastProcessedDay = currentDay;
            summary.Processed = true;

            SyncWithNativeWorld(saveData, currentDay);
            var eduMod = University.GetEducationModifiers(saveData.Education);
            University.ProcessDailyEducationLoans(saveData.Education, currentDay);

            foreach (var farm in saveData.Farms)
            {
                // Archive previous KPI and start fresh day
                if (farm.TodayKpi.Day > 0 && farm.TodayKpi.Day < currentDay)
                {
                    farm.KpiHistory.Add(farm.TodayKpi);
                    if (farm.KpiHistory.Count > 30)
                        farm.KpiHistory.RemoveAt(0);
                    farm.TodayKpi = new FarmDailyKpi { Day = currentDay };
                    farm.TodayUnitsDispatched = 0;
                    farm.TodayExportRevenue = 0f;
                }
                else
                {
                    farm.TodayKpi.Day = currentDay;
                }

                // Daily utilities & equipment maintenance (never duplicates native rent or native payroll!)
                if (enableUpkeep && !farm.IsTemporarilyClosed)
                {
                    float elecCost = 0f;
                    float maintCost = 0f;
                    float animalUpkeep = 0f;

                    foreach (var st in farm.Stations)
                    {
                        var eq = Config.GetEquipment(st.EquipmentId);
                        if (eq != null)
                        {
                            maintCost += eq.DailyMaintenance;
                            if (st.IsEnabled)
                                elecCost += eq.ElectricityPerDay * Config.Balance.ElectricityPricePerUnit;
                        }

                        if (st.Kind == StationKind.LivestockPen && st.AnimalCount > 0)
                        {
                            var animal = Config.GetAnimal(st.AnimalTypeId);
                            if (animal != null)
                                animalUpkeep += animal.DailyMaintenanceCost * st.AnimalCount;
                        }
                    }

                    // Support equipment electricity
                    elecCost += (farm.LedGrowLightCount * 15f + farm.ClimateControlCount * 32f + farm.ColdStorageCount * 26f + farm.VentilationCount * 18f) * Config.Balance.ElectricityPricePerUnit;

                    float totalDaily = (elecCost + maintCost + animalUpkeep) * eduMod.UpkeepCostMultiplier;
                    if (totalDaily > 0.5f)
                    {
                        Economy.TrySpendMoney(totalDaily, "agrifarm_daily_utilities_upkeep", currentDay, showNotification: false);
                        farm.TodayKpi.DailyUtilityCost = elecCost;
                        farm.TodayKpi.DailyMaintenanceCost = maintCost;
                        farm.TodayKpi.DailyAnimalUpkeepCost = animalUpkeep;
                        summary.TotalUpkeepCharged += totalDaily;
                    }
                }

                // Biosecurity check (mitigated by Plant Protection / Animal Biosecurity qualifications)
                if (Biosecurity.ProcessDailyBiosecurity(farm, currentDay, pestRateMultiplier * eduMod.PestRiskMultiplier, enablePests, rng))
                {
                    summary.AnyPestOutbreak = true;
                }

                // Refresh routine warnings
                RebuildRoutineAlerts(farm, currentDay);
            }

            // Section 23: Shared Market & AI Competitors daily cycle
            summary.CompetitorNewsCount = Competitors.ProcessDailyMarketAndCompetitors(
                saveData,
                currentDay,
                enableCompetitors,
                competitorAggressiveness);

            return summary;
        }

        public bool TryRepairStation(FarmFacilityData farm, FarmStationState station, int currentDay, out string message)
        {
            if (station.Condition >= 99.5f)
            {
                message = "Equipment is already in top condition.";
                return false;
            }

            var eq = Config.GetEquipment(station.EquipmentId);
            float basePrice = eq?.PurchasePrice ?? 1500f;
            float missingRatio = (100f - station.Condition) / 100f;
            float cost = Math.Max(25f, basePrice * Config.Balance.RepairCostRatio * missingRatio);

            if (!Economy.TrySpendMoney(cost, "agrifarm_equipment_repair", currentDay))
            {
                message = $"Insufficient funds to repair (${cost:N0} required).";
                return false;
            }

            station.Condition = 100f;
            if (station.WorkState == StationWorkState.Broken)
                station.WorkState = StationWorkState.Idle;
            station.StatusNote = "Repaired (100%)";
            RebuildRoutineAlerts(farm, currentDay);
            message = $"Repaired {station.EquipmentId} for ${cost:N0}.";
            return true;
        }

        private float ComputeStaffEfficiency(FarmFacilityData farm, bool staffedNow, int activeStations, bool requireStaff)
        {
            if (!requireStaff)
                return 1.0f;

            if (!staffedNow)
                return Config.Balance.UnworkedPenaltyMultiplier;

            float capacity = farm.ActiveStaffStationCapacity > 0f
                ? farm.ActiveStaffStationCapacity
                : Math.Max(1, farm.ActiveOnShiftStaffCount) * Math.Max(1, Config.Balance.MaxStationsPerWorkerFullEfficiency);
            if (activeStations <= capacity)
                return 1.0f;

            return Math.Max(0.25f, capacity / activeStations);
        }

        private void RebuildRoutineAlerts(FarmFacilityData farm, int currentDay, bool requireConnectedLines = true)
        {
            farm.Alerts.RemoveAll(a => a.Severity != FarmAlertSeverity.Critical);

            // Also prune resolved Critical pest/disease alerts if the target station was fixed or removed
            farm.Alerts.RemoveAll(a =>
                a.Severity == FarmAlertSeverity.Critical &&
                !string.IsNullOrWhiteSpace(a.StationInstanceId) &&
                !farm.Stations.Any(s =>
                    string.Equals(s.InstanceId, a.StationInstanceId, StringComparison.OrdinalIgnoreCase) &&
                    s.ActiveIssue != BiosecurityIssueType.None));

            if (farm.StorageRackCount + farm.ColdStorageCount == 0 && farm.Stations.Count > 0)
            {
                farm.Alerts.Add(new FarmAlert
                {
                    AlertId = "no_storage",
                    Severity = FarmAlertSeverity.Warning,
                    Message = "No Storage Shelf / Pallet Shelf / Industrial Fridge placed! Place native game shelves to store harvests.",
                    CreatedDay = currentDay
                });
            }

            if (farm.AssignedStaffCount == 0 && farm.Stations.Count > 0)
            {
                farm.Alerts.Add(new FarmAlert
                {
                    AlertId = "no_staff",
                    Severity = FarmAlertSeverity.Warning,
                    Message = "No employees assigned to this farm. Hire farm staff at a Recruitment Agency.",
                    CreatedDay = currentDay
                });
            }

            bool hasAnyDispatchTarget = !string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey) ||
                                        (farm.ItemDispatchRules != null && farm.ItemDispatchRules.Any(r =>
                                            r.Action == ItemDispatchAction.SendToWarehouse ||
                                            r.Action == ItemDispatchAction.SellToImporter));
            if (farm.AutoDispatchToWarehouse && hasAnyDispatchTarget)
            {
                if (farm.AssignedVehicleCount == 0)
                {
                    farm.Alerts.Add(new FarmAlert
                    {
                        AlertId = "dispatch_no_vehicle",
                        Severity = FarmAlertSeverity.Warning,
                        Message = "Auto-dispatch enabled, but no delivery vehicle is assigned or parked at this farm.",
                        CreatedDay = currentDay
                    });
                }
                else
                {
                    var vehicles = World.GetFarmVehicles(farm.AddressKey);
                    var staff = World.GetEmployeesAtAddress(farm.AddressKey);
                    bool hasAnyDriver = vehicles.Any(v => !string.IsNullOrWhiteSpace(v.AssignedDriverId)) ||
                                        staff.Any(e => FarmWarehouseDispatchService.IsDriverCapableSkill(e.PrimarySkillName));
                    if (!hasAnyDriver)
                    {
                        farm.Alerts.Add(new FarmAlert
                        {
                            AlertId = "dispatch_no_driver",
                            Severity = FarmAlertSeverity.Warning,
                            Message = "Auto-dispatch enabled, but no Driver / Warehouse Worker is assigned to this farm.",
                            CreatedDay = currentDay
                        });
                    }
                }
            }

            int broken = farm.Stations.Count(s => s.Condition <= Config.Balance.BreakdownConditionThreshold);
            if (broken > 0)
            {
                farm.Alerts.Add(new FarmAlert
                {
                    AlertId = "broken_eq",
                    Severity = FarmAlertSeverity.Warning,
                    Message = $"{broken} equipment station(s) broken and require repair.",
                    CreatedDay = currentDay
                });
            }

            if (requireConnectedLines)
            {
                int disconnected = farm.Stations.Count(s =>
                    s.IsEnabled &&
                    (s.WorkState == StationWorkState.MissingConnection || !string.IsNullOrEmpty(s.MissingConnectionsSummary)));
                if (disconnected > 0)
                {
                    farm.Alerts.Add(new FarmAlert
                    {
                        AlertId = "missing_connections",
                        Severity = FarmAlertSeverity.Warning,
                        Message = $"{disconnected} station(s) are missing required production-line connections (water/nutrients/troughs/milker/butchery/conveyor).",
                        CreatedDay = currentDay
                    });
                }
            }
        }
    }
}
