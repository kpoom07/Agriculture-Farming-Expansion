#nullable enable
using System;
using System.Linq;

namespace AgricultureExpansion.Education
{
    /// <summary>
    /// Section 24.2: Clean abstraction separating the Agricultural University curriculum
    /// from the underlying environment (Vanilla standalone vs RLO co-existence).
    /// </summary>
    public interface IEducationAdapter
    {
        bool IsRLOEducationDetected { get; }
        string ProviderSummary { get; }
        bool IsPlayerAtUniversityCampus { get; }
        bool IsPlayerAtHomeComputer { get; }
    }

    public sealed class AgriEducationAdapter : IEducationAdapter
    {
        private bool? _cachedRloDetected;

        public bool IsRLOEducationDetected
        {
            get
            {
                if (_cachedRloDetected.HasValue)
                    return _cachedRloDetected.Value;

                try
                {
                    _cachedRloDetected = AppDomain.CurrentDomain.GetAssemblies()
                        .Any(a => string.Equals(a.GetName().Name, "RealLifeOverhaul", StringComparison.OrdinalIgnoreCase));
                }
                catch
                {
                    _cachedRloDetected = false;
                }

                return _cachedRloDetected.Value;
            }
        }

        public string ProviderSummary => IsRLOEducationDetected
            ? "RLO Co-Existence Mode (Shared Campus / Independent Agri Curriculum)"
            : "Standalone Agricultural University (Vanilla Mode)";

        public bool IsPlayerAtUniversityCampus { get; internal set; }
        public bool IsPlayerAtHomeComputer { get; internal set; }
    }
}
