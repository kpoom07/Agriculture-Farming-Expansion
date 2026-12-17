#nullable enable
using System;

namespace AgricultureExpansion.Models
{
    public enum FarmBusinessKind
    {
        HydroponicFarm = 0,
        GreenhouseFarm = 1,
        Orchard = 2,
        PoultryFarm = 3,
        DairyFarm = 4,
        LivestockFarm = 5,
        ProcessingFacility = 6,
        DistributionWarehouse = 7
    }

    public enum StationKind
    {
        CropStation = 0,
        OrchardStation = 1,
        LivestockPen = 2,
        ProcessingMachine = 3,
        Support = 4,
        Storage = 5
    }

    public enum ProduceQuality
    {
        Poor = 0,
        Normal = 1,
        Good = 2,
        Premium = 3
    }

    public enum StationWorkState
    {
        Idle = 0,
        WaitingForInputs = 1,
        WaitingForStaff = 2,
        Running = 3,
        ReadyToHarvest = 4,
        StorageFull = 5,
        Broken = 6,
        Disabled = 7,
        Infested = 8,
        MissingConnection = 9
    }

    public enum BiosecurityIssueType
    {
        None = 0,
        Aphids = 1,
        Whiteflies = 2,
        SpiderMites = 3,
        FungalDisease = 4,
        DirtyPen = 5,
        AnimalIllness = 6,
        VentilationFailure = 7,
        WaterFailure = 8
    }

    public enum FarmAlertSeverity
    {
        Info = 0,
        Warning = 1,
        Critical = 2
    }

    public enum FarmDispatchMode
    {
        AllOutputs = 0,
        KeepProcessingInputs = 1,
        ProcessedOnly = 2
    }

    public enum ItemDispatchAction
    {
        Default = 0,
        KeepInFarm = 1,
        SendToWarehouse = 2,
        SellToImporter = 3
    }
}
