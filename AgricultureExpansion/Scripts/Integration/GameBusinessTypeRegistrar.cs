#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using BAModAPI;
using Helpers;
using UnityEngine;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Registers the unified Agriculture & Farming Business Type ("Farm & Livestock")
    /// on ba:buildingtype_warehouse with an isolated agrifarm:businesstype_* ID so it never
    /// collides with Vanilla or RLO, while maintaining backward compatibility and migration
    /// for legacy agrifarm:businesstype_* IDs from older saves.
    /// </summary>
    public sealed class GameBusinessTypeRegistrar
    {
        public const string FarmAndLivestockType = "agrifarm:businesstype_farm_livestock";

        // Legacy business type IDs kept for save-file recognition and automatic migration.
        public const string HydroponicFarmType = "agrifarm:businesstype_hydroponicfarm";
        public const string GreenhouseFarmType = "agrifarm:businesstype_greenhousefarm";
        public const string OrchardType = "agrifarm:businesstype_orchard";
        public const string PoultryFarmType = "agrifarm:businesstype_poultryfarm";
        public const string DairyFarmType = "agrifarm:businesstype_dairyfarm";
        public const string LivestockFarmType = "agrifarm:businesstype_livestockfarm";
        public const string ProcessingFacilityType = "agrifarm:businesstype_processingfacility";
        public const string DistributionWarehouseType = "agrifarm:businesstype_distributionwarehouse";

        private static readonly (string TypeName, FarmBusinessKind Kind)[] LegacyBusinessTypeMap =
        {
            (HydroponicFarmType, FarmBusinessKind.HydroponicFarm),
            (GreenhouseFarmType, FarmBusinessKind.GreenhouseFarm),
            (OrchardType, FarmBusinessKind.Orchard),
            (PoultryFarmType, FarmBusinessKind.PoultryFarm),
            (DairyFarmType, FarmBusinessKind.DairyFarm),
            (LivestockFarmType, FarmBusinessKind.LivestockFarm),
            (ProcessingFacilityType, FarmBusinessKind.ProcessingFacility),
            (DistributionWarehouseType, FarmBusinessKind.DistributionWarehouse)
        };

        private static readonly string[] UnifiedAliases =
        {
            "Farm & Livestock", "Farm and Livestock", "Farm", "Livestock", "Agriculture",
            "Hydroponic Farm", "Hydroponics", "Greenhouse Farm", "Orchard",
            "Poultry Farm", "Dairy Farm", "Ranch", "Food Processing"
        };

        private static readonly Color UnifiedMapColor = new Color(0.28f, 0.78f, 0.36f, 1f);

        private readonly GameSkillRegistrar _skillRegistrar = new();
        private readonly List<BusinessType> _registeredTypes = new();
        private string? _templateSkillName;

        public static bool IsLegacyBusinessTypeName(string? businessTypeName)
        {
            if (string.IsNullOrWhiteSpace(businessTypeName))
                return false;

            foreach (var entry in LegacyBusinessTypeMap)
            {
                if (string.Equals(entry.TypeName, businessTypeName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public static bool TryMapBusinessTypeToKind(string? businessTypeName, out FarmBusinessKind kind)
        {
            if (!string.IsNullOrWhiteSpace(businessTypeName))
            {
                if (string.Equals(FarmAndLivestockType, businessTypeName, StringComparison.OrdinalIgnoreCase))
                {
                    kind = FarmBusinessKind.LivestockFarm;
                    return true;
                }

                foreach (var entry in LegacyBusinessTypeMap)
                {
                    if (string.Equals(entry.TypeName, businessTypeName, StringComparison.OrdinalIgnoreCase))
                    {
                        kind = entry.Kind;
                        return true;
                    }
                }
            }

            kind = FarmBusinessKind.LivestockFarm;
            return false;
        }

        public static string GetBusinessTypeName(FarmBusinessKind kind)
        {
            return FarmAndLivestockType;
        }

        public static string GetLocalizedDisplayName()
        {
            return ModLoc.Get(FarmAndLivestockType, "ฟาร์ม & ปศุสัตว์");
        }

        public bool TryRegisterAll(FarmConfigDatabase? config = null)
        {
            if (_registeredTypes.Count >= 1)
            {
                _skillRegistrar.TryRegisterSkills(_templateSkillName);
                ApplyPrimarySkillsToRegisteredTypes();
                ApplyLogisticsProducts(config);
                return true;
            }

            try
            {
                var template = BusinessTypeHelper.GetData("ba:businesstype_factory")
                               ?? BusinessTypeHelper.GetData("ba:businesstype_warehouse")
                               ?? BusinessTypeHelper.GetAllPlayerAvailableBusinesses("ba:buildingtype_warehouse")?.FirstOrDefault(b => b != null);

                if (template == null)
                {
                    ModLogger.Warn("Warehouse/Factory BusinessType template not ready yet; will retry on City Load.");
                    return false;
                }

                _templateSkillName = template.employeePrimarySkills?.FirstOrDefault();
                _skillRegistrar.TryRegisterSkills(_templateSkillName);
                var sprite = FarmIconGenerator.GetOrCreateFarmSprite();

                int registeredNow = 0;
                var existing = BusinessTypeHelper.GetData(FarmAndLivestockType);
                if (existing != null)
                {
                    if (!_registeredTypes.Contains(existing))
                        _registeredTypes.Add(existing);
                    existing.employeePrimarySkills = BuildAllowedPrimarySkills();
                }
                else
                {
                    var bt = UnityEngine.Object.Instantiate(template);
                    bt.name = "FarmAndLivestock";
                    bt.businessTypeName = FarmAndLivestockType;
                    bt.suitableBuildingType = "ba:buildingtype_warehouse";
                    bt.spawnCustomers = false;
                    bt.hasEntranceFee = false;
                    bt.courseRequired = DiplomaName.Undefined;
                    bt.businessProducts = Array.Empty<BusinessProduct>();
                    bt.productSources = Array.Empty<string>();
                    bt.aliases = UnifiedAliases;
                    bt.cityMapFilterColor = UnifiedMapColor;
                    if (sprite != null)
                        bt.icon = sprite;

                    bt.employeePrimarySkills = BuildAllowedPrimarySkills();

                    if (ModdingAPI.RegisterModBusinessType(bt))
                    {
                        _registeredTypes.Add(bt);
                        registeredNow++;
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(bt);
                        ModLogger.Warn($"ModdingAPI.RegisterModBusinessType returned false for '{FarmAndLivestockType}'.");
                    }
                }

                ApplyPrimarySkillsToRegisteredTypes();
                ApplyLogisticsProducts(config);

                if (registeredNow > 0)
                    ModLogger.Info($"Registered unified Agriculture BusinessType '{FarmAndLivestockType}' on ba:buildingtype_warehouse.");

                return _registeredTypes.Count > 0;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to register Agriculture BusinessType", ex);
                return false;
            }
        }

        /// <summary>
        /// Migrates any player or rival buildings in an existing save from the 8 legacy
        /// agrifarm:businesstype_* IDs to the unified Farm &amp; Livestock business type.
        /// </summary>
        public int MigrateLegacyBusinessTypes()
        {
            var game = SaveGameManager.Current;
            if (game?.BuildingRegistrations == null)
                return 0;

            int migrated = 0;
            try
            {
                foreach (var reg in game.BuildingRegistrations)
                {
                    if (reg == null || !IsLegacyBusinessTypeName(reg.businessTypeName))
                        continue;

                    reg.businessTypeName = FarmAndLivestockType;
                    try { reg.OnBusinessTypeChanged(); } catch { }
                    migrated++;
                }

                if (migrated > 0)
                {
                    try { SaveGameManager.MarkChange(); } catch { }
                    ModLogger.Info($"Migrated {migrated} legacy Agriculture building(s) to unified '{FarmAndLivestockType}'.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"MigrateLegacyBusinessTypes encountered an error: {ex.Message}");
            }

            return migrated;
        }

        public void EnsureRecruitmentPatched()
        {
            _skillRegistrar.TryRegisterSkills(_templateSkillName);
            ApplyPrimarySkillsToRegisteredTypes();
            _skillRegistrar.PatchRecruitmentAgencies();
        }

        private string[] BuildAllowedPrimarySkills()
        {
            var allowedSkills = new List<string>(GameSkillRegistrar.AllFarmSkillIds);
            if (!string.IsNullOrWhiteSpace(_templateSkillName))
                allowedSkills.Add(_templateSkillName!);
            allowedSkills.Add("ba:skill_factoryworker");

            // Include native Warehouse driver/worker skills so delivery drivers can be assigned to Farm buildings
            try
            {
                var warehouseBt = BusinessTypeHelper.GetData("ba:businesstype_warehouse");
                if (warehouseBt?.employeePrimarySkills != null)
                {
                    foreach (var s in warehouseBt.employeePrimarySkills)
                    {
                        if (!string.IsNullOrWhiteSpace(s))
                            allowedSkills.Add(s);
                    }
                }
            }
            catch { }

            allowedSkills.AddRange(RLOHiringBridge.RLOInGameProfessionalSkills);
            return allowedSkills
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private void ApplyPrimarySkillsToRegisteredTypes()
        {
            var allowed = BuildAllowedPrimarySkills();
            foreach (var bt in _registeredTypes)
            {
                if (bt != null)
                    bt.employeePrimarySkills = allowed;
            }

            try
            {
                var live = BusinessTypeHelper.GetData(FarmAndLivestockType);
                if (live != null)
                    live.employeePrimarySkills = allowed;
            }
            catch { }
        }

        public void ApplyLogisticsProducts(FarmConfigDatabase? config)
        {
            if (config == null || _registeredTypes.Count == 0)
                return;

            var allItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ba:itemname_water",
                "agrifarm:itemname_nutrientsolution",
                "agrifarm:itemname_fertilizer",
                "agrifarm:itemname_poultryfeed",
                "agrifarm:itemname_livestockfeed",
                "agrifarm:itemname_pigfeed",
                "agrifarm:itemname_pestcontrol",
                "agrifarm:itemname_emptybottle",
                "agrifarm:itemname_eggcartonempty",
                "agrifarm:itemname_manure",
                "agrifarm:itemname_compost"
            };

            foreach (var c in config.Crops)
            {
                if (!string.IsNullOrWhiteSpace(c.SeedItemId)) allItemIds.Add(c.SeedItemId);
                if (!string.IsNullOrWhiteSpace(c.OutputItemId)) allItemIds.Add(c.OutputItemId);
            }

            foreach (var a in config.Animals)
            {
                foreach (var f in a.FeedItemIds) allItemIds.Add(f);
                if (!string.IsNullOrWhiteSpace(a.OutputItemId)) allItemIds.Add(a.OutputItemId);
                if (!string.IsNullOrWhiteSpace(a.ByproductItemId)) allItemIds.Add(a.ByproductItemId);
            }

            foreach (var r in config.Recipes)
            {
                foreach (var inp in r.Inputs) allItemIds.Add(inp.ItemId);
                if (!string.IsNullOrWhiteSpace(r.OutputItemId)) allItemIds.Add(r.OutputItemId);
            }

            var bpArray = allItemIds.Select(id => new BusinessProduct { itemName = id, impact = 0f }).ToArray();
            foreach (var bt in _registeredTypes)
            {
                if (bt != null)
                    bt.businessProducts = bpArray;
            }
        }

        public void UnregisterAll()
        {
            _skillRegistrar.UnregisterAll();

            foreach (var bt in _registeredTypes)
            {
                if (bt == null) continue;
                try { ModdingAPI.UnregisterModBusinessType(bt); }
                catch { }
            }
            _registeredTypes.Clear();
        }
    }
}
