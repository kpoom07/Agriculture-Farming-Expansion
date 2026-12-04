#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using BigAmbitions.Items;
using Buildings;
using Helpers;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Bridges FarmSimulationCoordinator to Big Ambitions' live BuildingRegistrations,
    /// placed ItemInstances, EmployeeInstances, and physical CargoInstances on storage racks.
    /// </summary>
    public sealed class GameFarmWorldAdapter : IFarmWorldAdapter
    {
        private readonly FarmConfigDatabase _config;
        private CompatibilitySnapshot? _cachedCompat;

        public GameFarmWorldAdapter(FarmConfigDatabase config)
        {
            _config = config;
        }

        public bool IsAvailable => SaveGameManager.Current != null;

        public List<FarmBuildingSnapshot> GetPlayerFarms()
        {
            var result = new List<FarmBuildingSnapshot>();
            if (SaveGameManager.Current == null)
                return result;

            try
            {
                var playerRegs = BuildingHelper.GetPlayerBuildingRegistrations(null, null);
                if (playerRegs == null)
                    return result;

                foreach (var reg in playerRegs)
                {
                    if (reg == null || !reg.HasEstablishedBusiness)
                        continue;

                    if (!GameBusinessTypeRegistrar.TryMapBusinessTypeToKind(reg.businessTypeName, out var kind))
                        continue;

                    var snap = new FarmBuildingSnapshot
                    {
                        AddressKey = FormatAddressKey(reg.Address),
                        BusinessName = string.IsNullOrWhiteSpace(reg.BusinessName) ? reg.GetDisplayName() : reg.BusinessName,
                        BusinessTypeName = reg.businessTypeName,
                        Kind = kind,
                        Neighborhood = reg.Neighborhood ?? string.Empty,
                        IsTemporarilyClosed = reg.temporarilyClosed
                    };

                    if (reg.itemInstances != null)
                    {
                        foreach (var kv in reg.itemInstances)
                        {
                            var inst = kv.Value;
                            if (inst == null || string.IsNullOrEmpty(inst.itemName))
                                continue;

                            string? eqId = GameEquipmentRegistrar.TryExtractEquipmentId(inst.itemName, _config);
                            if (string.IsNullOrEmpty(eqId))
                            {
                                // Reuse-first: recognize Vanilla Hydroponic Planter & Garden Workstation & Storage Shelves!
                                if (string.Equals(inst.itemName, "ba:itemname_hydroponicplanter", StringComparison.OrdinalIgnoreCase))
                                    eqId = "hydroponic_rack";
                                else if (string.Equals(inst.itemName, "ba:itemname_garden", StringComparison.OrdinalIgnoreCase))
                                    eqId = "orchard_planter";
                                else
                                {
                                    var def = inst.ItemCached ?? ItemsGetter.GetByName(inst.itemName, suppressError: true);
                                    if (def != null && (def.type & ItemType.StorageShelf) != 0)
                                        eqId = "farm_storage_rack";
                                }
                            }

                            if (string.IsNullOrEmpty(eqId))
                                continue;

                            var eqDef = _config.GetEquipment(eqId);
                            snap.PlacedStations.Add(new PlacedStationSnapshot
                            {
                                InstanceId = kv.Key.ToString(),
                                EquipmentId = eqId!,
                                Kind = ParseStationKind(eqDef?.StationKind)
                            });
                        }
                    }

                    result.Add(snap);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to scan player farm BuildingRegistrations", ex);
            }

            return result;
        }

        public List<FarmEmployeeSnapshot> GetEmployeesAtAddress(string addressKey)
        {
            var result = new List<FarmEmployeeSnapshot>();
            var game = SaveGameManager.Current;
            if (game?.EmployeeInstances == null || string.IsNullOrWhiteSpace(addressKey))
                return result;

            try
            {
                foreach (var emp in game.EmployeeInstances)
                {
                    if (emp == null || emp.IsCandidate || emp.assignedAddress == null)
                        continue;

                    if (!string.Equals(FormatAddressKey(emp.assignedAddress), addressKey, StringComparison.OrdinalIgnoreCase))
                        continue;

                    bool working = false;
                    try { working = !emp.isAbsent && emp.IsWorking(false, default); }
                    catch { working = !emp.isAbsent && emp.assignedWeeklyHours > 0; }

                    string fullName = emp.id;
                    try
                    {
                        var n = emp.GetEmployeeNameWithInfo();
                        if (!string.IsNullOrWhiteSpace(n)) fullName = n;
                    }
                    catch { }

                    string skill = string.Empty;
                    try { skill = emp.GetPrimarySkill() ?? string.Empty; } catch { }

                    result.Add(new FarmEmployeeSnapshot
                    {
                        EmployeeId = emp.id,
                        FullName = fullName,
                        HourlyWage = emp.hourlyWage,
                        AssignedWeeklyHours = emp.assignedWeeklyHours,
                        IsAbsent = emp.isAbsent,
                        IsWorkingNow = working,
                        PrimarySkillName = skill
                    });
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to query employees for '{addressKey}'", ex);
            }

            return result;
        }

        public bool IsFarmActivelyStaffedNow(string addressKey, int currentHour, bool requireShift)
        {
            var game = SaveGameManager.Current;
            if (game == null || string.IsNullOrWhiteSpace(addressKey))
                return false;

            try
            {
                var reg = FindPlayerBuildingRegistration(addressKey);
                if (reg == null || !reg.HasEstablishedBusiness)
                    return false;

                if (PlayerHelper.IsPlayerWorkingAtRegistration(reg))
                    return true;

                if (reg.temporarilyClosed)
                    return false;

                if (!requireShift)
                    return true;

                if (!BusinessHelper.IsBusinessOpen(reg, currentHour))
                    return false;

                var staff = GetEmployeesAtAddress(addressKey);
                return staff.Any(e => e.IsWorkingNow);
            }
            catch
            {
                return false;
            }
        }

        public int GetPhysicalItemStock(string addressKey, string itemId)
        {
            if (SaveGameManager.Current == null || string.IsNullOrWhiteSpace(addressKey) || string.IsNullOrWhiteSpace(itemId))
                return 0;

            try
            {
                var reg = FindPlayerBuildingRegistration(addressKey);
                if (reg == null)
                    return 0;

                int stock = 0;
                try { stock = BuildingHelper.CountTotalResourcesInStock(reg, itemId, includeProducers: false, includePallets: true, includeBoxItemInstances: true); }
                catch { }

                int manual = 0;
                if (reg.itemInstances != null)
                {
                    foreach (var inst in reg.itemInstances.Values)
                    {
                        if (inst == null) continue;
                        try { manual += inst.GetAmountByItemName(itemId); } catch { }
                    }
                }

                return Math.Max(stock, manual);
            }
            catch
            {
                return 0;
            }
        }

        public int TryConsumePhysicalItemStock(string addressKey, string itemId, int amount)
        {
            if (amount <= 0 || SaveGameManager.Current == null || string.IsNullOrWhiteSpace(addressKey) || string.IsNullOrWhiteSpace(itemId))
                return 0;

            try
            {
                var reg = FindPlayerBuildingRegistration(addressKey);
                if (reg?.itemInstances == null)
                    return 0;

                int remaining = amount;
                int consumed = 0;

                foreach (var inst in reg.itemInstances.Values.ToList())
                {
                    if (remaining <= 0) break;
                    if (inst?.cargoInstances == null || inst.cargoInstances.Count == 0) continue;

                    for (int i = inst.cargoInstances.Count - 1; i >= 0 && remaining > 0; i--)
                    {
                        var cargo = inst.cargoInstances[i];
                        if (cargo == null || cargo.amount <= 0) continue;
                        if (!string.Equals(cargo.itemName, itemId, StringComparison.OrdinalIgnoreCase)) continue;

                        int take = Math.Min(remaining, cargo.amount);
                        inst.ReduceFromCargo(cargo, take);
                        remaining -= take;
                        consumed += take;
                    }

                    try { BuildingHelper.RemoveEmptyCargo(inst.cargoInstances); } catch { }
                }

                if (remaining > 0)
                {
                    foreach (var inst in reg.itemInstances.Values.ToList())
                    {
                        if (remaining <= 0) break;
                        if (inst?.cargoInstances == null) continue;

                        foreach (var outer in inst.cargoInstances)
                        {
                            if (remaining <= 0) break;
                            if (outer?.nestedCargoInstances == null) continue;

                            for (int j = outer.nestedCargoInstances.Count - 1; j >= 0 && remaining > 0; j--)
                            {
                                var nested = outer.nestedCargoInstances[j];
                                if (nested == null || nested.amount <= 0) continue;
                                if (!string.Equals(nested.itemName, itemId, StringComparison.OrdinalIgnoreCase)) continue;

                                int take = Math.Min(remaining, nested.amount);
                                nested.amount -= take;
                                remaining -= take;
                                consumed += take;
                                if (nested.amount <= 0)
                                    outer.nestedCargoInstances.RemoveAt(j);
                            }

                            try { inst.OnItemsInCargoUpdated()?.Invoke(); } catch { }
                        }
                    }
                }

                if (consumed > 0)
                    SaveGameManager.MarkChange();

                return consumed;
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to consume '{itemId}' at '{addressKey}'", ex);
                return 0;
            }
        }

        public int TryDepositPhysicalItemStock(string addressKey, string itemId, int amount, float unitWholesalePrice)
        {
            if (amount <= 0 || SaveGameManager.Current == null || string.IsNullOrWhiteSpace(addressKey) || string.IsNullOrWhiteSpace(itemId))
                return 0;

            try
            {
                var reg = FindPlayerBuildingRegistration(addressKey);
                if (reg?.itemInstances == null)
                    return 0;

                var itemDef = ItemsGetter.GetByName(itemId, suppressError: true);
                int boxSize = Math.Max(1, itemDef?.boxSize ?? 20);
                int remaining = amount;
                int deposited = 0;

                // Prioritize StorageShelves (Farm Storage Racks, Cold Storage, Vanilla Storage Shelves & Pallet Shelves)
                var shelves = reg.itemInstances.Values
                    .Where(inst => inst != null &&
                                   ((inst.ItemCached ?? ItemsGetter.GetByName(inst.itemName, suppressError: true))?.type & ItemType.StorageShelf) != 0)
                    .ToList();

                foreach (var shelf in shelves)
                {
                    if (remaining <= 0) break;

                    // 1. Top up existing partial cargo stacks of the same item
                    if (shelf.cargoInstances != null)
                    {
                        foreach (var existing in shelf.cargoInstances)
                        {
                            if (remaining <= 0) break;
                            if (existing == null || !string.Equals(existing.itemName, itemId, StringComparison.OrdinalIgnoreCase))
                                continue;

                            int room = Math.Max(0, boxSize - existing.amount);
                            if (room > 0)
                            {
                                int add = Math.Min(remaining, room);
                                existing.amount += add;
                                remaining -= add;
                                deposited += add;
                            }
                        }
                    }

                    // 2. Add new CargoInstance boxes while shelf has capacity
                    while (remaining > 0)
                    {
                        int chunk = Math.Min(remaining, boxSize);
                        var box = new CargoInstance(itemId, chunk, Math.Max(1f, unitWholesalePrice), paid: true);
                        if (!shelf.TryToAddToCargo(box))
                            break;

                        remaining -= chunk;
                        deposited += chunk;
                    }

                    if (deposited > 0)
                    {
                        try { shelf.OnItemsInCargoUpdated()?.Invoke(); } catch { }
                    }
                }

                if (deposited > 0)
                    SaveGameManager.MarkChange();

                return deposited;
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to deposit '{itemId}' at '{addressKey}'", ex);
                return 0;
            }
        }

        public bool HasAllPhysicalInputs(string addressKey, IReadOnlyList<RecipeIngredient> ingredients)
        {
            if (ingredients == null || ingredients.Count == 0)
                return true;

            foreach (var ing in ingredients)
            {
                if (GetPhysicalItemStock(addressKey, ing.ItemId) < ing.Quantity)
                    return false;
            }
            return true;
        }

        public bool TryConsumeAllPhysicalInputsAtomic(string addressKey, IReadOnlyList<RecipeIngredient> ingredients)
        {
            if (!HasAllPhysicalInputs(addressKey, ingredients))
                return false;

            foreach (var ing in ingredients)
            {
                int taken = TryConsumePhysicalItemStock(addressKey, ing.ItemId, ing.Quantity);
                if (taken < ing.Quantity)
                    return false;
            }
            return true;
        }

        public CompatibilitySnapshot GetCompatibilityInfo()
        {
            if (_cachedCompat != null)
                return _cachedCompat;

            var snap = new CompatibilitySnapshot();
            try
            {
                var rloAsm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "RealLifeOverhaul", StringComparison.OrdinalIgnoreCase));

                if (rloAsm != null)
                {
                    snap.IsRLODetected = true;
                    snap.RLOVersion = rloAsm.GetName().Version?.ToString() ?? "unknown";
                    snap.StatusSummary = ModLoc.Get("agrifarm.compat.rlo_detected", snap.RLOVersion);
                }
                else
                {
                    snap.IsRLODetected = false;
                    snap.StatusSummary = ModLoc.Get("agrifarm.compat.vanilla");
                }
            }
            catch
            {
                snap.StatusSummary = ModLoc.Get("agrifarm.compat.vanilla");
            }

            _cachedCompat = snap;
            return snap;
        }

        private static BuildingRegistration? FindPlayerBuildingRegistration(string addressKey)
        {
            if (SaveGameManager.Current == null || string.IsNullOrWhiteSpace(addressKey))
                return null;

            var playerRegs = BuildingHelper.GetPlayerBuildingRegistrations(null, null);
            return playerRegs?.FirstOrDefault(r =>
                r != null && string.Equals(FormatAddressKey(r.Address), addressKey, StringComparison.OrdinalIgnoreCase));
        }

        public static string FormatAddressKey(Address? address)
            => address == null ? string.Empty : $"{address.streetNumber}|{address.streetName}";

        private static StationKind ParseStationKind(string? kind)
        {
            return kind switch
            {
                "CropStation" => StationKind.CropStation,
                "OrchardStation" => StationKind.OrchardStation,
                "LivestockPen" => StationKind.LivestockPen,
                "ProcessingMachine" => StationKind.ProcessingMachine,
                "Storage" => StationKind.Storage,
                _ => StationKind.Support
            };
        }
    }
}
