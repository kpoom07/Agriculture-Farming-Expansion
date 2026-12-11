#nullable enable
using System.Collections.Generic;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Integration
{
    public sealed class PlacedStationSnapshot
    {
        public string InstanceId { get; set; } = string.Empty;
        public string EquipmentId { get; set; } = string.Empty;
        public StationKind Kind { get; set; }
        public bool HasWorldTransform { get; set; }
        public float PositionX { get; set; }
        public float PositionZ { get; set; }
        public float RotationY { get; set; }
    }

    public sealed class FarmBuildingSnapshot
    {
        public string AddressKey { get; set; } = string.Empty;
        public string BusinessName { get; set; } = string.Empty;
        public string BusinessTypeName { get; set; } = string.Empty;
        public FarmBusinessKind Kind { get; set; }
        public string Neighborhood { get; set; } = string.Empty;
        public bool IsTemporarilyClosed { get; set; }
        public List<PlacedStationSnapshot> PlacedStations { get; set; } = new();
    }

    public sealed class FarmEmployeeSnapshot
    {
        public string EmployeeId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public float HourlyWage { get; set; }
        public int AssignedWeeklyHours { get; set; }
        public bool IsAbsent { get; set; }
        public bool IsWorkingNow { get; set; }
        public string PrimarySkillName { get; set; } = string.Empty;
        public float PrimarySkillPct { get; set; } = 50f;
    }

    public sealed class CompatibilitySnapshot
    {
        public bool IsRLODetected { get; set; }
        public string RLOVersion { get; set; } = string.Empty;
        public string StatusSummary { get; set; } = "Vanilla Rules Active";
    }

    public sealed class WarehouseDestinationSnapshot
    {
        public string AddressKey { get; set; } = string.Empty;
        public string BusinessName { get; set; } = string.Empty;
        public string Neighborhood { get; set; } = string.Empty;
        public bool IsTemporarilyClosed { get; set; }
        public int StorageShelfCount { get; set; }
    }

    public sealed class FarmVehicleSnapshot
    {
        public string VehicleId { get; set; } = string.Empty;
        public string VehicleTypeName { get; set; } = string.Empty;
        public int MaxCargoBoxes { get; set; }
        public string AssignedDriverId { get; set; } = string.Empty;
        public string AssignedDriverName { get; set; } = string.Empty;
        public bool IsDriverWorkingNow { get; set; }
        public bool IsFromSlot { get; set; }
    }

    public interface IFarmWorldAdapter
    {
        bool IsAvailable { get; }
        List<FarmBuildingSnapshot> GetPlayerFarms();
        List<FarmEmployeeSnapshot> GetEmployeesAtAddress(string addressKey);
        bool IsFarmActivelyStaffedNow(string addressKey, int currentHour, bool requireShift);
        int GetPhysicalItemStock(string addressKey, string itemId);
        /// <summary>Atomically consumes up to <paramref name="amount"/> from physical storage shelves/pallets.</summary>
        int TryConsumePhysicalItemStock(string addressKey, string itemId, int amount);
        /// <summary>Atomically deposits <paramref name="amount"/> as real CargoInstances onto physical storage racks.</summary>
        int TryDepositPhysicalItemStock(string addressKey, string itemId, int amount, float unitWholesalePrice);
        /// <summary>Checks whether all required inputs exist in physical storage before starting an atomic transaction.</summary>
        bool HasAllPhysicalInputs(string addressKey, IReadOnlyList<RecipeIngredient> ingredients);
        /// <summary>Atomically consumes all inputs only if every input is present in full; returns false with zero deduction if any is missing.</summary>
        bool TryConsumeAllPhysicalInputsAtomic(string addressKey, IReadOnlyList<RecipeIngredient> ingredients);
        /// <summary>Returns all player-owned/rented regular Warehouses (ba:businesstype_warehouse) that can receive farm produce.</summary>
        List<WarehouseDestinationSnapshot> GetPlayerDestinationWarehouses();
        /// <summary>Returns vehicles assigned to or parked at a Farm building (Entities.Warehouse vehicleSlots + parking spots).</summary>
        List<FarmVehicleSnapshot> GetFarmVehicles(string addressKey);
        int GetItemBoxSize(string itemId);
        float GetItemWholesalePrice(string itemId);
        CompatibilitySnapshot GetCompatibilityInfo();
    }

    public interface IFarmEconomyAdapter
    {
        bool IsAvailable { get; }
        float GetPlayerMoney();
        bool TrySpendMoney(float amount, string transactionKey, int gameDay, bool showNotification = true);
        bool TryEarnMoney(float amount, string transactionKey, int gameDay, bool showNotification = true);
    }

    public interface IFarmProductAdapter
    {
        void RegisterAllModProducts();
        void UnregisterAll();
    }

    public sealed class RivalFacilityLeaseResult
    {
        public bool Success { get; set; }
        public string AddressKey { get; set; } = string.Empty;
        public string AddressDisplay { get; set; } = string.Empty;
        public string Neighborhood { get; set; } = string.Empty;
        public string OwnerRivalId { get; set; } = string.Empty;
        public string OwnerRivalName { get; set; } = string.Empty;
        public float DailyRent { get; set; }
    }

    public enum RivalFacilityStatus
    {
        Missing = 0,
        ActiveRival = 1,
        TakenOverByPlayer = 2,
        Vacated = 3
    }

    public interface IRivalWorldAdapter
    {
        bool IsAvailable { get; }
        RivalFacilityLeaseResult TryLeaseFacilityForCompetitor(CompetitorCompanyData comp, int currentDay);
        RivalFacilityStatus CheckFacilityStatus(string addressKey, string expectedBusinessTypeName);
        bool TrySyncFacilityEquipment(CompetitorCompanyData comp);
        bool TryCloseFacility(string addressKey);
    }
}
