#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Utilities;
using BigAmbitions.Characters.Skills;
using BigAmbitions.Items;
using Buildings;
using Helpers;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Registers 7 dedicated agricultural skills into Big Ambitions' SkillHelper
    /// and RecruitmentAgencySettings without altering Vanilla or RLO hiring rules.
    /// </summary>
    public sealed class GameSkillRegistrar
    {
        public const string SkillFarmWorker = "agrifarm:skill_farm_worker";
        public const string SkillGreenhouseTech = "agrifarm:skill_greenhouse_tech";
        public const string SkillOrchardWorker = "agrifarm:skill_orchard_worker";
        public const string SkillLivestockWorker = "agrifarm:skill_livestock_worker";
        public const string SkillProductionOperator = "agrifarm:skill_production_operator";
        public const string SkillPackagingWorker = "agrifarm:skill_packaging_worker";
        public const string SkillWarehouseWorker = "agrifarm:skill_warehouse_worker";

        public static readonly (string SkillId, float BaseHourlyWage)[] AllFarmSkills =
        {
            (SkillFarmWorker, 22f),
            (SkillGreenhouseTech, 28f),
            (SkillOrchardWorker, 23f),
            (SkillLivestockWorker, 25f),
            (SkillProductionOperator, 27f),
            (SkillPackagingWorker, 21f),
            (SkillWarehouseWorker, 24f)
        };

        public static string[] AllFarmSkillIds => AllFarmSkills.Select(s => s.SkillId).ToArray();

        private static readonly FieldInfo? SkillsDictField =
            typeof(SkillHelper).GetField("Skills", BindingFlags.NonPublic | BindingFlags.Static);

        private readonly List<string> _registeredSkillIds = new();
        private readonly Dictionary<RecruitmentAgencySettings, string[]> _originalAgencySkills = new();
        private readonly Dictionary<Item, string[]> _originalItemSuitableSkills = new();
        private bool _recruitmentPatched;

        public bool TryRegisterSkills(string? templateSkillName = null)
        {
            try
            {
                if (SkillsDictField?.GetValue(null) is not Dictionary<string, SkillData> skillsDict || skillsDict.Count == 0)
                    return false;

                SkillData? template = null;
                if (!string.IsNullOrWhiteSpace(templateSkillName))
                    skillsDict.TryGetValue(templateSkillName!, out template);

                template ??= skillsDict.Values.FirstOrDefault(s => s != null);
                if (template == null)
                    return false;

                int added = 0;
                foreach (var (skillId, wage) in AllFarmSkills)
                {
                    if (skillsDict.ContainsKey(skillId))
                        continue;

                    var cloned = UnityEngine.Object.Instantiate(template);
                    cloned.name = skillId;
                    cloned.skillName = skillId;
                    cloned.baseHourlyWage = wage;
                    cloned.icon28 = FarmIconGenerator.GetOrCreateFarmSprite();
                    skillsDict[skillId] = cloned;
                    _registeredSkillIds.Add(skillId);
                    added++;
                }

                if (added > 0)
                    ModLogger.Info($"Registered {added} agricultural employee skills.");

                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to register agricultural skills", ex);
                return false;
            }
        }

        public void PatchRecruitmentAgencies()
        {
            if (_recruitmentPatched)
                return;

            try
            {
                if (BuildingHelper.SpecialServiceBuildings == null)
                    return;

                var skillIds = AllFarmSkillIds;
                int count = 0;
                foreach (var building in BuildingHelper.SpecialServiceBuildings.Values)
                {
                    if (building?.SpecialService?.settings is RecruitmentAgencySettings agency &&
                        agency.availableEmployeeSkills != null)
                    {
                        if (!_originalAgencySkills.ContainsKey(agency))
                            _originalAgencySkills[agency] = agency.availableEmployeeSkills.ToArray();

                        agency.availableEmployeeSkills = agency.availableEmployeeSkills
                            .Concat(skillIds)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray();
                        count++;
                    }
                }

                if (count > 0)
                    ModLogger.Info($"Added farm skills to {count} Recruitment Agency(s).");

                // Also allow farm workers to be assigned to vanilla factory workstations if placed.
                // Prepend farm skills before ba:skill_factoryworker so Farm business types match farm skills first.
                int patchedStations = 0;
                if (ItemsGetter.AllItems != null)
                {
                    foreach (var item in ItemsGetter.AllItems)
                    {
                        if (item == null || item.suitableSkills == null || item.suitableSkills.Length == 0)
                            continue;
                        if (item.itemName != null && item.itemName.StartsWith("agrifarm:", StringComparison.OrdinalIgnoreCase))
                            continue;

                        bool isFactoryStation = item.suitableSkills.Any(s =>
                            string.Equals(s, "ba:skill_factoryworker", StringComparison.OrdinalIgnoreCase));
                        if (!isFactoryStation)
                            continue;

                        if (!_originalItemSuitableSkills.ContainsKey(item))
                            _originalItemSuitableSkills[item] = item.suitableSkills.ToArray();

                        item.suitableSkills = skillIds
                            .Concat(item.suitableSkills)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray();
                        patchedStations++;
                    }

                    if (patchedStations > 0)
                        ModLogger.Info($"Added farm skills to {patchedStations} vanilla workstation(s).");
                }

                _recruitmentPatched = count > 0;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to patch Recruitment Agencies: {ex.Message}");
            }
        }

        public void UnregisterAll()
        {
            foreach (var kv in _originalAgencySkills)
            {
                if (kv.Key != null)
                    kv.Key.availableEmployeeSkills = kv.Value;
            }
            _originalAgencySkills.Clear();

            foreach (var kv in _originalItemSuitableSkills)
            {
                if (kv.Key != null)
                    kv.Key.suitableSkills = kv.Value;
            }
            _originalItemSuitableSkills.Clear();
            _recruitmentPatched = false;

            try
            {
                if (SkillsDictField?.GetValue(null) is Dictionary<string, SkillData> skillsDict)
                {
                    foreach (var id in _registeredSkillIds)
                        skillsDict.Remove(id);
                }
            }
            catch { }
            _registeredSkillIds.Clear();
        }
    }
}
