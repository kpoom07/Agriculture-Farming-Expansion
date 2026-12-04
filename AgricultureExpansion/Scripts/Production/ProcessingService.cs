#nullable enable
using System;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Production
{
    /// <summary>
    /// Simulates physical Processing Machines (Washing/Sorting, Juicer, Pasteurizer, Packaging, Butchery, Compost Bin).
    /// Uses atomic multi-input consumption so ingredients are never double-deducted or partially wasted.
    /// </summary>
    public sealed class ProcessingService
    {
        private readonly FarmConfigDatabase _config;

        public ProcessingService(FarmConfigDatabase config)
        {
            _config = config;
        }

        public bool ConfigureMachineRecipe(FarmStationState machine, string recipeId, out string error)
        {
            error = string.Empty;
            if (machine.Kind != StationKind.ProcessingMachine)
            {
                error = "Station is not a processing machine.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(recipeId))
            {
                machine.SelectedRecipeId = string.Empty;
                machine.InputsReservedForCurrentBatch = false;
                machine.ProcessingProgressHours = 0f;
                machine.WorkState = StationWorkState.Idle;
                return true;
            }

            var recipe = _config.GetRecipe(recipeId);
            if (recipe == null)
            {
                error = $"Unknown recipe '{recipeId}'.";
                return false;
            }

            if (!string.Equals(recipe.MachineId, machine.EquipmentId, StringComparison.OrdinalIgnoreCase))
            {
                error = $"Recipe '{recipe.DisplayName}' requires '{recipe.MachineId}', not '{machine.EquipmentId}'.";
                return false;
            }

            if (!string.Equals(machine.SelectedRecipeId, recipe.Id, StringComparison.OrdinalIgnoreCase))
            {
                machine.SelectedRecipeId = recipe.Id;
                machine.InputsReservedForCurrentBatch = false;
                machine.ProcessingProgressHours = 0f;
                machine.WorkState = StationWorkState.Idle;
            }

            return true;
        }

        public int ProcessHourlyMachineTick(
            FarmFacilityData farm,
            FarmStationState machine,
            IFarmWorldAdapter world,
            float staffEfficiency,
            bool requireStaff)
        {
            if (!machine.IsEnabled)
            {
                machine.WorkState = StationWorkState.Disabled;
                machine.StatusNote = "Disabled";
                return 0;
            }

            if (machine.Condition <= _config.Balance.BreakdownConditionThreshold)
            {
                machine.WorkState = StationWorkState.Broken;
                machine.StatusNote = "Broken - Repair required";
                return 0;
            }

            if (string.IsNullOrWhiteSpace(machine.SelectedRecipeId))
            {
                machine.WorkState = StationWorkState.Idle;
                machine.StatusNote = "No recipe assigned";
                return 0;
            }

            var recipe = _config.GetRecipe(machine.SelectedRecipeId);
            if (recipe == null)
            {
                machine.WorkState = StationWorkState.Idle;
                return 0;
            }

            // Compost tumbler can ferment passively once loaded, other machines require on-shift operator
            bool isCompost = string.Equals(machine.EquipmentId, "compost_bin", StringComparison.OrdinalIgnoreCase);

            if (!machine.InputsReservedForCurrentBatch)
            {
                if (requireStaff && staffEfficiency <= 0.01f)
                {
                    machine.WorkState = StationWorkState.WaitingForStaff;
                    machine.StatusNote = "Waiting for operator to load inputs";
                    return 0;
                }

                if (!world.TryConsumeAllPhysicalInputsAtomic(farm.AddressKey, recipe.Inputs))
                {
                    machine.WorkState = StationWorkState.WaitingForInputs;
                    machine.StatusNote = $"Missing ingredients for {recipe.DisplayName}";
                    return 0;
                }

                machine.InputsReservedForCurrentBatch = true;
                machine.ProcessingProgressHours = 0f;
            }

            if (requireStaff && !isCompost && staffEfficiency <= 0.01f)
            {
                machine.WorkState = StationWorkState.WaitingForStaff;
                machine.StatusNote = "Paused - awaiting shift operator";
                return 0;
            }

            var eqDef = _config.GetEquipment(machine.EquipmentId);
            float speed = (eqDef?.SpeedMultiplier ?? 1f) * (isCompost ? 1f : (requireStaff ? Math.Max(0.4f, staffEfficiency) : 1f));
            machine.ProcessingProgressHours += speed;
            machine.Condition = Math.Max(0f, machine.Condition - _config.Balance.EquipmentDailyWearPerHour * 1.15f);

            if (machine.ProcessingProgressHours < recipe.ProcessingHours)
            {
                machine.WorkState = StationWorkState.Running;
                int pct = (int)Math.Min(99, Math.Round((machine.ProcessingProgressHours / Math.Max(1f, recipe.ProcessingHours)) * 100f));
                machine.StatusNote = $"Processing {recipe.DisplayName} ({pct}%)";
                return 0;
            }

            // Deposit finished goods into physical storage racks
            int deposited = world.TryDepositPhysicalItemStock(farm.AddressKey, recipe.OutputItemId, recipe.OutputQuantity, 12f);
            if (deposited <= 0)
            {
                machine.WorkState = StationWorkState.StorageFull;
                machine.StatusNote = "Storage racks full - output blocked";
                return 0;
            }

            if (!string.IsNullOrWhiteSpace(recipe.ByproductItemId) && recipe.ByproductQuantity > 0)
            {
                world.TryDepositPhysicalItemStock(farm.AddressKey, recipe.ByproductItemId, recipe.ByproductQuantity, 1.5f);
            }

            farm.TodayKpi.TotalUnitsProcessed += deposited;
            farm.TodayKpi.EstimatedOutputValue += deposited * 12f;

            machine.InputsReservedForCurrentBatch = false;
            machine.ProcessingProgressHours = 0f;
            machine.WorkState = StationWorkState.Running;
            machine.StatusNote = $"Completed {deposited}x {recipe.DisplayName}";
            return deposited;
        }
    }
}
