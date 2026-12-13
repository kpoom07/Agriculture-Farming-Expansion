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

            if (!ProductionLineService.IsRecipeCompatibleWithMachine(recipe, machine.EquipmentId))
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
            bool requireStaff,
            bool requireConnectedLines = true,
            float operatorSkillPct = -1f)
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

            if (!ProductionLineService.ValidateProcessingMachineConnections(machine, recipe, requireConnectedLines, out var missingConn))
            {
                machine.WorkState = StationWorkState.MissingConnection;
                machine.MissingConnectionsSummary = missingConn;
                machine.StatusNote = $"ต้องวางต่อกับ: {missingConn}";
                return 0;
            }
            machine.MissingConnectionsSummary = string.Empty;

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

                if (!ProductionLineService.TryConsumeRecipeInputsWithInlineBufferAtomic(farm, machine, recipe, world))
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
            float lineSpeed = ProductionLineService.GetLineSpeedMultiplier(machine);
            float skillSpeed = isCompost ? 1f : GetOperatorSpeedMultiplier(operatorSkillPct);
            float globalSpeed = Math.Max(0.01f, _config.Balance.ProcessingSpeedMultiplier);
            float speed = (eqDef?.SpeedMultiplier ?? 1f) * lineSpeed * globalSpeed * skillSpeed
                          * (isCompost ? 1f : (requireStaff ? Math.Max(0.4f, staffEfficiency) : 1f));
            machine.ProcessingProgressHours += speed;
            machine.Condition = Math.Max(0f, machine.Condition - _config.Balance.EquipmentDailyWearPerHour * 1.15f);

            string lineTag = !string.IsNullOrEmpty(machine.LineId)
                ? $" [{machine.LineId} {machine.LineStageIndex}/{machine.LineTotalStages}]"
                : string.Empty;
            float skillOutput = isCompost ? 1f : GetOperatorOutputMultiplier(operatorSkillPct);
            string skillTag = (!isCompost && operatorSkillPct >= 0f)
                ? $" | ช่าง {operatorSkillPct:F0}% เร็ว x{skillSpeed:F2} ผลผลิต x{skillOutput:F2}"
                : string.Empty;

            if (machine.ProcessingProgressHours < recipe.ProcessingHours)
            {
                machine.WorkState = StationWorkState.Running;
                int pct = (int)Math.Min(99, Math.Round((machine.ProcessingProgressHours / Math.Max(1f, recipe.ProcessingHours)) * 100f));
                machine.StatusNote = $"Processing {recipe.DisplayName} ({pct}%){lineTag}{skillTag}";
                return 0;
            }

            // Output bonus from global multiplier + operator skill; fractional remainder carries to the next batch
            float globalOutput = Math.Max(0f, _config.Balance.ProcessingOutputMultiplier);
            float exactOutput = recipe.OutputQuantity * globalOutput * skillOutput + machine.OutputFractionCarry;
            int outputQty = Math.Max(1, (int)Math.Floor(exactOutput));
            float pendingCarry = Math.Max(0f, exactOutput - outputQty);

            // Deliver finished/intermediate goods to downstream inline machine buffer or Native Storage Shelves
            int deposited = ProductionLineService.DeliverOutputToLineOrStorage(
                farm, machine, world, _config, recipe.OutputItemId, outputQty, 12f);
            if (deposited <= 0)
            {
                machine.WorkState = StationWorkState.StorageFull;
                machine.StatusNote = "Native storage shelves full - output blocked";
                return 0;
            }

            if (!string.IsNullOrWhiteSpace(recipe.ByproductItemId) && recipe.ByproductQuantity > 0)
            {
                ProductionLineService.DeliverOutputToLineOrStorage(
                    farm, machine, world, _config, recipe.ByproductItemId, recipe.ByproductQuantity, 1.5f);
            }

            farm.TodayKpi.TotalUnitsProcessed += deposited;
            farm.TodayKpi.EstimatedOutputValue += deposited * 12f;

            machine.InputsReservedForCurrentBatch = false;
            machine.ProcessingProgressHours = 0f;
            machine.OutputFractionCarry = pendingCarry;
            machine.WorkState = StationWorkState.Running;
            machine.StatusNote = $"Completed {deposited}x {recipe.DisplayName}{lineTag}{skillTag}";
            return deposited;
        }

        /// <summary>Speed multiplier from average operator skill (neutral 1.0 when skill is unknown).</summary>
        public float GetOperatorSpeedMultiplier(float operatorSkillPct)
        {
            if (operatorSkillPct < 0f) return 1f;
            float t = Math.Max(0f, Math.Min(100f, operatorSkillPct)) / 100f;
            var b = _config.Balance;
            return Math.Max(0.05f, b.OperatorSkillSpeedAtZero + (b.OperatorSkillSpeedAtMax - b.OperatorSkillSpeedAtZero) * t);
        }

        /// <summary>Output multiplier from average operator skill (neutral 1.0 when skill is unknown).</summary>
        public float GetOperatorOutputMultiplier(float operatorSkillPct)
        {
            if (operatorSkillPct < 0f) return 1f;
            float t = Math.Max(0f, Math.Min(100f, operatorSkillPct)) / 100f;
            var b = _config.Balance;
            return Math.Max(0f, b.OperatorSkillOutputAtZero + (b.OperatorSkillOutputAtMax - b.OperatorSkillOutputAtZero) * t);
        }
    }
}
