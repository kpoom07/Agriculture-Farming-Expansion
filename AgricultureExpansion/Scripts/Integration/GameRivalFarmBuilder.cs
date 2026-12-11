#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using BigAmbitions.Items;
using BigAmbitions.Rivals;
using Buildings.BuildingTypes.Shared;
using Helpers;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Leases real vacant warehouse buildings on the Big Ambitions city map for AI Farming & Livestock
    /// competitors, assigns them to active native Rivals, configures their BusinessType, schedule,
    /// and AI employees, and places real 3D farm/livestock equipment ItemInstances inside.
    /// Always reserves vacant warehouses for the player and safely releases buildings on closure.
    /// </summary>
    public sealed class GameRivalFarmBuilder : IRivalWorldAdapter
    {
        private const int MinVacantWarehousesReservedForPlayer = 4;
        private const int MaxPlacedItemsPerRivalFacility = 16;

        public bool IsAvailable => SaveGameManager.Current?.BuildingRegistrations != null;

        public RivalFacilityLeaseResult TryLeaseFacilityForCompetitor(CompetitorCompanyData comp, int currentDay)
        {
            var result = new RivalFacilityLeaseResult();
            var game = SaveGameManager.Current;
            if (game?.BuildingRegistrations == null || comp == null)
                return result;

            try
            {
                var vacantWarehouses = game.BuildingRegistrations
                    .Where(r => r != null &&
                                r.AvailableForRent &&
                                !r.RentedByPlayer &&
                                !r.HasEstablishedBusiness &&
                                string.IsNullOrEmpty(r.businessOwnerRivalId) &&
                                string.Equals(r.GetBuildingType(), "ba:buildingtype_warehouse", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                // Always leave enough vacant warehouses available for the player to rent
                if (vacantWarehouses.Count <= MinVacantWarehousesReservedForPlayer)
                {
                    if (ModLogger.ShowDebugLogs)
                        ModLogger.Info($"Skipping physical rival lease for '{comp.CompanyName}': only {vacantWarehouses.Count} vacant warehouse(s) left (reserve={MinVacantWarehousesReservedForPlayer}).");
                    return result;
                }

                // Prefer neighborhoods with the most vacant warehouses, and pick smaller/medium warehouses first
                var neighborhoodCounts = vacantWarehouses
                    .GroupBy(r => r.Neighborhood ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

                var chosen = vacantWarehouses
                    .OrderByDescending(r => neighborhoodCounts.TryGetValue(r.Neighborhood ?? string.Empty, out var cnt) ? cnt : 0)
                    .ThenBy(r => r.BuildingCached != null ? r.BuildingCached.totalSqm : 200)
                    .ThenBy(r => r.RentPerDay)
                    .FirstOrDefault();

                if (chosen == null)
                    return result;

                var rival = SelectAvailableRival(game);
                if (rival == null)
                {
                    ModLogger.Warn($"No active native Rival found to own '{comp.CompanyName}'.");
                    return result;
                }

                string businessTypeName = GameBusinessTypeRegistrar.GetBusinessTypeName(comp.BusinessType);

                chosen.AvailableForRent = false;
                chosen.RentedByPlayer = false;
                chosen.businessOwnerRivalId = rival.id;
                chosen.BusinessName = comp.CompanyName;
                chosen.businessTypeName = businessTypeName;
                chosen.creationDay = Math.Max(1, currentDay);
                chosen.temporarilyClosed = false;
                chosen.takeoverOfferAcceptRate = 0.65f;

                ConfigureRivalSchedule(chosen);
                PopulateFacilityEquipment(chosen, comp);

                try { chosen.GenerateAiBusinessEmployees(); }
                catch (Exception ex) { if (ModLogger.ShowDebugLogs) ModLogger.Warn($"GenerateAiBusinessEmployees skipped for '{comp.CompanyName}': {ex.Message}"); }

                EnsureRivalFarmEmployees(chosen, comp);

                try { chosen.OnBusinessTypeChanged(); }
                catch (Exception ex) { if (ModLogger.ShowDebugLogs) ModLogger.Warn($"OnBusinessTypeChanged skipped for '{comp.CompanyName}': {ex.Message}"); }

                try { GlobalEvents.onBuildingRegistrationChange?.Invoke(chosen.Address); } catch { }
                try { RivalsHelper.RefreshRivals(false); } catch { }
                try { SaveGameManager.MarkChange(); } catch { }

                string addressKey = GameFarmWorldAdapter.FormatAddressKey(chosen.Address);
                string addressDisplay = $"{chosen.StreetNumber} {chosen.StreetName}".Trim();

                result.Success = true;
                result.AddressKey = addressKey;
                result.AddressDisplay = addressDisplay;
                result.Neighborhood = chosen.Neighborhood ?? string.Empty;
                result.OwnerRivalId = rival.id;
                result.OwnerRivalName = string.IsNullOrWhiteSpace(rival.rivalName) ? rival.id : rival.rivalName;
                result.DailyRent = chosen.RentPerDay > 0f ? chosen.RentPerDay : comp.DailyPremisesRent;

                ModLogger.Info($"Rival '{result.OwnerRivalName}' opened {comp.BusinessType} '{comp.CompanyName}' at {addressDisplay} ({result.Neighborhood}).");
                return result;
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to lease physical warehouse for competitor '{comp.CompanyName}'", ex);
                return result;
            }
        }

        public RivalFacilityStatus CheckFacilityStatus(string addressKey, string expectedBusinessTypeName)
        {
            var reg = FindRegistration(addressKey);
            if (reg == null)
                return RivalFacilityStatus.Missing;

            if (reg.RentedByPlayer)
                return RivalFacilityStatus.TakenOverByPlayer;

            if (reg.AvailableForRent ||
                string.IsNullOrEmpty(reg.businessOwnerRivalId) ||
                !string.Equals(reg.businessTypeName, expectedBusinessTypeName, StringComparison.OrdinalIgnoreCase))
            {
                return RivalFacilityStatus.Vacated;
            }

            return RivalFacilityStatus.ActiveRival;
        }

        public bool TrySyncFacilityEquipment(CompetitorCompanyData comp)
        {
            if (comp == null || string.IsNullOrWhiteSpace(comp.AddressKey))
                return false;

            try
            {
                var reg = FindRegistration(comp.AddressKey);
                if (reg == null || reg.RentedByPlayer || reg.AvailableForRent)
                    return false;

                bool staffChanged = EnsureRivalFarmEmployees(reg, comp);

                int existingCount = reg.itemInstances?.Count ?? 0;
                int desiredTotal = Math.Min(MaxPlacedItemsPerRivalFacility, Math.Max(4, comp.EquipmentUnits + 3));
                int added = existingCount < desiredTotal ? PopulateFacilityEquipment(reg, comp) : 0;

                if (added > 0 || staffChanged)
                {
                    try { SaveGameManager.MarkChange(); } catch { }
                    if (added > 0 && ModLogger.ShowDebugLogs)
                        ModLogger.Info($"Expanded physical equipment at rival farm '{comp.CompanyName}' (+{added} stations).");
                }
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"TrySyncFacilityEquipment error for '{comp.CompanyName}': {ex.Message}");
                return false;
            }
        }

        public bool TryCloseFacility(string addressKey)
        {
            if (string.IsNullOrWhiteSpace(addressKey))
                return false;

            try
            {
                var reg = FindRegistration(addressKey);
                if (reg == null || reg.RentedByPlayer)
                    return false;

                try { reg.ShutDownAIBusiness(); } catch { }

                reg.AvailableForRent = true;
                reg.businessOwnerRivalId = null;
                reg.BusinessName = null;
                reg.businessTypeName = null;

                try { GlobalEvents.onBuildingRegistrationChange?.Invoke(reg.Address); } catch { }
                try { RivalsHelper.RefreshRivals(false); } catch { }
                try { SaveGameManager.MarkChange(); } catch { }

                ModLogger.Info($"Closed rival agricultural facility at {reg.StreetNumber} {reg.StreetName} and returned warehouse to rental market.");
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"TryCloseFacility error for '{addressKey}': {ex.Message}");
                return false;
            }
        }

        private static BuildingRegistration? FindRegistration(string addressKey)
        {
            var regs = SaveGameManager.Current?.BuildingRegistrations;
            if (regs == null || string.IsNullOrWhiteSpace(addressKey))
                return null;

            return regs.FirstOrDefault(r =>
                r != null && string.Equals(GameFarmWorldAdapter.FormatAddressKey(r.Address), addressKey, StringComparison.OrdinalIgnoreCase));
        }

        private static RivalData? SelectAvailableRival(GameInstance game)
        {
            var candidates = new List<RivalData>();

            try
            {
                var nonSpecial = RivalsHelper.GetNonSpecialRivals();
                if (nonSpecial != null)
                    candidates.AddRange(nonSpecial.Where(r => r != null && !string.IsNullOrEmpty(r.id) && !RivalsHelper.IsRivalDefeated(r.id)));
            }
            catch { }

            if (candidates.Count == 0)
            {
                try
                {
                    var all = RivalsHelper.GetAllRivalData();
                    if (all != null)
                        candidates.AddRange(all.Where(r => r != null && !string.IsNullOrEmpty(r.id) && !RivalsHelper.IsRivalDefeated(r.id)));
                }
                catch { }
            }

            if (candidates.Count == 0)
                return null;

            // Balance ownership across rivals so different rivals own different farms/ranches
            var agriCountByRival = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var reg in game.BuildingRegistrations)
            {
                if (reg == null || string.IsNullOrEmpty(reg.businessOwnerRivalId))
                    continue;
                if (GameBusinessTypeRegistrar.TryMapBusinessTypeToKind(reg.businessTypeName, out _))
                {
                    agriCountByRival[reg.businessOwnerRivalId] =
                        agriCountByRival.TryGetValue(reg.businessOwnerRivalId, out var c) ? c + 1 : 1;
                }
            }

            return candidates
                .OrderBy(r => agriCountByRival.TryGetValue(r.id, out var c) ? c : 0)
                .ThenBy(r => r.ownedBusinesses?.Count ?? 0)
                .FirstOrDefault();
        }

        private static bool EnsureRivalFarmEmployees(BuildingRegistration reg, CompetitorCompanyData comp)
        {
            if (reg == null || !reg.HasValidAddress)
                return false;

            try
            {
                reg.aiEmployees ??= new List<AiBusinessEmployeeData>();
                var skillRotation = GetRivalFarmSkillRotation(comp.BusinessType);
                int desiredStaff = Math.Max(4, Math.Min(8, comp.EquipmentUnits > 0 ? comp.EquipmentUnits : 5));
                bool changed = false;

                // Repair any existing non-cleaning employees that have non-farm skills (e.g. factoryworker/lawyer)
                int farmStaffCount = 0;
                for (int i = 0; i < reg.aiEmployees.Count; i++)
                {
                    var emp = reg.aiEmployees[i];
                    if (emp == null)
                        continue;

                    if (string.Equals(emp.primarySkillName, "ba:skill_cleaning", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (string.IsNullOrWhiteSpace(emp.primarySkillName) ||
                        !emp.primarySkillName.StartsWith("agrifarm:skill_", StringComparison.OrdinalIgnoreCase))
                    {
                        emp.primarySkillName = skillRotation[farmStaffCount % skillRotation.Length];
                        changed = true;
                    }
                    farmStaffCount++;
                }

                // Populate missing farm staff (native GenerateAiBusinessEmployees returns 0 without a BusinessLayoutSet)
                while (farmStaffCount < desiredStaff)
                {
                    string skillId = skillRotation[farmStaffCount % skillRotation.Length];
                    string empId = $"agrifarm_ai_{comp.CompanyId}_{Guid.NewGuid().ToString("N").Substring(0, 12)}";
                    var aiEmp = new AiBusinessEmployeeData(empId, skillId, reg.Address, false);
                    reg.aiEmployees.Add(aiEmp);
                    farmStaffCount++;
                    changed = true;
                }

                if (changed)
                    ModLogger.Info($"Updated Rival Farm AI employees at '{comp.CompanyName}' ({farmStaffCount} farm staff).");

                return changed;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"EnsureRivalFarmEmployees error for '{comp.CompanyName}': {ex.Message}");
                return false;
            }
        }

        private static string[] GetRivalFarmSkillRotation(FarmBusinessKind kind)
        {
            return kind switch
            {
                FarmBusinessKind.HydroponicFarm or FarmBusinessKind.GreenhouseFarm => new[]
                {
                    GameSkillRegistrar.SkillGreenhouseTech,
                    GameSkillRegistrar.SkillFarmWorker,
                    GameSkillRegistrar.SkillGreenhouseTech,
                    GameSkillRegistrar.SkillPackagingWorker,
                    GameSkillRegistrar.SkillWarehouseWorker
                },
                FarmBusinessKind.Orchard => new[]
                {
                    GameSkillRegistrar.SkillOrchardWorker,
                    GameSkillRegistrar.SkillFarmWorker,
                    GameSkillRegistrar.SkillOrchardWorker,
                    GameSkillRegistrar.SkillPackagingWorker,
                    GameSkillRegistrar.SkillWarehouseWorker
                },
                FarmBusinessKind.PoultryFarm or FarmBusinessKind.DairyFarm or FarmBusinessKind.LivestockFarm => new[]
                {
                    GameSkillRegistrar.SkillLivestockWorker,
                    GameSkillRegistrar.SkillFarmWorker,
                    GameSkillRegistrar.SkillLivestockWorker,
                    GameSkillRegistrar.SkillPackagingWorker,
                    GameSkillRegistrar.SkillWarehouseWorker
                },
                FarmBusinessKind.ProcessingFacility => new[]
                {
                    GameSkillRegistrar.SkillProductionOperator,
                    GameSkillRegistrar.SkillPackagingWorker,
                    GameSkillRegistrar.SkillProductionOperator,
                    GameSkillRegistrar.SkillWarehouseWorker,
                    GameSkillRegistrar.SkillFarmWorker
                },
                _ => new[]
                {
                    GameSkillRegistrar.SkillFarmWorker,
                    GameSkillRegistrar.SkillGreenhouseTech,
                    GameSkillRegistrar.SkillLivestockWorker,
                    GameSkillRegistrar.SkillPackagingWorker,
                    GameSkillRegistrar.SkillWarehouseWorker
                }
            };
        }

        private static void ConfigureRivalSchedule(BuildingRegistration reg)
        {
            try
            {
                reg.ResetScheduleDays();
                if (reg.scheduleDays == null)
                    return;

                foreach (var day in reg.scheduleDays)
                {
                    if (day == null) continue;
                    day.isOpen = true;
                    day.openingHourSlots = new List<OpeningHourSlot> { new OpeningHourSlot(6, 22) };
                }
            }
            catch { }
        }

        private static int PopulateFacilityEquipment(BuildingRegistration reg, CompetitorCompanyData comp)
        {
            var plan = BuildEquipmentPlan(comp.BusinessType, comp.EquipmentUnits);
            int existingCount = reg.itemInstances?.Count ?? 0;
            int added = 0;

            // Compact 4-column interior grid safe for small & large warehouses (tight spacing forms connected lines)
            const int cols = 4;
            const float spacingX = 2.0f;
            const float spacingZ = 1.9f;
            const float startX = -3.0f;
            const float startZ = 1.8f;

            for (int i = existingCount; i < plan.Count && i < MaxPlacedItemsPerRivalFacility; i++)
            {
                string eqId = plan[i];
                string itemName = GameEquipmentRegistrar.ResolvePlacementItemName(eqId);

                // Verify the item is registered in ItemsGetter before placing
                var def = ItemsGetter.GetByName(itemName, suppressError: true);
                if (def == null && string.Equals(itemName, "ba:itemname_palletshelf", StringComparison.OrdinalIgnoreCase))
                {
                    itemName = "ba:itemname_storageshelf";
                    def = ItemsGetter.GetByName(itemName, suppressError: true);
                }
                if (def == null)
                    continue;

                int col = i % cols;
                int row = i / cols;
                float x = startX + (col * spacingX);
                float z = startZ + (row * spacingZ);

                var inst = new ItemInstance(itemName)
                {
                    id = $"agrifarm_rival_{comp.CompanyId}_{i}_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                    streetName = reg.StreetName,
                    streetNumber = reg.StreetNumber,
                    position = new SerializableVector3(x, 0f, z),
                    yRotation = (row % 2 == 0) ? 0f : 180f
                };

                try
                {
                    reg.AddItemInstanceToBuilding(inst);
                    added++;
                }
                catch (Exception ex)
                {
                    if (ModLogger.ShowDebugLogs)
                        ModLogger.Warn($"Failed to add rival equipment '{itemName}': {ex.Message}");
                }
            }

            return added;
        }

        private static List<string> BuildEquipmentPlan(FarmBusinessKind kind, int targetPrimaryUnits)
        {
            var list = new List<string>();
            int primaryCount = Math.Max(2, Math.Min(10, targetPrimaryUnits));

            switch (kind)
            {
                case FarmBusinessKind.HydroponicFarm:
                    for (int i = 0; i < primaryCount; i++)
                        list.Add(i % 2 == 0 ? "hydroponic_rack" : "vertical_rack");
                    list.Add("water_tank");
                    list.Add("nutrient_tank");
                    list.Add("led_grow_light");
                    list.Add("farm_storage_rack");
                    break;

                case FarmBusinessKind.GreenhouseFarm:
                    for (int i = 0; i < primaryCount; i++)
                        list.Add("hydroponic_rack");
                    list.Add("irrigation_system");
                    list.Add("nutrient_tank");
                    list.Add("climate_control");
                    list.Add("water_tank");
                    list.Add("farm_storage_rack");
                    break;

                case FarmBusinessKind.Orchard:
                    for (int i = 0; i < primaryCount; i++)
                        list.Add("orchard_planter");
                    list.Add("irrigation_system");
                    list.Add("fertilizer_mixer");
                    list.Add("water_tank");
                    list.Add("farm_storage_rack");
                    break;

                case FarmBusinessKind.PoultryFarm:
                    for (int i = 0; i < primaryCount; i++)
                        list.Add("chicken_pen");
                    list.Add("feed_trough");
                    list.Add("water_trough");
                    list.Add("ventilation_unit");
                    list.Add("farm_storage_rack");
                    break;

                case FarmBusinessKind.DairyFarm:
                    for (int i = 0; i < primaryCount; i++)
                        list.Add("dairy_cow_pen");
                    list.Add("milking_machine");
                    list.Add("feed_trough");
                    list.Add("water_trough");
                    list.Add("farm_cold_storage");
                    break;

                case FarmBusinessKind.LivestockFarm:
                    for (int i = 0; i < primaryCount; i++)
                        list.Add(i % 2 == 0 ? "livestock_pen" : "pig_pen");
                    list.Add("feed_trough");
                    list.Add("water_trough");
                    list.Add("butchery_station");
                    list.Add("ventilation_unit");
                    list.Add("compost_bin");
                    list.Add("farm_cold_storage");
                    break;

                case FarmBusinessKind.ProcessingFacility:
                    list.Add("vegetable_washer");
                    list.Add("conveyor_belt");
                    list.Add("washing_sorting_station");
                    list.Add("bagging_machine");
                    list.Add("pasteurizer_machine");
                    list.Add("bottle_filler");
                    for (int i = list.Count; i < primaryCount; i++)
                    {
                        list.Add((i % 3) switch
                        {
                            0 => "cheese_vat",
                            1 => "juicer_machine",
                            _ => "packaging_machine"
                        });
                    }
                    list.Add("farm_cold_storage");
                    list.Add("farm_storage_rack");
                    break;

                default:
                    for (int i = 0; i < primaryCount; i++)
                        list.Add("farm_storage_rack");
                    list.Add("farm_cold_storage");
                    break;
            }

            return list;
        }
    }
}
