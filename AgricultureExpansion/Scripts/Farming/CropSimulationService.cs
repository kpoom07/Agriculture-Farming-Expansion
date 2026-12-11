#nullable enable
using System;
using System.Collections.Generic;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;
using AgricultureExpansion.Production;

namespace AgricultureExpansion.Farming
{
    /// <summary>
    /// Simulates Hydroponic Racks, Vertical Towers, and Indoor Orchard Planters.
    /// Strictly enforces real physical seed/water/nutrient consumption, staff presence,
    /// equipment condition, biosecurity penalties, and physical storage rack deposits.
    /// </summary>
    public sealed class CropSimulationService
    {
        public const string WaterItemId = "ba:itemname_water";
        public const string NutrientItemId = "agrifarm:itemname_nutrientsolution";
        public const string FertilizerItemId = "agrifarm:itemname_fertilizer";
        public const string CompostItemId = "agrifarm:itemname_compost";

        private readonly FarmConfigDatabase _config;

        public CropSimulationService(FarmConfigDatabase config)
        {
            _config = config;
        }

        public bool ConfigureStationCrop(FarmStationState station, string cropId, out string error)
        {
            error = string.Empty;
            if (station.Kind != StationKind.CropStation && station.Kind != StationKind.OrchardStation)
            {
                error = "Station is not a crop or orchard planter.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(cropId))
            {
                station.SelectedCropId = string.Empty;
                station.IsSeeded = false;
                station.IsMaturePerennial = false;
                station.GrowthProgressHours = 0f;
                station.WorkState = StationWorkState.Idle;
                return true;
            }

            var crop = _config.GetCrop(cropId);
            if (crop == null)
            {
                error = $"Unknown crop '{cropId}'.";
                return false;
            }

            if (station.Kind == StationKind.OrchardStation && !crop.IsPerennial)
            {
                error = "Orchard planters only support perennial fruit trees.";
                return false;
            }

            if (station.Kind == StationKind.CropStation && crop.IsPerennial)
            {
                error = "Hydroponic racks do not support perennial orchard trees.";
                return false;
            }

            if (!string.Equals(station.SelectedCropId, crop.Id, StringComparison.OrdinalIgnoreCase))
            {
                station.SelectedCropId = crop.Id;
                station.IsSeeded = false;
                station.IsMaturePerennial = false;
                station.GrowthProgressHours = 0f;
                station.QualityAccumulator = _config.Balance.BaseQualityScore;
                station.QualitySamples = 1;
                station.WorkState = StationWorkState.Idle;
            }

            return true;
        }

        public int ProcessHourlyStationTick(
            FarmFacilityData farm,
            FarmStationState station,
            IFarmWorldAdapter world,
            int currentDay,
            int currentHour,
            float growthSpeedMultiplier,
            float staffEfficiency,
            bool requireStaff,
            bool requireConnectedLines = true)
        {
            if (!station.IsEnabled)
            {
                station.WorkState = StationWorkState.Disabled;
                station.StatusNote = "Disabled";
                return 0;
            }

            if (station.Condition <= _config.Balance.BreakdownConditionThreshold)
            {
                station.WorkState = StationWorkState.Broken;
                station.StatusNote = "Broken - Repair required";
                return 0;
            }

            if (string.IsNullOrWhiteSpace(station.SelectedCropId))
            {
                station.WorkState = StationWorkState.Idle;
                station.StatusNote = "No crop selected";
                return 0;
            }

            var crop = _config.GetCrop(station.SelectedCropId);
            if (crop == null)
            {
                station.WorkState = StationWorkState.Idle;
                station.StatusNote = "Invalid crop config";
                return 0;
            }

            if (!ProductionLineService.ValidateCropStationConnections(station, requireConnectedLines, out var missingConn))
            {
                station.WorkState = StationWorkState.MissingConnection;
                station.MissingConnectionsSummary = missingConn;
                station.StatusNote = $"ต้องวางต่อกับ: {missingConn}";
                return 0;
            }
            station.MissingConnectionsSummary = string.Empty;

            var eqDef = _config.GetEquipment(station.EquipmentId);
            int slotCapacity = Math.Max(1, eqDef?.Capacity ?? 1);
            float speedMult = (eqDef?.SpeedMultiplier ?? 1f) * Math.Max(0.25f, growthSpeedMultiplier);

            // Step 1: Planting requires real seeds & on-shift staff (if enabled)
            if (!station.IsSeeded)
            {
                if (requireStaff && staffEfficiency <= 0.01f)
                {
                    station.WorkState = StationWorkState.WaitingForStaff;
                    station.StatusNote = "Waiting for on-shift staff to plant";
                    return 0;
                }

                int seedsNeeded = Math.Max(1, crop.SeedCost * slotCapacity);
                int availableSeeds = world.GetPhysicalItemStock(farm.AddressKey, crop.SeedItemId);
                if (availableSeeds < seedsNeeded)
                {
                    station.WorkState = StationWorkState.WaitingForInputs;
                    station.StatusNote = $"Need {seedsNeeded}x {crop.SeedItemId} in storage";
                    return 0;
                }

                int consumed = world.TryConsumePhysicalItemStock(farm.AddressKey, crop.SeedItemId, seedsNeeded);
                if (consumed < seedsNeeded)
                {
                    station.WorkState = StationWorkState.WaitingForInputs;
                    station.StatusNote = "Insufficient seeds in storage";
                    return 0;
                }

                station.IsSeeded = true;
                station.GrowthProgressHours = 0f;
                station.QualityAccumulator = CalculateCurrentQualityScore(farm, station, eqDef);
                station.QualitySamples = 1;
                station.WorkState = StationWorkState.Running;
                station.StatusNote = $"Planted {crop.DisplayName}";
            }

            // Step 2: Periodic Water & Nutrient/Fertilizer consumption (once every 8 in-game hours to avoid micro-tick spam)
            bool resourceOk = true;
            if (currentHour % 8 == 0)
            {
                int waterNeeded = Math.Max(1, (int)Math.Ceiling(crop.WaterPerDay / 3.0));
                int waterConsumed = world.TryConsumePhysicalItemStock(farm.AddressKey, WaterItemId, waterNeeded);
                if (waterConsumed < waterNeeded)
                {
                    resourceOk = false;
                    station.StatusNote = "Water shortage in storage";
                }
                else
                {
                    station.DailyWaterTicksServed++;
                }

                string nutItem = crop.IsPerennial ? FertilizerItemId : NutrientItemId;
                int nutNeeded = Math.Max(1, (int)Math.Ceiling(crop.NutrientPerDay / 3.0));
                int nutConsumed = world.TryConsumePhysicalItemStock(farm.AddressKey, nutItem, nutNeeded);
                if (nutConsumed < nutNeeded)
                {
                    // Allow quality/speed penalty instead of instant crop death
                    station.QualityAccumulator += Math.Max(15f, _config.Balance.PoorQualityThreshold - 10f);
                    station.QualitySamples++;
                    if (resourceOk)
                        station.StatusNote = $"Low {(crop.IsPerennial ? "Fertilizer" : "Nutrients")}";
                }
                else
                {
                    station.DailyNutrientTicksServed++;
                }
            }

            if (!resourceOk)
            {
                station.WorkState = StationWorkState.WaitingForInputs;
                station.QualityAccumulator += 25f;
                station.QualitySamples++;
                return 0;
            }

            // Step 3: Growth progression (automated systems grow slowly without staff, full speed with staff + LED/Irrigation)
            float supportSpeedBonus = 1.0f;
            if (farm.LedGrowLightCount > 0 && !crop.IsPerennial) supportSpeedBonus += 0.10f;
            if (farm.IrrigationCount > 0 && crop.IsPerennial) supportSpeedBonus += 0.12f;

            float pestPenalty = station.ActiveIssue != BiosecurityIssueType.None ? 0.55f : 1.0f;
            float effectiveStaffFactor = requireStaff ? Math.Max(0.35f, staffEfficiency) : 1.0f;
            float lineSpeed = ProductionLineService.GetLineSpeedMultiplier(station);

            float deltaHours = 1.0f * speedMult * supportSpeedBonus * lineSpeed * pestPenalty * effectiveStaffFactor;
            station.GrowthProgressHours += deltaHours;

            // Equipment wear
            station.Condition = Math.Max(0f, station.Condition - _config.Balance.EquipmentDailyWearPerHour);

            // Quality sampling
            float qSample = CalculateCurrentQualityScore(farm, station, eqDef);
            station.QualityAccumulator += qSample;
            station.QualitySamples++;
            float avgQuality = station.QualityAccumulator / Math.Max(1, station.QualitySamples);
            station.CurrentQuality = ClassifyQuality(avgQuality);

            // Step 4: Check Harvest Ready
            float requiredHours = (crop.IsPerennial && station.IsMaturePerennial && crop.RegrowHours > 0)
                ? crop.RegrowHours
                : crop.GrowthHours;

            if (station.GrowthProgressHours < requiredHours)
            {
                station.WorkState = station.ActiveIssue != BiosecurityIssueType.None
                    ? StationWorkState.Infested
                    : StationWorkState.Running;
                int pct = (int)Math.Min(99, Math.Round((station.GrowthProgressHours / Math.Max(1f, requiredHours)) * 100f));
                station.StatusNote = $"Growing {crop.DisplayName} ({pct}%) [{station.CurrentQuality}]";
                return 0;
            }

            // Harvest requires on-shift staff (physical labor!)
            if (requireStaff && staffEfficiency <= 0.01f)
            {
                station.WorkState = StationWorkState.ReadyToHarvest;
                station.StatusNote = $"Ready to harvest {crop.DisplayName} (awaiting staff)";
                return 0;
            }

            // Calculate yield based on slot capacity, quality, and pest impact
            float yieldMult = station.CurrentQuality switch
            {
                ProduceQuality.Poor => 0.70f,
                ProduceQuality.Normal => 1.00f,
                ProduceQuality.Good => 1.15f,
                ProduceQuality.Premium => 1.30f,
                _ => 1.0f
            };
            if (station.ActiveIssue != BiosecurityIssueType.None)
                yieldMult *= 0.75f;

            int harvestQty = Math.Max(1, (int)Math.Round(crop.BaseYield * slotCapacity * yieldMult));
            float priceMult = GetQualityPriceMultiplier(station.CurrentQuality);
            int deposited = ProductionLineService.DeliverOutputToLineOrStorage(
                farm, station, world, _config, crop.OutputItemId, harvestQty, crop.WholesalePrice * priceMult);

            if (deposited <= 0)
            {
                station.WorkState = StationWorkState.StorageFull;
                station.StatusNote = "Native storage shelves full - cannot harvest";
                return 0;
            }

            // Deposit organic waste/trimming into storage if space permits (feeds Compost loop)
            if (crop.WastePerHarvest > 0)
            {
                int wasteDeposited = world.TryDepositPhysicalItemStock(farm.AddressKey, CompostItemId, crop.WastePerHarvest, 1f);
                farm.TodayKpi.TotalWasteGenerated += crop.WastePerHarvest;
                if (wasteDeposited == 0)
                    farm.CleanlinessScore = Math.Max(0f, farm.CleanlinessScore - 1.5f);
            }

            farm.TodayKpi.TotalUnitsHarvested += deposited;
            farm.TodayKpi.EstimatedOutputValue += deposited * crop.WholesalePrice * priceMult;

            // Reset cycle cleanly (perennial trees stay seeded and regrow!)
            station.GrowthProgressHours = 0f;
            if (crop.IsPerennial)
            {
                station.IsMaturePerennial = true;
                station.IsSeeded = true;
            }
            else
            {
                station.IsSeeded = false;
            }

            station.QualityAccumulator = _config.Balance.BaseQualityScore;
            station.QualitySamples = 1;
            station.WorkState = StationWorkState.Running;
            station.StatusNote = $"Harvested {deposited}x {crop.DisplayName} [{station.CurrentQuality}]";
            return deposited;
        }

        public float CalculateCurrentQualityScore(FarmFacilityData farm, FarmStationState station, EquipmentDefinition? eqDef)
        {
            float score = _config.Balance.BaseQualityScore;
            if (eqDef != null) score += eqDef.QualityBonus;
            if (farm.WaterTankCount > 0) score += 6f;
            if (farm.NutrientTankCount > 0) score += 7f;
            if (farm.LedGrowLightCount > 0) score += 8f;
            if (farm.ClimateControlCount > 0) score += 12f;
            score += ProductionLineService.GetLineQualityBonus(station);
            if (farm.CleanlinessScore >= 80f) score += 5f;
            if (farm.CleanlinessScore < 45f) score -= 12f;
            if (station.Condition < 50f) score -= (50f - station.Condition) * 0.4f;
            if (station.ActiveIssue != BiosecurityIssueType.None) score -= 22f;
            return Math.Max(0f, Math.Min(100f, score));
        }

        public ProduceQuality ClassifyQuality(float score)
        {
            if (score >= _config.Balance.PremiumQualityThreshold) return ProduceQuality.Premium;
            if (score >= _config.Balance.GoodQualityThreshold) return ProduceQuality.Good;
            if (score < _config.Balance.PoorQualityThreshold) return ProduceQuality.Poor;
            return ProduceQuality.Normal;
        }

        public float GetQualityPriceMultiplier(ProduceQuality quality)
        {
            string key = quality.ToString();
            if (_config.Balance.QualityPriceMultipliers.TryGetValue(key, out float mult))
                return mult;
            return 1.0f;
        }
    }
}
