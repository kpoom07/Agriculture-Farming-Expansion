#nullable enable
using System.Collections.Generic;
using Newtonsoft.Json;

namespace AgricultureExpansion.Models
{
    public sealed class CropDefinition
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("displayName")] public string DisplayName { get; set; } = string.Empty;
        [JsonProperty("category")] public string Category { get; set; } = "Vegetable";
        [JsonProperty("isPerennial")] public bool IsPerennial { get; set; }
        [JsonProperty("seedItemId")] public string SeedItemId { get; set; } = string.Empty;
        [JsonProperty("outputItemId")] public string OutputItemId { get; set; } = string.Empty;
        [JsonProperty("seedCost")] public int SeedCost { get; set; } = 1;
        [JsonProperty("growthHours")] public int GrowthHours { get; set; } = 72;
        [JsonProperty("regrowHours")] public int RegrowHours { get; set; }
        [JsonProperty("waterPerDay")] public int WaterPerDay { get; set; } = 2;
        [JsonProperty("nutrientPerDay")] public int NutrientPerDay { get; set; } = 1;
        [JsonProperty("electricityPerDay")] public float ElectricityPerDay { get; set; } = 4f;
        [JsonProperty("baseYield")] public int BaseYield { get; set; } = 10;
        [JsonProperty("wastePerHarvest")] public int WastePerHarvest { get; set; } = 1;
        [JsonProperty("wholesalePrice")] public float WholesalePrice { get; set; } = 5f;
        [JsonProperty("retailPrice")] public float RetailPrice { get; set; } = 12f;
        [JsonProperty("supportedSystems")] public List<string> SupportedSystems { get; set; } = new();
        [JsonProperty("optimalTempC")] public float OptimalTempC { get; set; } = 22f;
        [JsonProperty("optimalHumidityPct")] public float OptimalHumidityPct { get; set; } = 65f;
        [JsonProperty("pestSusceptibility")] public float PestSusceptibility { get; set; } = 1f;
    }

    public sealed class AnimalDefinition
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("displayName")] public string DisplayName { get; set; } = string.Empty;
        [JsonProperty("category")] public string Category { get; set; } = "Livestock";
        [JsonProperty("purchaseCost")] public float PurchaseCost { get; set; } = 100f;
        [JsonProperty("dailyMaintenanceCost")] public float DailyMaintenanceCost { get; set; } = 5f;
        [JsonProperty("feedItemIds")] public List<string> FeedItemIds { get; set; } = new();
        [JsonProperty("feedPerDay")] public int FeedPerDay { get; set; } = 1;
        [JsonProperty("waterPerDay")] public int WaterPerDay { get; set; } = 1;
        [JsonProperty("spaceRequired")] public int SpaceRequired { get; set; } = 1;
        [JsonProperty("supportedPenIds")] public List<string> SupportedPenIds { get; set; } = new();
        [JsonProperty("productionIntervalHours")] public int ProductionIntervalHours { get; set; } = 24;
        [JsonProperty("outputItemId")] public string OutputItemId { get; set; } = string.Empty;
        [JsonProperty("outputQuantity")] public int OutputQuantity { get; set; } = 1;
        [JsonProperty("byproductItemId")] public string ByproductItemId { get; set; } = string.Empty;
        [JsonProperty("byproductQuantity")] public int ByproductQuantity { get; set; } = 1;
        [JsonProperty("isMeatAnimal")] public bool IsMeatAnimal { get; set; }
        [JsonProperty("maturityDays")] public int MaturityDays { get; set; } = 2;
        [JsonProperty("maxAgeDays")] public int MaxAgeDays { get; set; } = 120;
    }

    public sealed class RecipeIngredient
    {
        [JsonProperty("itemId")] public string ItemId { get; set; } = string.Empty;
        [JsonProperty("quantity")] public int Quantity { get; set; } = 1;
        [JsonProperty("alternativeItemIds")] public List<string>? AlternativeItemIds { get; set; }

        public bool MatchesItem(string? candidateItemId)
        {
            if (string.IsNullOrWhiteSpace(candidateItemId))
                return false;
            if (string.Equals(ItemId, candidateItemId, System.StringComparison.OrdinalIgnoreCase))
                return true;
            if (AlternativeItemIds != null)
            {
                for (int i = 0; i < AlternativeItemIds.Count; i++)
                {
                    if (string.Equals(AlternativeItemIds[i], candidateItemId, System.StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        public IEnumerable<string> GetAllAcceptedItemIds()
        {
            if (!string.IsNullOrWhiteSpace(ItemId))
                yield return ItemId;
            if (AlternativeItemIds != null)
            {
                for (int i = 0; i < AlternativeItemIds.Count; i++)
                {
                    var alt = AlternativeItemIds[i];
                    if (!string.IsNullOrWhiteSpace(alt) &&
                        !string.Equals(alt, ItemId, System.StringComparison.OrdinalIgnoreCase))
                    {
                        yield return alt;
                    }
                }
            }
        }
    }

    public sealed class RecipeDefinition
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("displayName")] public string DisplayName { get; set; } = string.Empty;
        [JsonProperty("machineId")] public string MachineId { get; set; } = string.Empty;
        [JsonProperty("compatibleMachineIds")] public List<string> CompatibleMachineIds { get; set; } = new();
        [JsonProperty("tier")] public string Tier { get; set; } = "Finished";
        [JsonProperty("processingHours")] public int ProcessingHours { get; set; } = 2;
        [JsonProperty("electricityCost")] public float ElectricityCost { get; set; } = 10f;
        [JsonProperty("inputs")] public List<RecipeIngredient> Inputs { get; set; } = new();
        [JsonProperty("outputItemId")] public string OutputItemId { get; set; } = string.Empty;
        [JsonProperty("outputQuantity")] public int OutputQuantity { get; set; } = 1;
        [JsonProperty("byproductItemId")] public string ByproductItemId { get; set; } = string.Empty;
        [JsonProperty("byproductQuantity")] public int ByproductQuantity { get; set; }
    }

    public sealed class EquipmentDefinition
    {
        [JsonProperty("equipmentId")] public string EquipmentId { get; set; } = string.Empty;
        [JsonProperty("displayName")] public string DisplayName { get; set; } = string.Empty;
        [JsonProperty("category")] public string Category { get; set; } = "Hydroponics";
        [JsonProperty("stationKind")] public string StationKind { get; set; } = "CropStation";
        [JsonProperty("systemMode")] public string SystemMode { get; set; } = "NFT";
        [JsonProperty("purchasePrice")] public float PurchasePrice { get; set; } = 1000f;
        [JsonProperty("dailyMaintenance")] public float DailyMaintenance { get; set; } = 10f;
        [JsonProperty("electricityPerDay")] public float ElectricityPerDay { get; set; } = 10f;
        [JsonProperty("capacity")] public int Capacity { get; set; } = 1;
        [JsonProperty("speedMultiplier")] public float SpeedMultiplier { get; set; } = 1f;
        [JsonProperty("qualityBonus")] public float QualityBonus { get; set; }
        [JsonProperty("isStorageShelf")] public bool IsStorageShelf { get; set; }
        [JsonProperty("nativeItemName")] public string NativeItemName { get; set; } = string.Empty;
        [JsonProperty("specCode")] public string SpecCode { get; set; } = string.Empty;
        [JsonProperty("footprintWidth")] public float FootprintWidth { get; set; } = 1.6f;
        [JsonProperty("footprintDepth")] public float FootprintDepth { get; set; } = 0.9f;
        [JsonProperty("hasBeltIn")] public bool HasBeltIn { get; set; }
        [JsonProperty("hasBeltOut")] public bool HasBeltOut { get; set; }
        [JsonProperty("hasPipeIn")] public bool HasPipeIn { get; set; }
        [JsonProperty("hasPipeOut")] public bool HasPipeOut { get; set; }
    }

    public sealed class BalanceConfig
    {
        [JsonProperty("schemaVersion")] public int SchemaVersion { get; set; } = 1;
        [JsonProperty("baseQualityScore")] public float BaseQualityScore { get; set; } = 52f;
        [JsonProperty("goodQualityThreshold")] public float GoodQualityThreshold { get; set; } = 68f;
        [JsonProperty("premiumQualityThreshold")] public float PremiumQualityThreshold { get; set; } = 85f;
        [JsonProperty("poorQualityThreshold")] public float PoorQualityThreshold { get; set; } = 38f;
        [JsonProperty("qualityPriceMultipliers")] public Dictionary<string, float> QualityPriceMultipliers { get; set; } = new()
        {
            ["Poor"] = 0.65f,
            ["Normal"] = 1.00f,
            ["Good"] = 1.22f,
            ["Premium"] = 1.48f
        };
        [JsonProperty("equipmentDailyWearPerHour")] public float EquipmentDailyWearPerHour { get; set; } = 0.14f;
        [JsonProperty("repairCostRatio")] public float RepairCostRatio { get; set; } = 0.15f;
        [JsonProperty("breakdownConditionThreshold")] public float BreakdownConditionThreshold { get; set; } = 15f;
        [JsonProperty("basePestRiskPerDay")] public float BasePestRiskPerDay { get; set; } = 2.5f;
        [JsonProperty("pestOutbreakThreshold")] public float PestOutbreakThreshold { get; set; } = 55f;
        [JsonProperty("pestTreatmentSprayCost")] public int PestTreatmentSprayCost { get; set; } = 1;
        [JsonProperty("cleaningRestoreAmount")] public float CleaningRestoreAmount { get; set; } = 45f;
        [JsonProperty("manureDirtyPenaltyPerUnit")] public float ManureDirtyPenaltyPerUnit { get; set; } = 0.8f;
        [JsonProperty("electricityPricePerUnit")] public float ElectricityPricePerUnit { get; set; } = 1.25f;
        [JsonProperty("waterFallbackUnitCost")] public float WaterFallbackUnitCost { get; set; } = 3.5f;
        [JsonProperty("maxStationsPerWorkerFullEfficiency")] public int MaxStationsPerWorkerFullEfficiency { get; set; } = 4;
        [JsonProperty("unworkedPenaltyMultiplier")] public float UnworkedPenaltyMultiplier { get; set; } = 0f;
        [JsonProperty("coldStorageSpoilageReduction")] public float ColdStorageSpoilageReduction { get; set; } = 0.70f;
        [JsonProperty("baseDailySpoilageRate")] public float BaseDailySpoilageRate { get; set; } = 0.04f;

        // Processing machine global tuning
        [JsonProperty("processingSpeedMultiplier")] public float ProcessingSpeedMultiplier { get; set; } = 1.0f;
        [JsonProperty("processingOutputMultiplier")] public float ProcessingOutputMultiplier { get; set; } = 1.0f;

        // Machine-operator skill scaling (linear between 0% and 100% average operator skill)
        [JsonProperty("operatorSkillSpeedAtZero")] public float OperatorSkillSpeedAtZero { get; set; } = 0.8f;
        [JsonProperty("operatorSkillSpeedAtMax")] public float OperatorSkillSpeedAtMax { get; set; } = 3.0f;
        [JsonProperty("operatorSkillOutputAtZero")] public float OperatorSkillOutputAtZero { get; set; } = 1.0f;
        [JsonProperty("operatorSkillOutputAtMax")] public float OperatorSkillOutputAtMax { get; set; } = 3.0f;
    }

    public sealed class FarmConfigDatabase
    {
        public List<CropDefinition> Crops { get; set; } = new();
        public List<AnimalDefinition> Animals { get; set; } = new();
        public List<RecipeDefinition> Recipes { get; set; } = new();
        public List<EquipmentDefinition> Equipment { get; set; } = new();
        public BalanceConfig Balance { get; set; } = new();
        public CompetitorConfig CompetitorSettings { get; set; } = new();
        public EducationConfig EducationSettings { get; set; } = new();
        public List<AgriCourseDefinition> Courses { get; set; } = new();
        public List<AgriDegreeDefinition> Degrees { get; set; } = new();

        public CropDefinition? GetCrop(string? id)
            => string.IsNullOrWhiteSpace(id) ? null : Crops.Find(c => string.Equals(c.Id, id, System.StringComparison.OrdinalIgnoreCase));

        public AnimalDefinition? GetAnimal(string? id)
            => string.IsNullOrWhiteSpace(id) ? null : Animals.Find(a => string.Equals(a.Id, id, System.StringComparison.OrdinalIgnoreCase));

        public RecipeDefinition? GetRecipe(string? id)
            => string.IsNullOrWhiteSpace(id) ? null : Recipes.Find(r => string.Equals(r.Id, id, System.StringComparison.OrdinalIgnoreCase));

        public EquipmentDefinition? GetEquipment(string? id)
            => string.IsNullOrWhiteSpace(id) ? null : Equipment.Find(e => string.Equals(e.EquipmentId, id, System.StringComparison.OrdinalIgnoreCase));

        public AgriCourseDefinition? GetCourse(string? id)
            => string.IsNullOrWhiteSpace(id) ? null : Courses.Find(c => string.Equals(c.CourseId, id, System.StringComparison.OrdinalIgnoreCase));

        public AgriDegreeDefinition? GetDegree(string? id)
            => string.IsNullOrWhiteSpace(id) ? null : Degrees.Find(d => string.Equals(d.DegreeId, id, System.StringComparison.OrdinalIgnoreCase));
    }
}
