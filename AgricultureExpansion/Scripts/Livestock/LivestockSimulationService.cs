#nullable enable
using System;
using System.Linq;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;
using AgricultureExpansion.Production;

namespace AgricultureExpansion.Livestock
{
    /// <summary>
    /// Simulates Poultry, Dairy, and Livestock pens placed physically in farm warehouses.
    /// Enforces pen capacity, real feed & water consumption from storage, health/cleanliness welfare,
    /// manure by-product generation, and realistic meat processing separation.
    /// </summary>
    public sealed class LivestockSimulationService
    {
        public const string WaterItemId = "ba:itemname_water";
        private readonly FarmConfigDatabase _config;

        public LivestockSimulationService(FarmConfigDatabase config)
        {
            _config = config;
        }

        public bool TryPurchaseAnimals(
            FarmFacilityData farm,
            FarmStationState pen,
            string animalId,
            int count,
            IFarmEconomyAdapter economy,
            int currentDay,
            out string error)
        {
            error = string.Empty;
            if (pen.Kind != StationKind.LivestockPen)
            {
                error = "Selected station is not an animal pen.";
                return false;
            }

            if (count <= 0)
            {
                error = "Count must be positive.";
                return false;
            }

            var animal = _config.GetAnimal(animalId);
            if (animal == null)
            {
                error = $"Unknown animal '{animalId}'.";
                return false;
            }

            if (animal.SupportedPenIds.Count > 0 &&
                !animal.SupportedPenIds.Contains(pen.EquipmentId, StringComparer.OrdinalIgnoreCase))
            {
                error = $"{animal.DisplayName} cannot be housed in {pen.EquipmentId}.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(pen.AnimalTypeId) &&
                pen.AnimalCount > 0 &&
                !string.Equals(pen.AnimalTypeId, animal.Id, StringComparison.OrdinalIgnoreCase))
            {
                error = $"Pen already houses {pen.AnimalTypeId}; clear or use another pen.";
                return false;
            }

            var eqDef = _config.GetEquipment(pen.EquipmentId);
            int maxSpace = Math.Max(1, eqDef?.Capacity ?? 12);
            int usedSpace = pen.AnimalCount * Math.Max(1, animal.SpaceRequired);
            int neededSpace = count * Math.Max(1, animal.SpaceRequired);

            if (usedSpace + neededSpace > maxSpace)
            {
                int canFit = Math.Max(0, (maxSpace - usedSpace) / Math.Max(1, animal.SpaceRequired));
                error = $"Not enough pen space (can fit {canFit} more {animal.DisplayName}).";
                return false;
            }

            float totalCost = animal.PurchaseCost * count;
            if (!economy.TrySpendMoney(totalCost, $"agrifarm_buy_{animal.Id}", currentDay))
            {
                error = $"Insufficient funds (need ${totalCost:N0}).";
                return false;
            }

            pen.AnimalTypeId = animal.Id;
            pen.AnimalCount += count;
            if (pen.AnimalHealth <= 0f) pen.AnimalHealth = 100f;
            if (pen.PenCleanliness <= 0f) pen.PenCleanliness = 100f;
            pen.WorkState = StationWorkState.Running;
            pen.StatusNote = $"Housing {pen.AnimalCount}x {animal.DisplayName}";
            return true;
        }

        public int ProcessHourlyPenTick(
            FarmFacilityData farm,
            FarmStationState pen,
            IFarmWorldAdapter world,
            int currentHour,
            float growthSpeedMultiplier,
            float staffEfficiency,
            bool requireStaff,
            bool requireConnectedLines = true)
        {
            if (!pen.IsEnabled)
            {
                pen.WorkState = StationWorkState.Disabled;
                pen.StatusNote = "Disabled";
                return 0;
            }

            if (pen.AnimalCount <= 0 || string.IsNullOrWhiteSpace(pen.AnimalTypeId))
            {
                pen.WorkState = StationWorkState.Idle;
                pen.StatusNote = "Empty pen - purchase livestock";
                return 0;
            }

            var animal = _config.GetAnimal(pen.AnimalTypeId);
            if (animal == null)
            {
                pen.WorkState = StationWorkState.Idle;
                return 0;
            }

            if (!ProductionLineService.ValidateLivestockPenConnections(pen, animal, requireConnectedLines, out var missingConn))
            {
                pen.WorkState = StationWorkState.MissingConnection;
                pen.MissingConnectionsSummary = missingConn;
                pen.StatusNote = $"ต้องวางต่อกับ: {missingConn}";
                return 0;
            }
            pen.MissingConnectionsSummary = string.Empty;

            // Age progression
            pen.AnimalAgeDays += (1f / 24f) * Math.Max(0.25f, growthSpeedMultiplier);

            // Feed & Water consumption every 8 hours
            bool fedOk = true;
            bool waterOk = true;
            if (currentHour % 8 == 0)
            {
                int feedNeeded = Math.Max(1, (int)Math.Ceiling((animal.FeedPerDay * pen.AnimalCount) / 3.0));
                int feedConsumed = ConsumeAnyValidFeed(world, farm.AddressKey, animal, feedNeeded);
                if (feedConsumed < feedNeeded)
                {
                    fedOk = false;
                    pen.AnimalHealth = Math.Max(10f, pen.AnimalHealth - 6f);
                }

                int waterNeeded = Math.Max(1, (int)Math.Ceiling((animal.WaterPerDay * pen.AnimalCount) / 3.0));
                int waterConsumed = world.TryConsumePhysicalItemStock(farm.AddressKey, WaterItemId, waterNeeded);
                if (waterConsumed < waterNeeded)
                {
                    waterOk = false;
                    pen.AnimalHealth = Math.Max(10f, pen.AnimalHealth - 8f);
                }

                // Trough bonus & ventilation bonus recover health when fed & watered
                if (fedOk && waterOk)
                {
                    float recovery = 2.0f + (farm.FeedTroughCount > 0 ? 1.0f : 0f) + (farm.WaterTroughCount > 0 ? 1.0f : 0f) + (farm.VentilationCount > 0 ? 1.5f : 0f);
                    if (pen.PenCleanliness < 40f) recovery -= 3.5f;
                    if (pen.ActiveIssue != BiosecurityIssueType.None) recovery -= 4.0f;
                    pen.AnimalHealth = Math.Max(10f, Math.Min(100f, pen.AnimalHealth + recovery));
                }
            }

            // Pen cleanliness decays over time; staff auto-clean gradually if on-shift
            float dirtRate = 0.35f * Math.Max(1f, pen.AnimalCount * 0.25f);
            if (farm.VentilationCount > 0) dirtRate *= 0.80f;
            pen.PenCleanliness = Math.Max(0f, pen.PenCleanliness - dirtRate);

            if (!requireStaff || staffEfficiency > 0.01f)
            {
                float cleanRestore = 0.30f * (requireStaff ? staffEfficiency : 1.0f);
                pen.PenCleanliness = Math.Min(100f, pen.PenCleanliness + cleanRestore);
            }

            if (!fedOk || !waterOk)
            {
                pen.WorkState = StationWorkState.WaitingForInputs;
                pen.StatusNote = !fedOk ? "Feed shortage in storage!" : "Water shortage in storage!";
                return 0;
            }

            // Maturity check
            if (pen.AnimalAgeDays < animal.MaturityDays)
            {
                pen.WorkState = StationWorkState.Running;
                pen.StatusNote = $"Maturing {pen.AnimalCount}x {animal.DisplayName} ({pen.AnimalAgeDays:F1}/{animal.MaturityDays}d)";
                return 0;
            }

            // Production timer
            float welfareFactor = ((pen.AnimalHealth / 100f) * 0.65f) + ((pen.PenCleanliness / 100f) * 0.35f);
            float milkingBonus = (animal.Category == "Dairy" && farm.MilkingMachineCount > 0) ? 1.20f : 1.0f;
            float lineBonus = ProductionLineService.GetLineSpeedMultiplier(pen);
            float pestPenalty = pen.ActiveIssue != BiosecurityIssueType.None ? 0.60f : 1.0f;

            pen.ProductionProgressHours += 1.0f * Math.Max(0.25f, growthSpeedMultiplier) * Math.Max(0.25f, welfareFactor) * milkingBonus * lineBonus * pestPenalty;

            if (pen.ProductionProgressHours < animal.ProductionIntervalHours)
            {
                pen.WorkState = pen.ActiveIssue != BiosecurityIssueType.None
                    ? StationWorkState.Infested
                    : StationWorkState.Running;
                int pct = (int)Math.Min(99, Math.Round((pen.ProductionProgressHours / Math.Max(1f, animal.ProductionIntervalHours)) * 100f));
                pen.StatusNote = $"{pen.AnimalCount}x {animal.DisplayName} | Health {pen.AnimalHealth:F0}% | Cycle {pct}%";
                return 0;
            }

            // Collection requires on-shift staff!
            if (requireStaff && staffEfficiency <= 0.01f)
            {
                pen.WorkState = StationWorkState.WaitingForStaff;
                pen.StatusNote = $"Ready to collect from {animal.DisplayName} (awaiting staff)";
                return 0;
            }

            // Meat animals require a physical Butchery Station in the facility (no magic free meat!)
            if (animal.IsMeatAnimal)
            {
                bool hasButchery = farm.Stations.Any(s =>
                    string.Equals(s.EquipmentId, "butchery_station", StringComparison.OrdinalIgnoreCase) &&
                    s.IsEnabled &&
                    s.Condition > _config.Balance.BreakdownConditionThreshold);

                if (!hasButchery)
                {
                    pen.WorkState = StationWorkState.WaitingForInputs;
                    pen.StatusNote = "Requires active Butchery Station for meat output";
                    return 0;
                }
            }

            int totalOut = Math.Max(1, (int)Math.Round(animal.OutputQuantity * pen.AnimalCount * Math.Max(0.4f, welfareFactor)));
            int deposited = ProductionLineService.DeliverOutputToLineOrStorage(
                farm, pen, world, _config, animal.OutputItemId, totalOut, 7.5f);
            if (deposited <= 0)
            {
                pen.WorkState = StationWorkState.StorageFull;
                pen.StatusNote = "Native storage shelves full - cannot collect output";
                return 0;
            }

            // Deposit Manure by-product into storage (feeds Compost Bin!)
            if (!string.IsNullOrWhiteSpace(animal.ByproductItemId) && animal.ByproductQuantity > 0)
            {
                int manureQty = Math.Max(1, animal.ByproductQuantity * pen.AnimalCount);
                int manureDeposited = world.TryDepositPhysicalItemStock(farm.AddressKey, animal.ByproductItemId, manureQty, 1.5f);
                farm.TodayKpi.TotalWasteGenerated += manureQty;
                if (manureDeposited < manureQty)
                {
                    pen.AccumulatedManure += (manureQty - manureDeposited);
                    pen.PenCleanliness = Math.Max(0f, pen.PenCleanliness - (manureQty - manureDeposited) * _config.Balance.ManureDirtyPenaltyPerUnit);
                }
            }

            farm.TodayKpi.TotalUnitsHarvested += deposited;
            farm.TodayKpi.EstimatedOutputValue += deposited * 7.5f;
            pen.ProductionProgressHours = 0f;
            pen.WorkState = StationWorkState.Running;
            pen.StatusNote = $"Collected {deposited}x {animal.OutputItemId}";
            return deposited;
        }

        private static int ConsumeAnyValidFeed(IFarmWorldAdapter world, string addressKey, AnimalDefinition animal, int needed)
        {
            int remaining = needed;
            int totalConsumed = 0;
            foreach (var feedId in animal.FeedItemIds)
            {
                if (remaining <= 0) break;
                int taken = world.TryConsumePhysicalItemStock(addressKey, feedId, remaining);
                totalConsumed += taken;
                remaining -= taken;
            }
            return totalConsumed;
        }
    }
}
