#nullable enable
using System;
using System.Linq;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Biosecurity
{
    /// <summary>
    /// Risk-based Pest, Disease, and Biosecurity simulation.
    /// Outbreaks arise deterministically from cleanliness, density, equipment wear, and uncollected waste
    /// rather than arbitrary punishment, and are resolved using real Pest Control Spray or cleaning actions.
    /// </summary>
    public sealed class PestAndDiseaseService
    {
        public const string PestControlItemId = "agrifarm:itemname_pestcontrol";
        private readonly FarmConfigDatabase _config;

        public PestAndDiseaseService(FarmConfigDatabase config)
        {
            _config = config;
        }

        public bool ProcessDailyBiosecurity(
            FarmFacilityData farm,
            int currentDay,
            float pestRateMultiplier,
            bool enablePests,
            Random? rng = null)
        {
            if (!enablePests || pestRateMultiplier <= 0.01f)
                return false;

            rng ??= new Random(currentDay * 397 ^ (farm.AddressKey?.GetHashCode() ?? 0));

            // Calculate daily risk delta from hygiene, ventilation, climate control, and manure buildup
            float riskDelta = _config.Balance.BasePestRiskPerDay * pestRateMultiplier;
            if (farm.CleanlinessScore < 70f)
                riskDelta += (70f - farm.CleanlinessScore) * 0.25f;
            else if (farm.CleanlinessScore >= 90f)
                riskDelta -= 1.5f;

            if (farm.ClimateControlCount > 0) riskDelta -= 1.0f;
            if (farm.VentilationCount > 0) riskDelta -= 1.0f;

            int dirtyPens = farm.Stations.Count(s => s.Kind == StationKind.LivestockPen && s.PenCleanliness < 45f);
            riskDelta += dirtyPens * 4.5f;

            int wornStations = farm.Stations.Count(s => s.Condition < 40f);
            riskDelta += wornStations * 2.0f;

            farm.PestRiskScore = Math.Max(0f, Math.Min(100f, farm.PestRiskScore + riskDelta));

            if (farm.PestRiskScore < _config.Balance.PestOutbreakThreshold)
                return false;

            // Pick a vulnerable active station that does not already have an outbreak
            var candidates = farm.Stations.Where(s =>
                s.IsEnabled &&
                s.ActiveIssue == BiosecurityIssueType.None &&
                (s.Kind == StationKind.CropStation || s.Kind == StationKind.OrchardStation || s.Kind == StationKind.LivestockPen))
                .ToList();

            if (candidates.Count == 0)
                return false;

            double triggerChance = Math.Min(0.85, (farm.PestRiskScore - _config.Balance.PestOutbreakThreshold + 15.0) / 100.0);
            if (rng.NextDouble() > triggerChance)
                return false;

            var target = candidates[rng.Next(candidates.Count)];
            target.ActiveIssue = PickIssueForStation(target, rng);
            target.IssueSeverity = 35f;
            target.WorkState = StationWorkState.Infested;
            target.StatusNote = $"Biosecurity issue: {target.ActiveIssue}";

            farm.Alerts.Add(new FarmAlert
            {
                AlertId = $"pest_{currentDay}_{target.InstanceId}",
                Severity = FarmAlertSeverity.Critical,
                StationInstanceId = target.InstanceId,
                Message = $"Detected {target.ActiveIssue} at {target.EquipmentId}. Use Pest Control Spray or clean pen!",
                CreatedDay = currentDay
            });

            return true;
        }

        public bool TryTreatStationIssue(
            FarmFacilityData farm,
            FarmStationState station,
            IFarmWorldAdapter world,
            out string message)
        {
            if (station.ActiveIssue == BiosecurityIssueType.None)
            {
                message = "No active pest or disease issue on this station.";
                return false;
            }

            int sprayNeeded = Math.Max(1, _config.Balance.PestTreatmentSprayCost);
            int consumed = world.TryConsumePhysicalItemStock(farm.AddressKey, PestControlItemId, sprayNeeded);
            if (consumed < sprayNeeded)
            {
                message = $"Need {sprayNeeded}x Pest Control Spray in physical storage racks to treat {station.ActiveIssue}.";
                return false;
            }

            var resolved = station.ActiveIssue;
            station.ActiveIssue = BiosecurityIssueType.None;
            station.IssueSeverity = 0f;
            station.WorkState = StationWorkState.Running;
            station.StatusNote = $"Treated {resolved}";
            farm.PestRiskScore = Math.Max(0f, farm.PestRiskScore - 20f);
            farm.Alerts.RemoveAll(a => string.Equals(a.StationInstanceId, station.InstanceId, StringComparison.OrdinalIgnoreCase));

            message = $"Successfully treated {resolved} using {consumed}x Pest Control Spray.";
            return true;
        }

        public void CleanFacilityAndPens(FarmFacilityData farm)
        {
            farm.CleanlinessScore = Math.Min(100f, farm.CleanlinessScore + _config.Balance.CleaningRestoreAmount);
            farm.PestRiskScore = Math.Max(0f, farm.PestRiskScore - 15f);

            foreach (var st in farm.Stations)
            {
                if (st.Kind == StationKind.LivestockPen)
                {
                    st.PenCleanliness = Math.Min(100f, st.PenCleanliness + _config.Balance.CleaningRestoreAmount);
                    st.AccumulatedManure = 0;
                    if (st.ActiveIssue == BiosecurityIssueType.DirtyPen)
                    {
                        st.ActiveIssue = BiosecurityIssueType.None;
                        st.IssueSeverity = 0f;
                    }
                }
            }
        }

        private static BiosecurityIssueType PickIssueForStation(FarmStationState station, Random rng)
        {
            if (station.Kind == StationKind.LivestockPen)
            {
                if (station.PenCleanliness < 45f)
                    return BiosecurityIssueType.DirtyPen;
                return rng.Next(2) == 0 ? BiosecurityIssueType.AnimalIllness : BiosecurityIssueType.VentilationFailure;
            }

            int roll = rng.Next(4);
            return roll switch
            {
                0 => BiosecurityIssueType.Aphids,
                1 => BiosecurityIssueType.Whiteflies,
                2 => BiosecurityIssueType.SpiderMites,
                _ => BiosecurityIssueType.FungalDisease
            };
        }
    }
}
