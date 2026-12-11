#nullable enable
using System.Collections.Generic;
using Newtonsoft.Json;

namespace AgricultureExpansion.Models
{
    public enum CompetitorProfileType
    {
        BudgetProducer = 0,
        PremiumGrower = 1,
        HydroponicsSpecialist = 2,
        LivestockSpecialist = 3,
        IntegratedAgribusiness = 4,
        LocalFamilyFarm = 5
    }

    public enum CompetitorLifecycleStatus
    {
        Startup = 0,
        Operating = 1,
        Growing = 2,
        Expanding = 3,
        Maturity = 4,
        Downsizing = 5,
        Transitioning = 6,
        Closed = 7
    }

    public enum CompetitorFinancialStatus
    {
        Healthy = 0,
        Stable = 1,
        Struggling = 2
    }

    public sealed class CompetitorConfig
    {
        [JsonProperty("EnableCompetitors")] public bool EnableCompetitors { get; set; } = true;
        [JsonProperty("MaxCompetitorCompanies")] public int MaxCompetitorCompanies { get; set; } = 8;
        [JsonProperty("CompetitorExpansionRate")] public float CompetitorExpansionRate { get; set; } = 1.0f;
        [JsonProperty("CompetitorAggressiveness")] public float CompetitorAggressiveness { get; set; } = 0.5f;
        [JsonProperty("MarketPriceSensitivity")] public float MarketPriceSensitivity { get; set; } = 0.5f;
        [JsonProperty("MarketDemandSensitivity")] public float MarketDemandSensitivity { get; set; } = 0.5f;
        [JsonProperty("CompetitorBankruptcyEnabled")] public bool CompetitorBankruptcyEnabled { get; set; } = true;
        [JsonProperty("CompetitorVisibleSimulation")] public bool CompetitorVisibleSimulation { get; set; } = true;
        [JsonProperty("BackgroundSimulationInterval")] public int BackgroundSimulationInterval { get; set; } = 60;
        [JsonProperty("ConsecutiveLossDaysForClosure")] public int ConsecutiveLossDaysForClosure { get; set; } = 10;
        [JsonProperty("DaysBetweenNewCompetitors")] public int DaysBetweenNewCompetitors { get; set; } = 3;
    }

    public sealed class CompetitorCompanyData
    {
        public string CompanyId { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public CompetitorProfileType Profile { get; set; }
        public FarmBusinessKind BusinessType { get; set; }
        public string PrimaryProductId { get; set; } = string.Empty;
        public string PrimaryProductName { get; set; } = string.Empty;
        public bool IsVisiblySimulated { get; set; }
        public string AddressKey { get; set; } = string.Empty;
        public string AddressDisplay { get; set; } = string.Empty;
        public string Neighborhood { get; set; } = string.Empty;
        public string OwnerRivalId { get; set; } = string.Empty;
        public string OwnerRivalName { get; set; } = string.Empty;

        // Independent accounting (zero free money / zero free products)
        public float StartingCapital { get; set; }
        public float CashBalance { get; set; }
        public float DailyPremisesRent { get; set; }
        public int EquipmentUnits { get; set; }
        public int DailyProductionCapacity { get; set; }
        public int EmployeeCount { get; set; }
        public float DailyWageCost { get; set; }
        public float DailyResourceCost { get; set; }
        public float DailyUtilityCost { get; set; }
        public float UnitProductionCost { get; set; }

        // Product & Market performance
        public ProduceQuality ProductQuality { get; set; } = ProduceQuality.Normal;
        public float SellingPrice { get; set; }
        public int UnsoldInventory { get; set; }
        public int DailyUnitsProduced { get; set; }
        public int DailyUnitsSold { get; set; }
        public float DailyRevenue { get; set; }
        public float DailyNetProfit { get; set; }
        public int TotalCumulativeSales { get; set; }
        public float MarketSharePct { get; set; }

        // Lifecycle
        public CompetitorLifecycleStatus LifecycleStatus { get; set; } = CompetitorLifecycleStatus.Startup;
        public CompetitorFinancialStatus FinancialStatus { get; set; } = CompetitorFinancialStatus.Stable;
        public int ConsecutiveLossDays { get; set; }
        public int ConsecutiveProfitDays { get; set; }
        public int FoundedDay { get; set; }
        public int ClosedDay { get; set; } = -1;
    }

    public sealed class ProductMarketSnapshot
    {
        public string ProductId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public float BaseMarketPrice { get; set; }
        public float CurrentMarketPrice { get; set; }
        public int DailyMarketDemand { get; set; }
        public int PlayerDailySupply { get; set; }
        public int CompetitorDailySupply { get; set; }
        public int PlayerDailySales { get; set; }
        public int CompetitorDailySales { get; set; }
        public int UnsoldMarketInventory { get; set; }
        public float PlayerMarketSharePct { get; set; }
        public float CompetitorMarketSharePct { get; set; }
    }

    public sealed class MarketNewsEvent
    {
        public string EventId { get; set; } = string.Empty;
        public int Day { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string Headline { get; set; } = string.Empty;
    }
}
