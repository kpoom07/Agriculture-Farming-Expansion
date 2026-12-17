#nullable enable
using System.Collections.Generic;

namespace AgricultureExpansion.Models
{
    public sealed class FarmStationState
    {
        /// <summary>Stable physical ItemInstance GUID/key inside BuildingRegistration.itemInstances.</summary>
        public string InstanceId { get; set; } = string.Empty;
        public string EquipmentId { get; set; } = string.Empty;
        public StationKind Kind { get; set; }
        public bool IsEnabled { get; set; } = true;
        public int Priority { get; set; } = 1;
        public float Condition { get; set; } = 100f;
        public StationWorkState WorkState { get; set; } = StationWorkState.Idle;
        public string StatusNote { get; set; } = string.Empty;

        // Crop / Orchard configuration & progress
        public string SelectedCropId { get; set; } = string.Empty;
        public bool IsSeeded { get; set; }
        public bool IsMaturePerennial { get; set; }
        public float GrowthProgressHours { get; set; }
        public float QualityAccumulator { get; set; } = 60f;
        public int QualitySamples { get; set; } = 1;
        public ProduceQuality CurrentQuality { get; set; } = ProduceQuality.Normal;
        public int DailyWaterTicksServed { get; set; }
        public int DailyNutrientTicksServed { get; set; }

        // Livestock pen configuration & state
        public string AnimalTypeId { get; set; } = string.Empty;
        public int AnimalCount { get; set; }
        public float AnimalHealth { get; set; } = 100f;
        public float PenCleanliness { get; set; } = 100f;
        public float AnimalAgeDays { get; set; }
        public float ProductionProgressHours { get; set; }
        public int AccumulatedManure { get; set; }

        // Processing machine configuration & progress
        public string SelectedRecipeId { get; set; } = string.Empty;
        public bool InputsReservedForCurrentBatch { get; set; }
        public float ProcessingProgressHours { get; set; }
        /// <summary>Fractional output carried between batches so skill/output bonuses never round away.</summary>
        public float OutputFractionCarry { get; set; }

        // Modular Production Line connectivity & inline conveyor buffer
        public string LineId { get; set; } = string.Empty;
        public int LineStageIndex { get; set; }
        public int LineTotalStages { get; set; }
        public string UpstreamStationId { get; set; } = string.Empty;
        public string DownstreamStationId { get; set; } = string.Empty;
        public int ConnectedPipeSupportCount { get; set; }
        public bool HasAdjacentOutputStorage { get; set; }
        public string InlineBufferItemId { get; set; } = string.Empty;
        public int InlineBufferCount { get; set; }

        // Mandatory Production-Line Spatial Connection Flags
        public bool SpatialTopologyEvaluated { get; set; }
        public bool HasConnectedWaterSupply { get; set; }
        public bool HasConnectedNutrientSupply { get; set; }
        public bool HasConnectedFeedTrough { get; set; }
        public bool HasConnectedWaterTrough { get; set; }
        public bool HasConnectedMilkingStation { get; set; }
        public bool HasConnectedButcheryStation { get; set; }
        public bool HasConnectedUpstreamMachine { get; set; }
        public string MissingConnectionsSummary { get; set; } = string.Empty;

        // Biosecurity per station
        public BiosecurityIssueType ActiveIssue { get; set; } = BiosecurityIssueType.None;
        public float IssueSeverity { get; set; }
    }

    public sealed class FarmAlert
    {
        public string AlertId { get; set; } = string.Empty;
        public FarmAlertSeverity Severity { get; set; } = FarmAlertSeverity.Warning;
        public string StationInstanceId { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public int CreatedDay { get; set; }
    }

    public sealed class FarmDailyKpi
    {
        public int Day { get; set; }
        public float EstimatedOutputValue { get; set; }
        public float DailyUtilityCost { get; set; }
        public float DailyMaintenanceCost { get; set; }
        public float DailyAnimalUpkeepCost { get; set; }
        public float DailyEmployeeWageEstimate { get; set; }
        public int TotalUnitsHarvested { get; set; }
        public int TotalUnitsProcessed { get; set; }
        public int TotalUnitsDispatched { get; set; }
        public int TotalWasteGenerated { get; set; }
        public int SpoiledUnits { get; set; }
        public float EquipmentUtilizationPct { get; set; }
    }

    public sealed class FarmItemDispatchRule
    {
        public string ItemId { get; set; } = string.Empty;
        public ItemDispatchAction Action { get; set; } = ItemDispatchAction.Default;
        /// <summary>Maximum units of this item dispatched per hourly round (0 = unlimited, bounded by vehicle cargo &amp; stock).</summary>
        public int MaxUnitsPerTrip { get; set; }
        /// <summary>Maximum units to keep in the farm warehouse; only stock above this limit is dispatched/sold (0 = no custom reserve).</summary>
        public int KeepInFarmLimit { get; set; }
    }

    public sealed class FarmFacilityData
    {
        public string FarmId { get; set; } = string.Empty;
        public string AddressKey { get; set; } = string.Empty;
        public string BusinessName { get; set; } = string.Empty;
        public string BusinessTypeName { get; set; } = string.Empty;
        public FarmBusinessKind Kind { get; set; } = FarmBusinessKind.HydroponicFarm;
        public string Neighborhood { get; set; } = string.Empty;
        public bool IsTemporarilyClosed { get; set; }

        // Environment & Biosecurity
        public float TemperatureC { get; set; } = 22f;
        public float HumidityPct { get; set; } = 65f;
        public float CleanlinessScore { get; set; } = 95f;
        public float PestRiskScore { get; set; } = 5f;

        // Physical synced support counts
        public int WaterTankCount { get; set; }
        public int NutrientTankCount { get; set; }
        public int LedGrowLightCount { get; set; }
        public int ClimateControlCount { get; set; }
        public int IrrigationCount { get; set; }
        public int FeedTroughCount { get; set; }
        public int WaterTroughCount { get; set; }
        public int MilkingMachineCount { get; set; }
        public int VentilationCount { get; set; }
        public int StorageRackCount { get; set; }
        public int ColdStorageCount { get; set; }
        public int ConveyorCount { get; set; }
        public int LoadingStationCount { get; set; }
        public int ActiveProductionLineCount { get; set; }

        // Staff snapshot
        public int AssignedStaffCount { get; set; }
        public int ActiveOnShiftStaffCount { get; set; }
        public float AssignedStaffStationCapacity { get; set; }
        public float ActiveStaffStationCapacity { get; set; }
        /// <summary>Average primary-skill % of on-shift machine operators (-1 when nobody is on shift).</summary>
        public float ActiveOperatorAvgSkillPct { get; set; } = -1f;
        public float DailyStaffWageEstimate { get; set; }

        // Farm-to-Warehouse Vehicle Logistics & Auto-Dispatch
        public string DestinationWarehouseAddressKey { get; set; } = string.Empty;
        public string DestinationWarehouseName { get; set; } = string.Empty;
        public bool AutoDispatchToWarehouse { get; set; }
        public FarmDispatchMode DispatchMode { get; set; } = FarmDispatchMode.AllOutputs;
        public int AssignedVehicleCount { get; set; }
        public int TotalVehicleCargoBoxes { get; set; }
        public int ActiveVehicleCargoBoxesPerTrip { get; set; }
        public int AssignedDriverCount { get; set; }
        public int ActiveDriverCount { get; set; }
        public int TodayUnitsDispatched { get; set; }
        public float TodayExportRevenue { get; set; }
        public string LastDispatchSummary { get; set; } = string.Empty;
        public List<FarmItemDispatchRule> ItemDispatchRules { get; set; } = new();

        // Placed physical stations bound 1:1 to real ItemInstance IDs
        public List<FarmStationState> Stations { get; set; } = new();
        public List<FarmAlert> Alerts { get; set; } = new();
        public FarmDailyKpi TodayKpi { get; set; } = new();
        public List<FarmDailyKpi> KpiHistory { get; set; } = new();
    }

    public sealed class FarmSaveData
    {
        public int SchemaVersion { get; set; } = 2;
        public int LastProcessedDay { get; set; } = -1;
        public int LastProcessedHourKey { get; set; } = -1;
        public List<FarmFacilityData> Farms { get; set; } = new();

        // Section 23: Dynamic AI Farming Competitors & Shared Market
        public int LastCompetitorEntryDay { get; set; } = -1;
        public List<CompetitorCompanyData> Competitors { get; set; } = new();
        public List<ProductMarketSnapshot> MarketSnapshots { get; set; } = new();
        public List<MarketNewsEvent> MarketNews { get; set; } = new();

        // Section 24: Agricultural University & Professional Education
        public StudentEducationRecord Education { get; set; } = new();
    }
}
