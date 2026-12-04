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
    /// Registers all 8 Agriculture & Farming Business Types on ba:buildingtype_warehouse
    /// with isolated agrifarm:businesstype_* IDs so they never collide with Vanilla or RLO.
    /// </summary>
    public sealed class GameBusinessTypeRegistrar
    {
        public const string HydroponicFarmType = "agrifarm:businesstype_hydroponicfarm";
        public const string GreenhouseFarmType = "agrifarm:businesstype_greenhousefarm";
        public const string OrchardType = "agrifarm:businesstype_orchard";
        public const string PoultryFarmType = "agrifarm:businesstype_poultryfarm";
        public const string DairyFarmType = "agrifarm:businesstype_dairyfarm";
        public const string LivestockFarmType = "agrifarm:businesstype_livestockfarm";
        public const string ProcessingFacilityType = "agrifarm:businesstype_processingfacility";
        public const string DistributionWarehouseType = "agrifarm:businesstype_distributionwarehouse";

        private static readonly (string TypeName, FarmBusinessKind Kind, Color MapColor, string[] Aliases, string[] PrimarySkills)[] FarmBusinessSpecs =
        {
            (HydroponicFarmType, FarmBusinessKind.HydroponicFarm, new Color(0.18f, 0.78f, 0.42f, 1f),
                new[] { "Hydroponic Farm", "Hydroponics", "Indoor Farm" },
                new[] { GameSkillRegistrar.SkillGreenhouseTech, GameSkillRegistrar.SkillFarmWorker }),
            (GreenhouseFarmType, FarmBusinessKind.GreenhouseFarm, new Color(0.28f, 0.82f, 0.36f, 1f),
                new[] { "Greenhouse Farm", "Greenhouse" },
                new[] { GameSkillRegistrar.SkillGreenhouseTech, GameSkillRegistrar.SkillFarmWorker }),
            (OrchardType, FarmBusinessKind.Orchard, new Color(0.45f, 0.76f, 0.24f, 1f),
                new[] { "Orchard", "Fruit Orchard" },
                new[] { GameSkillRegistrar.SkillOrchardWorker, GameSkillRegistrar.SkillFarmWorker }),
            (PoultryFarmType, FarmBusinessKind.PoultryFarm, new Color(0.92f, 0.72f, 0.26f, 1f),
                new[] { "Poultry Farm", "Chicken Farm", "Egg Farm" },
                new[] { GameSkillRegistrar.SkillLivestockWorker, GameSkillRegistrar.SkillFarmWorker }),
            (DairyFarmType, FarmBusinessKind.DairyFarm, new Color(0.84f, 0.90f, 0.96f, 1f),
                new[] { "Dairy Farm", "Milk Farm" },
                new[] { GameSkillRegistrar.SkillLivestockWorker, GameSkillRegistrar.SkillProductionOperator }),
            (LivestockFarmType, FarmBusinessKind.LivestockFarm, new Color(0.76f, 0.48f, 0.28f, 1f),
                new[] { "Livestock Farm", "Ranch", "Barn" },
                new[] { GameSkillRegistrar.SkillLivestockWorker, GameSkillRegistrar.SkillFarmWorker }),
            (ProcessingFacilityType, FarmBusinessKind.ProcessingFacility, new Color(0.30f, 0.62f, 0.86f, 1f),
                new[] { "Processing Facility", "Food Processing", "Farm Processing" },
                new[] { GameSkillRegistrar.SkillProductionOperator, GameSkillRegistrar.SkillPackagingWorker }),
            (DistributionWarehouseType, FarmBusinessKind.DistributionWarehouse, new Color(0.54f, 0.60f, 0.68f, 1f),
                new[] { "Farm Distribution Warehouse", "Agri Warehouse" },
                new[] { GameSkillRegistrar.SkillWarehouseWorker, GameSkillRegistrar.SkillPackagingWorker })
        };

        private readonly GameSkillRegistrar _skillRegistrar = new();
        private readonly List<BusinessType> _registeredTypes = new();
        private string? _templateSkillName;

        public static bool TryMapBusinessTypeToKind(string? businessTypeName, out FarmBusinessKind kind)
        {
            if (!string.IsNullOrWhiteSpace(businessTypeName))
            {
                foreach (var spec in FarmBusinessSpecs)
                {
                    if (string.Equals(spec.TypeName, businessTypeName, StringComparison.OrdinalIgnoreCase))
                    {
                        kind = spec.Kind;
                        return true;
                    }
                }
            }

            kind = FarmBusinessKind.HydroponicFarm;
            return false;
        }

        public bool TryRegisterAll(FarmConfigDatabase? config = null)
        {
            if (_registeredTypes.Count == FarmBusinessSpecs.Length)
            {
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
                bool skillsOk = _skillRegistrar.TryRegisterSkills(_templateSkillName);
                var sprite = FarmIconGenerator.GetOrCreateFarmSprite();

                int registeredNow = 0;
                foreach (var spec in FarmBusinessSpecs)
                {
                    var existing = BusinessTypeHelper.GetData(spec.TypeName);
                    if (existing != null)
                    {
                        if (!_registeredTypes.Contains(existing))
                            _registeredTypes.Add(existing);
                        continue;
                    }

                    var bt = UnityEngine.Object.Instantiate(template);
                    bt.name = spec.Kind.ToString();
                    bt.businessTypeName = spec.TypeName;
                    bt.suitableBuildingType = "ba:buildingtype_warehouse";
                    bt.spawnCustomers = false;
                    bt.hasEntranceFee = false;
                    bt.courseRequired = DiplomaName.Undefined;
                    bt.businessProducts = Array.Empty<BusinessProduct>();
                    bt.productSources = Array.Empty<string>();
                    bt.aliases = spec.Aliases;
                    bt.cityMapFilterColor = spec.MapColor;
                    if (sprite != null)
                        bt.icon = sprite;

                    if (skillsOk)
                        bt.employeePrimarySkills = spec.PrimarySkills;

                    if (ModdingAPI.RegisterModBusinessType(bt))
                    {
                        _registeredTypes.Add(bt);
                        registeredNow++;
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(bt);
                        ModLogger.Warn($"ModdingAPI.RegisterModBusinessType returned false for '{spec.TypeName}'.");
                    }
                }

                ApplyLogisticsProducts(config);

                if (registeredNow > 0)
                    ModLogger.Info($"Registered {registeredNow} Agriculture BusinessType(s) on ba:buildingtype_warehouse.");

                return _registeredTypes.Count > 0;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to register Agriculture BusinessTypes", ex);
                return false;
            }
        }

        public void EnsureRecruitmentPatched()
        {
            _skillRegistrar.TryRegisterSkills(_templateSkillName);
            _skillRegistrar.PatchRecruitmentAgencies();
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
