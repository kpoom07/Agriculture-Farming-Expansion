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

                // Collect valid player farm registrations first so WorldItemsHashSet is scanned in ONE O(W) pass
                // instead of nested O(F * W) across every farm.
                var farmEntries = new List<(BuildingRegistration Reg, FarmBuildingSnapshot Snap, HashSet<string> SeenIds)>(4);

                for (int rIdx = 0; rIdx < playerRegs.Count; rIdx++)
                {
                    var reg = playerRegs[rIdx];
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

                    var seenInstanceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    if (reg.itemInstances != null)
                    {
                        foreach (var kv in reg.itemInstances)
                            TryAddItemInstanceToSnapshot(snap, seenInstanceIds, kv.Key.ToString(), kv.Value);
                    }

                    farmEntries.Add((reg, snap, seenInstanceIds));
                }

                if (farmEntries.Count == 0)
                    return result;

                // Fallback 1: Single-pass O(W) scan over WorldItemsHashSet for all player farms
#pragma warning disable CS0618
                var worldItems = SaveGameManager.Current?.WorldItemsHashSet;
#pragma warning restore CS0618
                if (worldItems != null)
                {
                    foreach (var inst in worldItems)
                    {
                        if (inst == null || string.IsNullOrEmpty(inst.itemName))
                            continue;

                        int instNum;
                        string? instStreet;
                        if (inst.AddressCached != null)
                        {
                            instNum = inst.AddressCached.streetNumber;
                            instStreet = inst.AddressCached.streetName;
                        }
                        else if (!string.IsNullOrEmpty(inst.streetName))
                        {
                            instNum = inst.streetNumber;
                            instStreet = inst.streetName;
                        }
                        else
                        {
                            continue;
                        }

                        if (string.IsNullOrEmpty(instStreet))
                            continue;

                        for (int f = 0; f < farmEntries.Count; f++)
                        {
                            var entry = farmEntries[f];
                            var addr = entry.Reg.Address;
                            if (addr != null &&
                                addr.streetNumber == instNum &&
                                string.Equals(addr.streetName, instStreet, StringComparison.OrdinalIgnoreCase))
                            {
                                TryAddItemInstanceToSnapshot(entry.Snap, entry.SeenIds, $"world_{inst.GetHashCode()}", inst);
                                break;
                            }
                        }
                    }
                }

                // Fallback 2: If player is currently inside one of these farm buildings, include live BuildingManager controllers
                var game = SaveGameManager.Current;
                var liveCtrls = BuildingManager.Instance != null ? BuildingManager.Instance.allItemControllers : null;

                for (int f = 0; f < farmEntries.Count; f++)
                {
                    var (reg, snap, seenInstanceIds) = farmEntries[f];

                    if (game != null && reg.Address != null && liveCtrls != null &&
                        game.CurrentStreetNumber == reg.Address.streetNumber &&
                        string.Equals(game.CurrentStreetName, reg.Address.streetName, StringComparison.OrdinalIgnoreCase))
                    {
                        for (int i = 0; i < liveCtrls.Count; i++)
                        {
                            var ic = liveCtrls[i];
                            if (ic == null || !ic.gameObject.activeInHierarchy)
                                continue;

                            if (ic.ItemInstance != null)
                            {
                                TryAddItemInstanceToSnapshot(snap, seenInstanceIds, $"live_{ic.GetInstanceID()}", ic.ItemInstance);
                            }
                            else if (!string.IsNullOrEmpty(ic.itemName))
                            {
                                string liveKey = $"live_{ic.GetInstanceID()}";
                                if (!seenInstanceIds.Add(liveKey))
                                    continue;

                                string? eqId = GameEquipmentRegistrar.TryExtractEquipmentId(ic.itemName, _config);
                                if (string.IsNullOrEmpty(eqId))
                                {
                                    var def = ItemsGetter.GetByName(ic.itemName, suppressError: true);
                                    if (TryClassifyNativeFarmItem(ic.itemName, def, out var nativeMapped))
                                        eqId = nativeMapped;
                                }
                                if (string.IsNullOrEmpty(eqId))
                                    continue;

                                var eqDef = _config.GetEquipment(eqId);
                                var pos = ic.transform.position;
                                snap.PlacedStations.Add(new PlacedStationSnapshot
                                {
                                    InstanceId = liveKey,
                                    EquipmentId = eqId!,
                                    Kind = ParseStationKind(eqDef?.StationKind),
                                    HasWorldTransform = true,
                                    PositionX = pos.x,
                                    PositionZ = pos.z,
                                    RotationY = ic.transform.eulerAngles.y
                                });
                            }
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

        private void TryAddItemInstanceToSnapshot(
            FarmBuildingSnapshot snap,
            HashSet<string> seenInstanceIds,
            string fallbackKey,
            ItemInstance? inst)
        {
            if (inst == null || string.IsNullOrEmpty(inst.itemName))
                return;

            string instId = !string.IsNullOrEmpty(inst.id) ? inst.id : fallbackKey;
            if (!seenInstanceIds.Add(instId))
                return;

            // Migrate any legacy mod storage shelf IDs directly to Native Big Ambitions shelves
            if (string.Equals(inst.itemName, "agrifarm:itemname_eqfarmstoragerack", StringComparison.OrdinalIgnoreCase))
                inst.itemName = "ba:itemname_palletshelf";
            else if (string.Equals(inst.itemName, "agrifarm:itemname_eqfarmcoldstorage", StringComparison.OrdinalIgnoreCase))
                inst.itemName = "ba:itemname_industrialfridge";

            string? eqId = GameEquipmentRegistrar.TryExtractEquipmentId(inst.itemName, _config);
            if (string.IsNullOrEmpty(eqId))
            {
                var def = inst.ItemCached ?? ItemsGetter.GetByName(inst.itemName, suppressError: true);
                if (TryClassifyNativeFarmItem(inst.itemName, def, out var nativeMapped))
                    eqId = nativeMapped;
            }

            if (string.IsNullOrEmpty(eqId))
                return;

            var eqDef = _config.GetEquipment(eqId);
            snap.PlacedStations.Add(new PlacedStationSnapshot
            {
                InstanceId = instId,
                EquipmentId = eqId!,
                Kind = ParseStationKind(eqDef?.StationKind),
                HasWorldTransform = true,
                PositionX = inst.position.x,
                PositionZ = inst.position.z,
                RotationY = inst.yRotation
            });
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

                    string fullName = emp.id;
                    try
                    {
                        var n = emp.GetEmployeeNameWithInfo();
                        if (!string.IsNullOrWhiteSpace(n)) fullName = n;
                    }
                    catch { }

                    string skill = string.Empty;
                    float skillPct = 50f;
                    try
                    {
                        skill = emp.GetPrimarySkill() ?? string.Empty;
                        if (!string.IsNullOrEmpty(skill))
                        {
                            float val = emp.GetSkillValue(skill);
                            if (val >= 0f)
                                skillPct = Math.Min(100f, val);
                        }
                    }
                    catch { }

                    bool working = false;
                    try
                    {
                        if (!emp.isAbsent)
                        {
                            // Drivers / warehouse workers assigned to a Farm building often do not use
                            // painted building WorkShifts (matching native Warehouse VehicleSlot drivers),
                            // so treat unscheduled driver-capable staff as available on demand.
                            working = emp.IsAssignedToAnyWorkShift()
                                ? emp.IsWorking(false, default)
                                : (emp.assignedWeeklyHours > 0 || Production.FarmWarehouseDispatchService.IsDriverCapableSkill(skill));
                        }
                    }
                    catch { working = !emp.isAbsent && (emp.assignedWeeklyHours > 0 || Production.FarmWarehouseDispatchService.IsDriverCapableSkill(skill)); }

                    result.Add(new FarmEmployeeSnapshot
                    {
                        EmployeeId = emp.id,
                        FullName = fullName,
                        HourlyWage = emp.hourlyWage,
                        AssignedWeeklyHours = emp.assignedWeeklyHours,
                        IsAbsent = emp.isAbsent,
                        IsWorkingNow = working,
                        PrimarySkillName = skill,
                        PrimarySkillPct = skillPct
                    });
                }

                // Merge professionals hired via RealLifeOverhaul's "Open Roles" ("เปิดตำแหน่งงาน")
                var rloPeople = RLOHiringBridge.GetRLOPeopleAtAddress(addressKey);
                if (rloPeople.Count > 0)
                {
                    var existingIds = new HashSet<string>(result.Select(x => x.EmployeeId), StringComparer.OrdinalIgnoreCase);
                    foreach (var p in rloPeople)
                    {
                        if (!p.IsOffGamePayroll)
                            continue;

                        string rloEmpId = "rlo_" + (!string.IsNullOrWhiteSpace(p.ProfileId) ? p.ProfileId : p.FullName.Replace(" ", "_"));
                        if (!existingIds.Add(rloEmpId))
                            continue;

                        result.Add(new FarmEmployeeSnapshot
                        {
                            EmployeeId = rloEmpId,
                            FullName = p.FullName,
                            HourlyWage = p.HourlyWage,
                            AssignedWeeklyHours = 40,
                            IsAbsent = false,
                            IsWorkingNow = true,
                            PrimarySkillName = "RLO Open Roles",
                            PrimarySkillPct = 75f
                        });
                    }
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
                if (!TryParseAddressKey(addressKey, out int targetStreetNum, out string targetStreetName))
                    return false;

                var reg = FindPlayerBuildingRegistration(targetStreetNum, targetStreetName);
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

                // Zero-allocation scan over EmployeeInstances (avoids GetEmployeesAtAddress snapshot/LINQ allocations)
                var emps = game.EmployeeInstances;
                if (emps != null)
                {
                    for (int i = 0; i < emps.Count; i++)
                    {
                        var emp = emps[i];
                        if (emp == null || emp.IsCandidate || emp.isAbsent || emp.assignedAddress == null)
                            continue;

                        if (!AddressMatches(emp.assignedAddress, targetStreetNum, targetStreetName))
                            continue;

                        try
                        {
                            if (emp.IsAssignedToAnyWorkShift())
                            {
                                if (emp.IsWorking(false, default))
                                    return true;
                            }
                            else if (emp.assignedWeeklyHours > 0)
                            {
                                return true;
                            }
                            else
                            {
                                string skill = emp.GetPrimarySkill() ?? string.Empty;
                                if (Production.FarmWarehouseDispatchService.IsDriverCapableSkill(skill))
                                    return true;
                            }
                        }
                        catch
                        {
                            if (emp.assignedWeeklyHours > 0)
                                return true;
                        }
                    }
                }

                // Fallback: check off-payroll RLO professionals assigned to this farm
                return RLOHiringBridge.HasOffPayrollRLOStaffAtAddress(targetStreetNum, targetStreetName);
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

                        for (int k = inst.cargoInstances.Count - 1; k >= 0 && remaining > 0; k--)
                        {
                            var outer = inst.cargoInstances[k];
                            if (outer?.nestedCargoInstances == null) continue;

                            bool touched = false;
                            for (int j = outer.nestedCargoInstances.Count - 1; j >= 0 && remaining > 0; j--)
                            {
                                var nested = outer.nestedCargoInstances[j];
                                if (nested == null || nested.amount <= 0) continue;
                                if (!string.Equals(nested.itemName, itemId, StringComparison.OrdinalIgnoreCase)) continue;

                                int take = Math.Min(remaining, nested.amount);
                                nested.amount -= take;
                                remaining -= take;
                                consumed += take;
                                touched = true;
                                if (nested.amount <= 0)
                                    outer.nestedCargoInstances.RemoveAt(j);
                            }

                            if (touched && outer.nestedCargoInstances.Count == 0 &&
                                string.Equals(outer.itemName, "ba:itemname_pallet", StringComparison.OrdinalIgnoreCase))
                            {
                                inst.ReduceFromCargo(outer, outer.amount);
                            }

                            if (touched)
                                try { inst.OnItemsInCargoUpdated()?.Invoke(); } catch { }
                        }

                        try { BuildingHelper.RemoveEmptyCargo(inst.cargoInstances); } catch { }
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

                // Use 100% Native Big Ambitions StorageShelves & Cold Storage Fridges/Freezers
                // (prioritizing Cold Storage units first for perishable dairy, meat, eggs & fresh produce)
                bool preferCold = IsPerishableOutput(itemId);
                var shelves = reg.itemInstances.Values
                    .Where(inst => inst != null && IsValidNativeProduceStorage(inst))
                    .OrderByDescending(inst => preferCold && IsColdStorageItemName(inst.itemName) ? 1 : 0)
                    .ToList();

                var palletDef = ItemsGetter.GetByName("ba:itemname_pallet", suppressError: true);
                int palletCap = Math.Max(1, palletDef?.cargoCapacity ?? 20);

                foreach (var shelf in shelves)
                {
                    if (remaining <= 0) break;

                    int shelfDepositedBefore = deposited;
                    var shelfDef = shelf.ItemCached ?? ItemsGetter.GetByName(shelf.itemName, suppressError: true);
                    bool isPalletShelf = IsPalletOnlyShelf(shelf.itemName, shelfDef);

                    if (isPalletShelf)
                    {
                        // Pallet shelves (e.g. ba:itemname_palletshelf in Warehouses) only accept ba:itemname_pallet
                        // with boxes stored inside pallet.nestedCargoInstances.
                        if (shelf.cargoInstances != null)
                        {
                            // 1a. Top up partial nested boxes of the same item on existing pallets
                            foreach (var outer in shelf.cargoInstances)
                            {
                                if (remaining <= 0) break;
                                if (outer?.nestedCargoInstances == null) continue;

                                foreach (var nested in outer.nestedCargoInstances)
                                {
                                    if (remaining <= 0) break;
                                    if (nested == null || !string.Equals(nested.itemName, itemId, StringComparison.OrdinalIgnoreCase))
                                        continue;

                                    int room = Math.Max(0, boxSize - nested.amount);
                                    if (room > 0)
                                    {
                                        int add = Math.Min(remaining, room);
                                        nested.amount += add;
                                        remaining -= add;
                                        deposited += add;
                                    }
                                }
                            }

                            // 1b. Add new boxes onto existing pallets that are empty or already hold this item
                            foreach (var outer in shelf.cargoInstances)
                            {
                                if (remaining <= 0) break;
                                if (outer == null || !string.Equals(outer.itemName, "ba:itemname_pallet", StringComparison.OrdinalIgnoreCase))
                                    continue;

                                outer.nestedCargoInstances ??= new List<NestedCargoInstance>();
                                bool compatiblePallet = outer.nestedCargoInstances.Count == 0 ||
                                                        outer.nestedCargoInstances.All(n => n != null && string.Equals(n.itemName, itemId, StringComparison.OrdinalIgnoreCase));
                                if (!compatiblePallet)
                                    continue;

                                while (remaining > 0 && outer.nestedCargoInstances.Count < palletCap)
                                {
                                    int chunk = Math.Min(remaining, boxSize);
                                    outer.nestedCargoInstances.Add(new NestedCargoInstance(itemId, chunk, Math.Max(1f, unitWholesalePrice), null));
                                    remaining -= chunk;
                                    deposited += chunk;
                                }
                            }
                        }

                        // 2. Add new pallets filled with boxes while the pallet shelf has free pallet slots
                        while (remaining > 0)
                        {
                            var pallet = new CargoInstance("ba:itemname_pallet", 1, 0f, paid: true)
                            {
                                nestedCargoInstances = new List<NestedCargoInstance>()
                            };

                            int palletUnits = 0;
                            int simRemaining = remaining;
                            while (simRemaining > 0 && pallet.nestedCargoInstances.Count < palletCap)
                            {
                                int chunk = Math.Min(simRemaining, boxSize);
                                pallet.nestedCargoInstances.Add(new NestedCargoInstance(itemId, chunk, Math.Max(1f, unitWholesalePrice), null));
                                simRemaining -= chunk;
                                palletUnits += chunk;
                            }

                            if (!shelf.TryToAddToCargo(pallet))
                                break;

                            remaining -= palletUnits;
                            deposited += palletUnits;
                        }
                    }
                    else
                    {
                        int slotCap = boxSize;
                        try
                        {
                            var probe = new CargoInstance(itemId, 1, Math.Max(1f, unitWholesalePrice), paid: true);
                            int nativeCap = probe.GetMaxStockCapacity(shelf);
                            if (nativeCap > slotCap)
                                slotCap = nativeCap;
                        }
                        catch { }

                        // 1. Top up existing partial cargo stacks of the same item
                        if (shelf.cargoInstances != null)
                        {
                            foreach (var existing in shelf.cargoInstances)
                            {
                                if (remaining <= 0) break;
                                if (existing == null || !string.Equals(existing.itemName, itemId, StringComparison.OrdinalIgnoreCase))
                                    continue;
                                if (existing.nestedCargoInstances != null && existing.nestedCargoInstances.Count > 0)
                                    continue;

                                int room = Math.Max(0, slotCap - existing.amount);
                                if (room > 0)
                                {
                                    int add = Math.Min(remaining, room);
                                    existing.amount += add;
                                    remaining -= add;
                                    deposited += add;
                                }
                            }
                        }

                        // 2. Add new CargoInstance boxes directly (native ba:itemname_palletshelf & shelves
                        // store product CargoInstances directly in cargoInstances so CountTotalResourcesInStock,
                        // CountResourcesInPallets, Warehouse UI, and Logistics Delivery all recognize them)
                        while (remaining > 0)
                        {
                            int chunk = Math.Min(remaining, slotCap);
                            var box = new CargoInstance(itemId, chunk, Math.Max(1f, unitWholesalePrice), paid: true);
                            if (!shelf.TryToAddToCargo(box))
                                break;

                            remaining -= chunk;
                            deposited += chunk;
                        }
                    }

                    if (deposited > shelfDepositedBefore)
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

        public List<WarehouseDestinationSnapshot> GetPlayerDestinationWarehouses()
        {
            var result = new List<WarehouseDestinationSnapshot>();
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

                    if (!string.Equals(reg.businessTypeName, "ba:businesstype_warehouse", StringComparison.OrdinalIgnoreCase))
                        continue;

                    int shelfCount = 0;
                    if (reg.itemInstances != null)
                    {
                        foreach (var inst in reg.itemInstances.Values)
                        {
                            if (inst != null && IsValidNativeProduceStorage(inst))
                                shelfCount++;
                        }
                    }

                    result.Add(new WarehouseDestinationSnapshot
                    {
                        AddressKey = FormatAddressKey(reg.Address),
                        BusinessName = string.IsNullOrWhiteSpace(reg.BusinessName) ? reg.GetDisplayName() : reg.BusinessName,
                        Neighborhood = reg.Neighborhood ?? string.Empty,
                        IsTemporarilyClosed = reg.temporarilyClosed,
                        StorageShelfCount = shelfCount
                    });
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to scan player destination warehouses: {ex.Message}");
            }

            return result;
        }

        public List<FarmVehicleSnapshot> GetFarmVehicles(string addressKey)
        {
            var result = new List<FarmVehicleSnapshot>();
            var game = SaveGameManager.Current;
            if (game == null || string.IsNullOrWhiteSpace(addressKey))
                return result;

            try
            {
                var reg = FindPlayerBuildingRegistration(addressKey);
                if (reg is not Entities.Warehouse wh)
                    return result;

                var vehicleById = new Dictionary<string, VehicleInstance>(StringComparer.OrdinalIgnoreCase);
                if (game.VehicleInstances != null)
                {
                    foreach (var v in game.VehicleInstances)
                    {
                        if (v != null && !string.IsNullOrWhiteSpace(v.id))
                            vehicleById[v.id] = v;
                    }
                }

                var seenVehicleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                void AddVehicleSnapshot(string? vehicleId, string? driverId, bool isFromSlot)
                {
                    if (string.IsNullOrWhiteSpace(vehicleId) || !seenVehicleIds.Add(vehicleId!))
                        return;

                    if (!vehicleById.TryGetValue(vehicleId!, out var veh) || veh == null)
                        return;

                    int maxBoxes = 0;
                    try { maxBoxes = Math.Max(0, veh.GetMaxCargoSize()); } catch { }
                    if (maxBoxes <= 0)
                        return;

                    string driverName = string.Empty;
                    bool driverWorking = false;
                    if (!string.IsNullOrWhiteSpace(driverId) && game.EmployeeInstances != null)
                    {
                        var drv = game.EmployeeInstances.FirstOrDefault(e =>
                            e != null && !e.IsCandidate &&
                            string.Equals(e.id, driverId, StringComparison.OrdinalIgnoreCase));
                        if (drv != null)
                        {
                            driverName = drv.id;
                            try
                            {
                                var n = drv.GetEmployeeNameWithInfo();
                                if (!string.IsNullOrWhiteSpace(n)) driverName = n;
                            }
                            catch { }

                            // Warehouse VehicleSlot drivers (Settings -> Drivers -> Slot #1/#2) operate
                            // automatically on their assigned truck without needing a painted building WorkShift.
                            // Count any assigned slot driver as active whenever they are not absent.
                            driverWorking = !drv.isAbsent;
                        }
                    }

                    result.Add(new FarmVehicleSnapshot
                    {
                        VehicleId = veh.id,
                        VehicleTypeName = veh.vehicleTypeName ?? string.Empty,
                        MaxCargoBoxes = maxBoxes,
                        AssignedDriverId = driverId ?? string.Empty,
                        AssignedDriverName = driverName,
                        IsDriverWorkingNow = driverWorking,
                        IsFromSlot = isFromSlot
                    });
                }

                // 1. Vehicles assigned to native Warehouse vehicleSlots
                if (wh.vehicleSlots != null)
                {
                    foreach (var slot in wh.vehicleSlots)
                    {
                        if (slot == null || string.IsNullOrWhiteSpace(slot.vehicleInstanceId))
                            continue;

                        AddVehicleSnapshot(slot.vehicleInstanceId, slot.employeeDriverId, isFromSlot: true);
                    }
                }

                // 2. Vehicles physically parked in the farm warehouse's parking spots
                try
                {
                    var parkedIds = wh.GetVehiclesInParkingSpots();
                    if (parkedIds != null)
                    {
                        foreach (var pid in parkedIds)
                            AddVehicleSnapshot(pid, null, isFromSlot: false);
                    }
                }
                catch { }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to scan farm vehicles at '{addressKey}': {ex.Message}");
            }

            return result;
        }

        public int GetItemBoxSize(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return 20;
            try
            {
                var def = ItemsGetter.GetByName(itemId, suppressError: true);
                return Math.Max(1, def?.boxSize ?? 20);
            }
            catch
            {
                return 20;
            }
        }

        public float GetItemWholesalePrice(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return 6f;
            try
            {
                var def = ItemsGetter.GetByName(itemId, suppressError: true);
                return Math.Max(1f, def?.wholesalePrice ?? 6f);
            }
            catch
            {
                return 6f;
            }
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

            if (!TryParseAddressKey(addressKey, out int streetNumber, out string streetName))
                return null;

            return FindPlayerBuildingRegistration(streetNumber, streetName);
        }

        private static BuildingRegistration? FindPlayerBuildingRegistration(int streetNumber, string streetName)
        {
            if (SaveGameManager.Current == null || string.IsNullOrEmpty(streetName))
                return null;

            var playerRegs = BuildingHelper.GetPlayerBuildingRegistrations(null, null);
            if (playerRegs == null)
                return null;

            for (int i = 0; i < playerRegs.Count; i++)
            {
                var r = playerRegs[i];
                if (r != null && AddressMatches(r.Address, streetNumber, streetName))
                    return r;
            }

            return null;
        }

        public static bool TryParseAddressKey(string addressKey, out int streetNumber, out string streetName)
        {
            int sep = addressKey.IndexOf('|');
            if (sep <= 0)
                sep = addressKey.IndexOf(' ');

            if (sep <= 0 || sep >= addressKey.Length - 1)
            {
                streetNumber = 0;
                streetName = string.Empty;
                return false;
            }

            if (!int.TryParse(addressKey.Substring(0, sep), out streetNumber))
            {
                streetName = string.Empty;
                return false;
            }

            streetName = addressKey.Substring(sep + 1).Trim();
            return streetName.Length > 0;
        }

        private static bool AddressMatches(Address? addr, int streetNumber, string streetName)
        {
            return addr != null &&
                   addr.streetNumber == streetNumber &&
                   string.Equals(addr.streetName, streetName, StringComparison.OrdinalIgnoreCase);
        }

        public static string FormatAddressKey(Address? address)
            => address == null ? string.Empty : $"{address.streetNumber}|{address.streetName}";

        public static bool IsColdStorageItemName(string? itemName)
        {
            if (string.IsNullOrEmpty(itemName))
                return false;

            return itemName!.IndexOf("fridge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemName.IndexOf("freezer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   string.Equals(itemName, "agrifarm:itemname_eqfarmcoldstorage", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsPalletOnlyShelf(string? itemName, Item? def)
        {
            // Native ba:itemname_palletshelf stores retail product CargoInstances directly in
            // shelf.cargoInstances (verified against BuildingHelper.CountResourcesInPallets &
            // BuildingHelper.GetItemsWithStock). Only treat a shelf as pallet-wrapper-only if
            // its actual itemsWhitelist strictly restricts it to ba:itemname_pallet.
            if (def?.itemsWhitelist != null && def.itemsWhitelist.Length > 0)
            {
                return def.itemsWhitelist.All(w => string.Equals(w, "ba:itemname_pallet", StringComparison.OrdinalIgnoreCase));
            }

            return false;
        }

        /// <summary>
        /// Recovers any goods previously wrapped inside legacy CargoInstance("ba:itemname_pallet")
        /// with nestedCargoInstances on normal shelves / ba:itemname_palletshelf, unwrapping them
        /// into direct CargoInstances so native Warehouse UI & Delivery recognize them immediately.
        /// </summary>
        public int MigrateLegacyNestedPalletCargo()
        {
            if (SaveGameManager.Current == null)
                return 0;

            int totalRecoveredUnits = 0;
            try
            {
                var playerRegs = BuildingHelper.GetPlayerBuildingRegistrations(null, null);
                if (playerRegs == null)
                    return 0;

                foreach (var reg in playerRegs)
                {
                    if (reg?.itemInstances == null || reg.Address == null)
                        continue;

                    string addressKey = FormatAddressKey(reg.Address);
                    var toUnwrap = new List<(ItemInstance Shelf, CargoInstance Outer, List<NestedCargoInstance> Nested)>();

                    foreach (var shelf in reg.itemInstances.Values)
                    {
                        if (shelf?.cargoInstances == null || shelf.cargoInstances.Count == 0)
                            continue;

                        var shelfDef = shelf.ItemCached ?? ItemsGetter.GetByName(shelf.itemName, suppressError: true);
                        if (IsPalletOnlyShelf(shelf.itemName, shelfDef))
                            continue;

                        foreach (var outer in shelf.cargoInstances)
                        {
                            if (outer == null || !string.Equals(outer.itemName, "ba:itemname_pallet", StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (outer.nestedCargoInstances == null || outer.nestedCargoInstances.Count == 0)
                                continue;

                            toUnwrap.Add((shelf, outer, outer.nestedCargoInstances.ToList()));
                        }
                    }

                    if (toUnwrap.Count == 0)
                        continue;

                    int buildingRecovered = 0;
                    foreach (var (shelf, outer, nestedList) in toUnwrap)
                    {
                        // Remove wrapper pallet first to free its slot on the shelf
                        try { shelf.RemoveFromCargo(outer); }
                        catch { shelf.cargoInstances?.Remove(outer); }

                        var leftovers = new List<NestedCargoInstance>();
                        foreach (var nested in nestedList)
                        {
                            if (nested == null || string.IsNullOrWhiteSpace(nested.itemName) || nested.amount <= 0)
                                continue;

                            float price = nested.pricePerUnit > 0f ? nested.pricePerUnit : GetItemWholesalePrice(nested.itemName);
                            int deposited = TryDepositPhysicalItemStock(addressKey, nested.itemName, nested.amount, price);
                            buildingRecovered += deposited;

                            if (deposited < nested.amount)
                            {
                                leftovers.Add(new NestedCargoInstance(nested.itemName, nested.amount - deposited, price, nested.customColors));
                            }
                        }

                        if (leftovers.Count > 0)
                        {
                            outer.nestedCargoInstances = leftovers;
                            shelf.TryToAddToCargo(outer);
                        }

                        try { shelf.OnItemsInCargoUpdated()?.Invoke(); } catch { }
                    }

                    if (buildingRecovered > 0)
                    {
                        totalRecoveredUnits += buildingRecovered;
                        ModLogger.Info($"Unwrapped {buildingRecovered} legacy nested-pallet unit(s) into direct native shelf cargo at '{reg.BusinessName}'.");
                    }
                }

                if (totalRecoveredUnits > 0)
                    SaveGameManager.MarkChange();
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to migrate legacy nested pallet cargo: {ex.Message}");
            }

            return totalRecoveredUnits;
        }

        private static bool IsValidNativeProduceStorage(ItemInstance inst)
        {
            var def = inst.ItemCached ?? ItemsGetter.GetByName(inst.itemName, suppressError: true);
            if (def == null)
                return false;

            if ((def.type & ItemType.StorageShelf) != 0)
                return true;

            if (def.cargoCapacity > 0 && (IsColdStorageItemName(inst.itemName) ||
                                          string.Equals(inst.itemName, "ba:itemname_woodenproductcrate", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(inst.itemName, "ba:itemname_fruitpallet", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            return false;
        }

        private static bool IsPerishableOutput(string itemId)
        {
            return itemId.IndexOf("milk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("cheese", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("yogurt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("meat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("beef", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("pork", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("egg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   itemId.IndexOf("juice", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool TryClassifyNativeFarmItem(string? itemName, out string mappedEquipmentId)
            => TryClassifyNativeFarmItem(itemName, isStorageShelfType: false, out mappedEquipmentId);

        public static bool TryClassifyNativeFarmItem(string? itemName, Item? itemDef, out string mappedEquipmentId)
            => TryClassifyNativeFarmItem(itemName, itemDef != null && (itemDef.type & ItemType.StorageShelf) != 0, out mappedEquipmentId);

        public static bool TryClassifyNativeFarmItem(string? itemName, bool isStorageShelfType, out string mappedEquipmentId)
        {
            mappedEquipmentId = string.Empty;
            if (string.IsNullOrEmpty(itemName))
                return false;

            if (string.Equals(itemName, "ba:itemname_hydroponicplanter", StringComparison.OrdinalIgnoreCase))
            {
                mappedEquipmentId = "hydroponic_rack";
                return true;
            }
            if (string.Equals(itemName, "ba:itemname_garden", StringComparison.OrdinalIgnoreCase))
            {
                mappedEquipmentId = "orchard_planter";
                return true;
            }
            if (string.Equals(itemName, "ba:itemname_conveyorbelt", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(itemName, "ba:itemname_conveyorbeltsplitter", StringComparison.OrdinalIgnoreCase))
            {
                mappedEquipmentId = "conveyor_belt";
                return true;
            }
            if (string.Equals(itemName, "ba:itemname_bottlingmachine", StringComparison.OrdinalIgnoreCase))
            {
                mappedEquipmentId = "bottle_filler";
                return true;
            }
            if (string.Equals(itemName, "ba:itemname_packagingmachine", StringComparison.OrdinalIgnoreCase))
            {
                mappedEquipmentId = "packaging_machine";
                return true;
            }
            if (string.Equals(itemName, "ba:itemname_foodcuttingmachine", StringComparison.OrdinalIgnoreCase))
            {
                mappedEquipmentId = "butchery_station";
                return true;
            }
            if (string.Equals(itemName, "ba:itemname_industrialblendingmachine", StringComparison.OrdinalIgnoreCase))
            {
                mappedEquipmentId = "juicer_machine";
                return true;
            }

            if (IsColdStorageItemName(itemName))
            {
                mappedEquipmentId = "farm_cold_storage";
                return true;
            }

            if (string.Equals(itemName, "ba:itemname_palletshelf", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(itemName, "ba:itemname_storageshelf", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(itemName, "ba:itemname_woodenproductcrate", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(itemName, "ba:itemname_fruitpallet", StringComparison.OrdinalIgnoreCase) ||
                isStorageShelfType)
            {
                mappedEquipmentId = "farm_storage_rack";
                return true;
            }

            return false;
        }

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
