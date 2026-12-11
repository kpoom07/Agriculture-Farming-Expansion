#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Builds Stylized-Realistic procedural 3D prefabs following Big_Ambitions_Agriculture_3D_Asset_Pack_Spec.md
    /// and Big_Ambitions_Hydroponics_Vertical_Rack_3D_Asset_Spec.md:
    /// - Shared 14-material PBR library (metallic/smoothness/emissive presets cloned from native game shaders)
    /// - Standardized inline belt height (0.85m, width 0.75m) & sanitary/PVC pipe height (0.32m)
    /// - Built-in Couplers (BeltBridge_Out / PipeBridge_Out) that dynamically snap/bridge adjacent stations in-world
    /// - 3-color StackLight status towers, 10_WORKPOINTS (WP_*), and 11_INPUT_OUTPUT_ANCHORS (ANCHOR_*)
    /// - Storage shelves are NEVER custom-built here (100% Native Big Ambitions shelves/fridges are used directly).
    /// </summary>
    public static class FarmCustomModelBuilder
    {
        public const float StandardBeltHeight = 0.85f;
        public const float StandardBeltWidth = 0.74f;
        public const float StandardPipeHeight = 0.32f;

        private readonly struct MatSpec : IEquatable<MatSpec>
        {
            public readonly Color32 Color;
            public readonly byte MetallicByte;
            public readonly byte SmoothnessByte;
            public readonly byte EmissiveByte;

            public MatSpec(Color c, float metallic, float smoothness, float emissive = 0f)
            {
                Color = c;
                MetallicByte = (byte)Mathf.Clamp(Mathf.RoundToInt(metallic * 255f), 0, 255);
                SmoothnessByte = (byte)Mathf.Clamp(Mathf.RoundToInt(smoothness * 255f), 0, 255);
                EmissiveByte = (byte)Mathf.Clamp(Mathf.RoundToInt(emissive * 50f), 0, 255);
            }

            public bool Equals(MatSpec other) =>
                Color.r == other.Color.r && Color.g == other.Color.g &&
                Color.b == other.Color.b && Color.a == other.Color.a &&
                MetallicByte == other.MetallicByte &&
                SmoothnessByte == other.SmoothnessByte &&
                EmissiveByte == other.EmissiveByte;

            public override bool Equals(object? obj) => obj is MatSpec other && Equals(other);
            public override int GetHashCode() => (Color.r << 24) ^ (Color.g << 16) ^ (Color.b << 8) ^ MetallicByte ^ (SmoothnessByte << 4) ^ EmissiveByte;
        }

        // Master PBR Material Palette (Section 2.3 of Spec + Vibrant Stylized Realistic Accents)
        private static readonly MatSpec MatMetalDark = new(new Color(0.20f, 0.23f, 0.27f), 0.72f, 0.56f);
        private static readonly MatSpec MatMetalLight = new(new Color(0.80f, 0.83f, 0.87f), 0.52f, 0.62f);
        private static readonly MatSpec MatStainless = new(new Color(0.85f, 0.88f, 0.92f), 0.88f, 0.76f);
        private static readonly MatSpec MatGalvanized = new(new Color(0.68f, 0.72f, 0.76f), 0.76f, 0.50f);
        private static readonly MatSpec MatPlasticWhite = new(new Color(0.95f, 0.96f, 0.97f), 0.00f, 0.48f);
        private static readonly MatSpec MatPlasticDark = new(new Color(0.16f, 0.18f, 0.21f), 0.05f, 0.44f);
        private static readonly MatSpec MatHdpeBlue = new(new Color(0.14f, 0.50f, 0.88f), 0.04f, 0.62f);
        private static readonly MatSpec MatHdpeWhite = new(new Color(0.92f, 0.95f, 0.96f), 0.02f, 0.58f);
        private static readonly MatSpec MatHdpeYellow = new(new Color(0.95f, 0.78f, 0.16f), 0.04f, 0.58f);
        private static readonly MatSpec MatHdpeGreen = new(new Color(0.22f, 0.66f, 0.24f), 0.04f, 0.55f);
        private static readonly MatSpec MatPvcGrey = new(new Color(0.42f, 0.47f, 0.52f), 0.05f, 0.62f);
        private static readonly MatSpec MatWoodPine = new(new Color(0.76f, 0.56f, 0.32f), 0.00f, 0.34f);
        private static readonly MatSpec MatWoodDark = new(new Color(0.45f, 0.29f, 0.16f), 0.00f, 0.30f);
        private static readonly MatSpec MatCardboard = new(new Color(0.82f, 0.63f, 0.36f), 0.00f, 0.28f);
        private static readonly MatSpec MatRoofSlate = new(new Color(0.22f, 0.25f, 0.30f), 0.35f, 0.42f);
        private static readonly MatSpec MatRubberBelt = new(new Color(0.13f, 0.14f, 0.16f), 0.00f, 0.24f);
        private static readonly MatSpec MatPumpBlue = new(new Color(0.10f, 0.42f, 0.78f), 0.60f, 0.64f);
        private static readonly MatSpec MatHazardYellow = new(new Color(0.96f, 0.74f, 0.08f), 0.30f, 0.60f);
        private static readonly MatSpec MatLedGrow = new(new Color(0.94f, 0.72f, 1.00f), 0.05f, 0.88f, 1.6f);
        private static readonly MatSpec MatScreenDark = new(new Color(0.07f, 0.10f, 0.14f), 0.15f, 0.88f);
        private static readonly MatSpec MatScreenGlow = new(new Color(0.16f, 0.74f, 0.98f), 0.05f, 0.90f, 1.25f);
        private static readonly MatSpec MatCropGreen = new(new Color(0.24f, 0.72f, 0.22f), 0.00f, 0.36f);
        private static readonly MatSpec MatWaterClear = new(new Color(0.16f, 0.68f, 0.96f), 0.05f, 0.88f);
        private static readonly MatSpec MatGrainFeed = new(new Color(0.88f, 0.68f, 0.24f), 0.00f, 0.26f);
        private static readonly MatSpec MatGlassBottle = new(new Color(0.82f, 0.96f, 0.92f), 0.10f, 0.94f);

        // Barn & Livestock Colors
        private static readonly MatSpec MatBarnRed = new(new Color(0.72f, 0.20f, 0.16f), 0.05f, 0.42f);
        private static readonly MatSpec MatBarnWhite = new(new Color(0.96f, 0.96f, 0.97f), 0.02f, 0.50f);
        private static readonly MatSpec MatStrawGold = new(new Color(0.90f, 0.74f, 0.30f), 0.00f, 0.22f);
        private static readonly MatSpec MatMudWarm = new(new Color(0.37f, 0.27f, 0.20f), 0.02f, 0.38f);
        private static readonly MatSpec MatRubberMatBlue = new(new Color(0.14f, 0.29f, 0.43f), 0.00f, 0.32f);
        private static readonly MatSpec MatPigPink = new(new Color(0.96f, 0.64f, 0.68f), 0.00f, 0.44f);
        private static readonly MatSpec MatPigSnout = new(new Color(0.91f, 0.49f, 0.55f), 0.00f, 0.48f);
        private static readonly MatSpec MatPigPatch = new(new Color(0.71f, 0.42f, 0.44f), 0.00f, 0.42f);
        private static readonly MatSpec MatCowWhite = new(new Color(0.97f, 0.97f, 0.98f), 0.00f, 0.40f);
        private static readonly MatSpec MatCowBlack = new(new Color(0.10f, 0.11f, 0.13f), 0.00f, 0.38f);
        private static readonly MatSpec MatCowPink = new(new Color(0.94f, 0.66f, 0.69f), 0.00f, 0.48f);
        private static readonly MatSpec MatCattleBrown = new(new Color(0.55f, 0.26f, 0.14f), 0.00f, 0.38f);
        private static readonly MatSpec MatCattleTan = new(new Color(0.74f, 0.46f, 0.24f), 0.00f, 0.38f);
        private static readonly MatSpec MatCattleCream = new(new Color(0.94f, 0.89f, 0.78f), 0.00f, 0.38f);
        private static readonly MatSpec MatHoofDark = new(new Color(0.15f, 0.14f, 0.13f), 0.10f, 0.45f);
        private static readonly MatSpec MatHornCream = new(new Color(0.89f, 0.84f, 0.69f), 0.04f, 0.52f);
        private static readonly MatSpec MatWarmLamp = new(new Color(1.00f, 0.71f, 0.27f), 0.05f, 0.90f, 1.8f);

        // Vibrant Industrial & Produce Accents
        private static readonly MatSpec MatAccentTeal = new(new Color(0.12f, 0.66f, 0.59f), 0.30f, 0.60f);
        private static readonly MatSpec MatAccentOrange = new(new Color(0.94f, 0.45f, 0.10f), 0.30f, 0.58f);
        private static readonly MatSpec MatBerryRed = new(new Color(0.90f, 0.21f, 0.18f), 0.04f, 0.60f);
        private static readonly MatSpec MatCropLime = new(new Color(0.35f, 0.83f, 0.20f), 0.00f, 0.38f);
        private static readonly MatSpec MatMilkWhite = new(new Color(0.98f, 0.99f, 0.98f), 0.02f, 0.78f);
        private static readonly MatSpec MatJuiceOrange = new(new Color(0.97f, 0.57f, 0.12f), 0.02f, 0.82f);
        private static readonly MatSpec MatCheeseGold = new(new Color(0.95f, 0.76f, 0.19f), 0.00f, 0.45f);
        private static readonly MatSpec MatBrassValve = new(new Color(0.84f, 0.64f, 0.20f), 0.78f, 0.64f);
        private static readonly MatSpec MatScreenGreen = new(new Color(0.16f, 0.90f, 0.48f), 0.05f, 0.88f, 1.2f);
        private static readonly MatSpec MatSafetyRed = new(new Color(0.86f, 0.16f, 0.15f), 0.20f, 0.58f);
        private static readonly MatSpec MatFlowArrowBlue = new(new Color(0.10f, 0.53f, 0.96f), 0.05f, 0.75f, 0.35f);
        private static readonly MatSpec MatFlowArrowCyan = new(new Color(0.09f, 0.82f, 0.94f), 0.05f, 0.80f, 0.45f);
        private static readonly MatSpec MatChevronYellow = new(new Color(0.97f, 0.80f, 0.11f), 0.05f, 0.55f, 0.25f);

        private static readonly FieldInfo? DirectionIndicatorsField =
            typeof(ItemController).GetField("directionIndicators", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? CheckRenderersInChildrenField =
            typeof(ItemController).GetField("checkRenderersInChildren", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? EntityRenderersField =
            typeof(EntityController).GetField("renderers", BindingFlags.NonPublic | BindingFlags.Instance);

        private static GameObject? _inactivePrefabHolder;
        private static readonly Dictionary<(int BaseMatId, MatSpec Spec), Material> MaterialCache = new();
        private static readonly List<Mesh> CombinedMeshes = new();
        private static readonly HashSet<string> ProtectedStaticCombineNames = new(StringComparer.Ordinal)
        {
            "AnimPart",
            "StackLight",
            "Couplers",
            "DirectionIndicators",
            "11_INPUT_OUTPUT_ANCHORS",
            "10_WORKPOINTS"
        };

        private static Transform GetPrefabHolder()
        {
            if (_inactivePrefabHolder == null)
            {
                _inactivePrefabHolder = new GameObject("AGRI_HiddenPrefabHolder");
                _inactivePrefabHolder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_inactivePrefabHolder);
            }
            return _inactivePrefabHolder.transform;
        }

        public static void CleanupAll()
        {
            if (_inactivePrefabHolder != null)
            {
                UnityEngine.Object.Destroy(_inactivePrefabHolder);
                _inactivePrefabHolder = null;
            }

            foreach (var mat in MaterialCache.Values)
            {
                if (mat != null)
                    UnityEngine.Object.Destroy(mat);
            }
            MaterialCache.Clear();

            for (int i = 0; i < CombinedMeshes.Count; i++)
            {
                if (CombinedMeshes[i] != null)
                    UnityEngine.Object.Destroy(CombinedMeshes[i]);
            }
            CombinedMeshes.Clear();
        }

        public static GameObject CreateCustomEquipmentPrefab(string equipmentId, GameObject templatePrefab)
        {
            // Native game storage shelves & cold storage units are NEVER replaced with custom procedural geometry
            if (string.Equals(equipmentId, "farm_storage_rack", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(equipmentId, "farm_cold_storage", StringComparison.OrdinalIgnoreCase))
            {
                return templatePrefab;
            }

            var holder = GetPrefabHolder();
            string prefabName = "AGRI_Prefab_" + equipmentId;
            var existing = holder.Find(prefabName);
            if (existing != null)
                return existing.gameObject;

            var root = UnityEngine.Object.Instantiate(templatePrefab, holder, false);
            root.name = prefabName;
            root.SetActive(true);

            Material? baseMat = null;
            var existingRenderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (var r in existingRenderers)
            {
                if (r != null && r.sharedMaterial != null && baseMat == null)
                    baseMat = r.sharedMaterial;

                if (r != null)
                    r.enabled = false;
            }

            var visualRoot = new GameObject("AGRI_Visual_" + equipmentId);
            visualRoot.transform.SetParent(root.transform, false);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;
            visualRoot.transform.localScale = Vector3.one;

            Vector3 footprint = new(1.60f, 1.60f, 0.90f);
            bool beltIn = false, beltOut = false, pipeIn = false, pipeOut = false;

            switch (equipmentId)
            {
                // ==================== 1. HYDROPONICS & GREENHOUSE ====================
                case "vertical_rack":
                    BuildVerticalFarmingRackHVR(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.80f, 2.25f, 1.05f);
                    beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_HVR_Harvest_L", new Vector3(-0.45f, 0f, 0.98f)),
                        ("WP_HVR_Harvest_R", new Vector3(0.45f, 0f, 0.98f)),
                        ("WP_HVR_Control", new Vector3(-1.15f, 0f, 0f)),
                        ("WP_HVR_Service", new Vector3(0f, 0f, -0.98f)));
                    break;

                case "hydroponic_rack":
                    BuildNftHydroponicRack(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.00f, 1.85f, 0.95f);
                    beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_NFT_Front_L", new Vector3(-0.50f, 0f, 0.92f)),
                        ("WP_NFT_Front_R", new Vector3(0.50f, 0f, 0.92f)));
                    break;

                case "dwc_table":
                    BuildDwcHydroponicTable(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.00f, 1.80f, 1.10f);
                    beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_DWC_Front", new Vector3(0f, 0f, 1.00f)),
                        ("WP_DWC_Rear", new Vector3(0f, 0f, -1.00f)));
                    break;

                case "seedling_table":
                    BuildSeedlingTable(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.80f, 1.65f, 0.90f);
                    beltOut = true; pipeIn = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_SDT_Front_L", new Vector3(-0.40f, 0f, 0.90f)),
                        ("WP_SDT_Front_R", new Vector3(0.40f, 0f, 0.90f)));
                    break;

                case "water_tank":
                    BuildWaterPumpReservoirUnit(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.15f, 1.60f, 0.95f);
                    pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_WPM_Front", new Vector3(0f, 0f, 0.95f)));
                    break;

                case "nutrient_tank":
                    BuildNutrientSolutionTank(visualRoot.transform, baseMat);
                    footprint = new Vector3(0.95f, 1.75f, 0.95f);
                    pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_NTK_Front", new Vector3(0f, 0f, 0.92f)));
                    break;

                case "led_grow_light":
                    BuildLedGrowLightGantry(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.80f, 1.95f, 0.55f);
                    AddWorkpoints(visualRoot.transform, ("WP_GLB_Switch", new Vector3(0.95f, 0f, 0f)));
                    break;

                case "climate_control":
                    BuildClimateControllerHvac(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.40f, 1.45f, 0.75f);
                    AddWorkpoints(visualRoot.transform, ("WP_CLC_Control", new Vector3(-0.35f, 0f, 0.85f)));
                    break;

                // ==================== 2. ORCHARD & FARM EQUIPMENT ====================
                case "orchard_planter":
                    BuildOrchardPlanter(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.40f, 2.05f, 1.40f);
                    beltOut = true; pipeIn = true;
                    AddWorkpoints(visualRoot.transform, ("WP_ORC_Harvest", new Vector3(0f, 0f, 1.15f)));
                    break;

                case "irrigation_system":
                    BuildIrrigationManifold(visualRoot.transform, baseMat);
                    footprint = new Vector3(0.95f, 1.15f, 0.65f);
                    pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_IRP_Valve", new Vector3(0f, 0f, 0.80f)));
                    break;

                case "fertilizer_mixer":
                    BuildFertilizerMixerSkid(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.35f, 1.65f, 0.90f);
                    pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_FMX_Panel", new Vector3(0f, 0f, 0.92f)));
                    break;

                case "washing_sorting_station":
                    BuildOpticalSortingLine(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.40f, 1.45f, 0.95f);
                    beltIn = true; beltOut = true; pipeIn = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_SRM_Infeed", new Vector3(-0.85f, 0f, 0.95f)),
                        ("WP_SRM_HMI", new Vector3(0f, 0f, 0.95f)),
                        ("WP_SRM_Outfeed", new Vector3(0.85f, 0f, 0.95f)));
                    break;

                case "bagging_machine":
                    BuildAutomatedBaggingBoxingLine(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.20f, 1.60f, 0.95f);
                    beltIn = true; beltOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_BGM_BoxFeed", new Vector3(-0.45f, 0f, 0.95f)),
                        ("WP_BGM_HMI", new Vector3(0.45f, 0f, 0.95f)));
                    break;

                // ==================== 3. LIVESTOCK ====================
                case "chicken_pen":
                    BuildWoodenChickenCoop(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.40f, 1.85f, 1.65f);
                    beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_CHP_NestSide", new Vector3(-1.45f, 0f, 0f)),
                        ("WP_CHP_FrontDoor", new Vector3(0.25f, 0f, 1.25f)));
                    break;

                case "egg_collection_table":
                    BuildEggCollectionGradingTable(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.40f, 1.25f, 0.80f);
                    beltIn = true; beltOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_ECT_SortFront", new Vector3(0f, 0f, 0.88f)));
                    break;

                case "dairy_cow_pen":
                    BuildDairyCowPen(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.70f, 2.00f, 1.85f);
                    beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_DCP_Stanchion", new Vector3(-0.35f, 0f, 1.38f)),
                        ("WP_DCP_CleanSide", new Vector3(1.60f, 0f, 0f)),
                        ("WP_DCP_MilkLine", new Vector3(0.45f, 0f, 1.38f)));
                    break;

                case "livestock_pen":
                    BuildBeefCattlePen(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.70f, 2.00f, 1.75f);
                    beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_BCP_FrontGate", new Vector3(0f, 0f, 1.32f)),
                        ("WP_BCP_CleanSide", new Vector3(1.60f, 0f, 0f)));
                    break;

                case "pig_pen":
                    BuildPigPen(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.50f, 1.85f, 1.45f);
                    beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_PIG_FrontGate", new Vector3(-0.20f, 0f, 1.16f)),
                        ("WP_PIG_Feeder", new Vector3(0.70f, 0f, 1.16f)),
                        ("WP_PIG_CleanSide", new Vector3(1.48f, 0f, 0f)));
                    break;

                case "feed_trough":
                    BuildGalvanizedFeedTrough(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.55f, 0.72f, 0.55f);
                    pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_FTR_Pour", new Vector3(0f, 0f, 0.75f)));
                    break;

                case "water_trough":
                    BuildAutomaticWatererTrough(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.40f, 0.80f, 0.58f);
                    pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_WTR_Refill", new Vector3(0f, 0f, 0.75f)));
                    break;

                case "milking_machine":
                    BuildAutomatedMilkingParlor(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.20f, 2.05f, 1.15f);
                    pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_MKS_ParlorFront", new Vector3(-0.20f, 0f, 1.02f)),
                        ("WP_MKS_PLC", new Vector3(0.95f, 0f, 0.95f)));
                    break;

                case "milk_tank":
                    BuildBulkMilkCoolingTank(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.30f, 1.95f, 1.30f);
                    pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_MTK_Control", new Vector3(0f, 0f, 1.05f)));
                    break;

                case "ventilation_unit":
                    BuildBarnVentilationFan(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.05f, 1.50f, 0.65f);
                    AddWorkpoints(visualRoot.transform, ("WP_VNT_Front", new Vector3(0f, 0f, 0.80f)));
                    break;

                // ==================== 4. FOOD PROCESSING & INLINE MODULES ====================
                case "conveyor_belt":
                    BuildModularConveyorBelt(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.00f, 0.90f, 0.78f);
                    beltIn = true; beltOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_CNV_Side", new Vector3(0f, 0f, 0.82f)));
                    break;

                case "vegetable_washer":
                    BuildBubbleVegetableWasher(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.00f, 1.18f, 0.95f);
                    beltIn = true; beltOut = true; pipeIn = true;
                    AddWorkpoints(visualRoot.transform, ("WP_VWS_BasinFront", new Vector3(0f, 0f, 0.95f)));
                    break;

                case "butchery_station":
                    BuildSanitaryCutterButcheryLine(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.00f, 1.25f, 0.92f);
                    beltIn = true; beltOut = true; pipeIn = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_CUT_Operator", new Vector3(-0.25f, 0f, 0.94f)),
                        ("WP_CUT_Outfeed", new Vector3(0.65f, 0f, 0.94f)));
                    break;

                case "juicer_machine":
                    BuildColdPressJuicerMixer(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.50f, 1.65f, 0.95f);
                    beltIn = true; beltOut = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_JPR_Front", new Vector3(0f, 0f, 0.95f)));
                    break;

                case "pasteurizer_machine":
                    BuildHtstDairyPasteurizer(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.80f, 1.75f, 1.00f);
                    beltIn = true; beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_PST_HMI", new Vector3(0f, 0f, 0.98f)));
                    break;

                case "cheese_vat":
                    BuildRectangularCheeseVat(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.65f, 1.25f, 1.05f);
                    beltIn = true; beltOut = true; pipeIn = true;
                    AddWorkpoints(visualRoot.transform, ("WP_CHV_FrontPanel", new Vector3(0f, 0f, 0.98f)));
                    break;

                case "yogurt_tank":
                    BuildYogurtFermentationTank(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.25f, 1.75f, 1.20f);
                    beltIn = true; beltOut = true; pipeIn = true; pipeOut = true;
                    AddWorkpoints(visualRoot.transform, ("WP_YGT_Panel", new Vector3(0f, 0f, 1.02f)));
                    break;

                case "bottle_filler":
                    BuildAutomatedBottleFillerLine(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.40f, 1.75f, 0.98f);
                    beltIn = true; beltOut = true; pipeIn = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_BFL_Infeed", new Vector3(-0.85f, 0f, 0.96f)),
                        ("WP_BFL_HMI", new Vector3(0.25f, 0f, 0.96f)),
                        ("WP_BFL_Outfeed", new Vector3(0.90f, 0f, 0.96f)));
                    break;

                case "packaging_machine":
                    BuildTraySealingLabelingLine(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.80f, 1.55f, 0.94f);
                    beltIn = true; beltOut = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_SLM_HMI", new Vector3(-0.15f, 0f, 0.94f)),
                        ("WP_SLM_Out", new Vector3(0.65f, 0f, 0.94f)));
                    break;

                case "compost_bin":
                    BuildCompostTumbler(visualRoot.transform, baseMat);
                    footprint = new Vector3(1.25f, 1.30f, 0.88f);
                    beltIn = true;
                    AddWorkpoints(visualRoot.transform, ("WP_CMP_Load", new Vector3(0f, 0f, 0.90f)));
                    break;

                // ==================== 5. LOGISTICS DOCK STATION ====================
                case "loading_station":
                    BuildLoadingDockPortal(visualRoot.transform, baseMat);
                    footprint = new Vector3(2.60f, 2.30f, 2.60f);
                    beltIn = true;
                    AddWorkpoints(visualRoot.transform,
                        ("WP_LDS_Scanner", new Vector3(-1.15f, 0f, 1.25f)),
                        ("WP_LDS_RampFoot", new Vector3(0f, 0f, 1.55f)));
                    break;
            }

            AddModularPortsAndCouplers(root, visualRoot.transform, baseMat, equipmentId, footprint, beltIn, beltOut, pipeIn, pipeOut);
            CombineStaticMeshesByMaterial(visualRoot.transform);
            RefreshEntityRenderersAndWarningOffset(root, visualRoot.transform, footprint);
            ConfigurePlacementColliderAndNavObstacle(root, visualRoot, footprint);

            return root;
        }

        /// <summary>
        /// Replaces the cloned table template's disabled renderer array on EntityController with our active
        /// visual renderers so EntityController.HasAnyRendererVisible() returns true and Big Ambitions'
        /// native ItemWarningIconManager renders the red (!) icon above our custom equipment.
        /// </summary>
        private static void RefreshEntityRenderersAndWarningOffset(GameObject root, Transform visualRoot, Vector3 footprint)
        {
            var ctrl = root.GetComponent<ItemController>();
            if (ctrl == null)
                return;

            try
            {
                var activeRenderers = new List<Renderer>();
                var all = visualRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    var r = all[i];
                    if (r == null || !r.enabled)
                        continue;

                    // Exclude Blueprint-only DirectionIndicators and dynamic Couplers from visibility checks
                    Transform? cur = r.transform;
                    bool excluded = false;
                    while (cur != null && cur != visualRoot)
                    {
                        if (cur.name == "DirectionIndicators" || cur.name == "Couplers")
                        {
                            excluded = true;
                            break;
                        }
                        cur = cur.parent;
                    }
                    if (!excluded)
                        activeRenderers.Add(r);
                }

                if (activeRenderers.Count > 0)
                    EntityRenderersField?.SetValue(ctrl, activeRenderers.ToArray());

                ctrl.itemWarningIconOffset = new Vector3(0f, Mathf.Clamp(footprint.y * 0.45f, 0.65f, 1.05f), 0f);
                // Enable native Big Ambitions "Missing Requirements" hover panel on SimpleOverlay
                // (cloned table1 template does not have SimpleOverlayType.Requirements set).
                ctrl.simpleOverlayType |= Player.HUD.ItemInfoOverlays.SimpleOverlayType.Requirements;

                // Ensure the native (!) warning icon is immediately hidden the instant this item is deleted or disabled
                if (root.GetComponent<AgriWarningIconCleaner>() == null)
                    root.AddComponent<AgriWarningIconCleaner>();
            }
            catch { }
        }

        /// <summary>
        /// Merges all static procedural primitive meshes under <paramref name="visualRoot"/> into one
        /// combined Mesh per unique Material, reducing HDRP draw calls and shadow casters by 10x-20x
        /// while leaving animated/dynamic subtrees (AnimPart, StackLight, Couplers, Anchors, Workpoints) intact.
        /// </summary>
        private static void CombineStaticMeshesByMaterial(Transform visualRoot)
        {
            try
            {
                var filters = visualRoot.GetComponentsInChildren<MeshFilter>(true);
                if (filters == null || filters.Length <= 2)
                    return;

                var byMaterial = new Dictionary<Material, List<(MeshFilter Filter, MeshRenderer Renderer)>>();
                for (int i = 0; i < filters.Length; i++)
                {
                    var mf = filters[i];
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable)
                        continue;

                    if (IsInsideProtectedSubtree(mf.transform, visualRoot))
                        continue;

                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled || mr.sharedMaterial == null)
                        continue;

                    if (!byMaterial.TryGetValue(mr.sharedMaterial, out var list))
                    {
                        list = new List<(MeshFilter, MeshRenderer)>();
                        byMaterial[mr.sharedMaterial] = list;
                    }
                    list.Add((mf, mr));
                }

                Matrix4x4 rootWorldToLocal = visualRoot.worldToLocalMatrix;
                int batchIdx = 0;

                foreach (var kv in byMaterial)
                {
                    var list = kv.Value;
                    if (list.Count < 2)
                        continue;

                    var combines = new CombineInstance[list.Count];
                    int totalVerts = 0;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var mf = list[i].Filter;
                        combines[i] = new CombineInstance
                        {
                            mesh = mf.sharedMesh,
                            transform = rootWorldToLocal * mf.transform.localToWorldMatrix
                        };
                        totalVerts += mf.sharedMesh.vertexCount;
                    }

                    var combinedMesh = new Mesh
                    {
                        name = $"{visualRoot.name}_Batch_{batchIdx++}",
                        indexFormat = totalVerts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                    };
                    combinedMesh.CombineMeshes(combines, mergeSubMeshes: true, useMatrices: true);
                    combinedMesh.RecalculateBounds();
                    combinedMesh.UploadMeshData(markNoLongerReadable: true);
                    CombinedMeshes.Add(combinedMesh);

                    var batchGo = new GameObject(combinedMesh.name);
                    batchGo.transform.SetParent(visualRoot, false);
                    batchGo.transform.localPosition = Vector3.zero;
                    batchGo.transform.localRotation = Quaternion.identity;
                    batchGo.transform.localScale = Vector3.one;

                    var newMf = batchGo.AddComponent<MeshFilter>();
                    newMf.sharedMesh = combinedMesh;
                    var newMr = batchGo.AddComponent<MeshRenderer>();
                    newMr.sharedMaterial = kv.Key;

                    for (int i = 0; i < list.Count; i++)
                    {
                        var go = list[i].Filter.gameObject;
                        UnityEngine.Object.DestroyImmediate(list[i].Renderer);
                        UnityEngine.Object.DestroyImmediate(list[i].Filter);
                        if (go != null && go.transform != visualRoot && go.transform.childCount == 0 && go.GetComponents<Component>().Length <= 1)
                            UnityEngine.Object.DestroyImmediate(go);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AgricultureExpansion] CombineStaticMeshesByMaterial skipped: " + ex.Message);
            }
        }

        private static bool IsInsideProtectedSubtree(Transform t, Transform root)
        {
            var cur = t;
            while (cur != null && cur != root)
            {
                if (ProtectedStaticCombineNames.Contains(cur.name))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        // =========================================================================
        // SHARED MODULAR SUB-COMPONENTS (SHARED_KIT - Section 3.2 of Spec)
        // =========================================================================

        private static void AddSupportFrame4Post(
            Transform parent,
            Material? baseMat,
            float width,
            float depth,
            float height,
            MatSpec frameMat)
        {
            float hx = width * 0.5f - 0.04f;
            float hz = depth * 0.5f - 0.04f;
            float postThick = 0.055f;

            Vector3[] corners =
            {
                new(-hx, 0f, hz),
                new(hx, 0f, hz),
                new(-hx, 0f, -hz),
                new(hx, 0f, -hz)
            };

            for (int i = 0; i < corners.Length; i++)
            {
                var c = corners[i];
                AddBox(parent, $"Foot_{i}", new Vector3(c.x, 0.02f, c.z), new Vector3(0.09f, 0.04f, 0.09f), MatRubberBelt, baseMat);
                AddBox(parent, $"Post_{i}", new Vector3(c.x, height * 0.5f + 0.02f, c.z), new Vector3(postThick, height, postThick), frameMat, baseMat);
            }

            // Top & bottom perimeter tie beams
            AddBox(parent, "BeamTopF", new Vector3(0f, height, hz), new Vector3(width, 0.045f, 0.045f), frameMat, baseMat);
            AddBox(parent, "BeamTopB", new Vector3(0f, height, -hz), new Vector3(width, 0.045f, 0.045f), frameMat, baseMat);
            AddBox(parent, "BeamTopL", new Vector3(-hx, height, 0f), new Vector3(0.045f, 0.045f, depth), frameMat, baseMat);
            AddBox(parent, "BeamTopR", new Vector3(hx, height, 0f), new Vector3(0.045f, 0.045f, depth), frameMat, baseMat);
            AddBox(parent, "BeamBotL", new Vector3(-hx, 0.14f, 0f), new Vector3(0.04f, 0.04f, depth), frameMat, baseMat);
            AddBox(parent, "BeamBotR", new Vector3(hx, 0.14f, 0f), new Vector3(0.04f, 0.04f, depth), frameMat, baseMat);
        }

        private static void AddControlPanelHMI(Transform parent, Material? baseMat, Vector3 localPos, Quaternion localRot)
        {
            var box = new GameObject("HVR_CONTROL");
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localRotation = localRot;

            AddBox(box.transform, "Cabinet", Vector3.zero, new Vector3(0.32f, 0.38f, 0.12f), MatMetalLight, baseMat);
            AddBox(box.transform, "ScreenBezel", new Vector3(0f, 0.05f, 0.062f), new Vector3(0.22f, 0.16f, 0.01f), MatScreenDark, baseMat);
            AddBox(box.transform, "ScreenUI", new Vector3(0f, 0.05f, 0.068f), new Vector3(0.18f, 0.12f, 0.005f), MatScreenGlow, baseMat);
            AddBox(box.transform, "BtnStart", new Vector3(-0.06f, -0.10f, 0.065f), new Vector3(0.035f, 0.035f, 0.015f), MatHdpeGreen, baseMat);
            AddBox(box.transform, "BtnStop", new Vector3(0.05f, -0.10f, 0.065f), new Vector3(0.04f, 0.04f, 0.02f), new MatSpec(new Color(0.86f, 0.18f, 0.16f), 0.1f, 0.6f), baseMat);
        }

        private static void AddStackLight3Color(Transform parent, Material? baseMat, Vector3 basePos)
        {
            var root = new GameObject("StackLight");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = basePos;

            AddCylinder(root.transform, "Pole", new Vector3(0f, 0.12f, 0f), new Vector3(0.025f, 0.12f, 0.025f), MatStainless, baseMat);
            AddCylinder(root.transform, "CapBase", new Vector3(0f, 0.24f, 0f), new Vector3(0.055f, 0.015f, 0.055f), MatPlasticDark, baseMat);
            AddCylinder(root.transform, "Lens_Green", new Vector3(0f, 0.28f, 0f), new Vector3(0.052f, 0.028f, 0.052f),
                new MatSpec(new Color(0.18f, 0.88f, 0.30f), 0.05f, 0.85f, 1.3f), baseMat);
            AddCylinder(root.transform, "Lens_Amber", new Vector3(0f, 0.34f, 0f), new Vector3(0.052f, 0.028f, 0.052f),
                new MatSpec(new Color(0.95f, 0.68f, 0.12f), 0.05f, 0.85f, 0.3f), baseMat);
            AddCylinder(root.transform, "Lens_Red", new Vector3(0f, 0.40f, 0f), new Vector3(0.052f, 0.028f, 0.052f),
                new MatSpec(new Color(0.90f, 0.18f, 0.16f), 0.05f, 0.85f, 0.2f), baseMat);
            AddCylinder(root.transform, "TopCap", new Vector3(0f, 0.44f, 0f), new Vector3(0.055f, 0.012f, 0.055f), MatPlasticDark, baseMat);
        }

        private static void AddStandardConveyorBed(Transform parent, Material? baseMat, float length)
        {
            float halfL = length * 0.5f;
            float railZ = StandardBeltWidth * 0.5f + 0.025f;

            // Side rails & belt surface at Y = 0.85m
            AddBox(parent, "BeltSurface", new Vector3(0f, StandardBeltHeight - 0.025f, 0f), new Vector3(length - 0.06f, 0.045f, StandardBeltWidth - 0.06f), MatRubberBelt, baseMat);
            AddBox(parent, "RailFront", new Vector3(0f, StandardBeltHeight, railZ), new Vector3(length, 0.11f, 0.04f), MatStainless, baseMat);
            AddBox(parent, "RailBack", new Vector3(0f, StandardBeltHeight, -railZ), new Vector3(length, 0.11f, 0.04f), MatStainless, baseMat);

            // Iconic Big-Ambitions yellow directional chevrons (>>>) along belt surface pointing +X
            int chevCount = Mathf.Max(2, Mathf.FloorToInt((length - 0.30f) / 0.38f));
            float startX = -((chevCount - 1) * 0.38f) * 0.5f;
            for (int c = 0; c < chevCount; c++)
                AddChevronMark(parent, $"BeltChevron_{c}", new Vector3(startX + c * 0.38f, StandardBeltHeight + 0.002f, 0f), 1.0f, MatChevronYellow, baseMat);

            // End rollers (rotated 90 deg around X so cylinder spans Z)
            var rolL = AddCylinder(parent, "RollerIn", new Vector3(-halfL + 0.04f, StandardBeltHeight - 0.025f, 0f), new Vector3(0.08f, StandardBeltWidth * 0.48f, 0.08f), MatGalvanized, baseMat);
            rolL.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var rolR = AddCylinder(parent, "RollerOut", new Vector3(halfL - 0.04f, StandardBeltHeight - 0.025f, 0f), new Vector3(0.08f, StandardBeltWidth * 0.48f, 0.08f), MatGalvanized, baseMat);
            rolR.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Stainless legs with leveling feet
            float legX = Mathf.Max(0.35f, halfL - 0.22f);
            float legZ = railZ - 0.02f;
            Vector2[] legCoords = { new(-legX, legZ), new(legX, legZ), new(-legX, -legZ), new(legX, -legZ) };
            for (int i = 0; i < legCoords.Length; i++)
            {
                AddBox(parent, $"ConvFoot_{i}", new Vector3(legCoords[i].x, 0.02f, legCoords[i].y), new Vector3(0.08f, 0.04f, 0.08f), MatRubberBelt, baseMat);
                AddBox(parent, $"ConvLeg_{i}", new Vector3(legCoords[i].x, (StandardBeltHeight - 0.04f) * 0.5f, legCoords[i].y), new Vector3(0.048f, StandardBeltHeight - 0.04f, 0.048f), MatStainless, baseMat);
            }
            AddBox(parent, "CrossBraceL", new Vector3(-legX, 0.24f, 0f), new Vector3(0.04f, 0.04f, StandardBeltWidth), MatStainless, baseMat);
            AddBox(parent, "CrossBraceR", new Vector3(legX, 0.24f, 0f), new Vector3(0.04f, 0.04f, StandardBeltWidth), MatStainless, baseMat);
        }

        private static void AddChevronMark(Transform parent, string name, Vector3 localPos, float scale, MatSpec mat, Material? baseMat)
        {
            var chev = new GameObject(name);
            chev.transform.SetParent(parent, false);
            chev.transform.localPosition = localPos;
            chev.transform.localScale = Vector3.one * scale;

            var wingL = AddBox(chev.transform, "WingL", new Vector3(-0.04f, 0f, 0.09f), new Vector3(0.24f, 0.012f, 0.075f), mat, baseMat);
            wingL.transform.localRotation = Quaternion.Euler(0f, 38f, 0f);
            var wingR = AddBox(chev.transform, "WingR", new Vector3(-0.04f, 0f, -0.09f), new Vector3(0.24f, 0.012f, 0.075f), mat, baseMat);
            wingR.transform.localRotation = Quaternion.Euler(0f, -38f, 0f);
        }

        private static GameObject AddFlowArrow3D(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            float scale,
            MatSpec mat,
            Material? baseMat)
        {
            var arrow = new GameObject(name);
            arrow.transform.SetParent(parent, false);
            arrow.transform.localPosition = localPos;
            arrow.transform.localRotation = localRot;
            arrow.transform.localScale = Vector3.one * scale;

            // Arrow shaft + twin arrowhead wings pointing along local +X
            AddBox(arrow.transform, "Shaft", new Vector3(-0.09f, 0f, 0f), new Vector3(0.20f, 0.014f, 0.09f), mat, baseMat);
            AddBox(arrow.transform, "TipCap", new Vector3(0.08f, 0f, 0f), new Vector3(0.08f, 0.014f, 0.08f), mat, baseMat);
            var wingL = AddBox(arrow.transform, "HeadL", new Vector3(0.01f, 0f, 0.075f), new Vector3(0.18f, 0.014f, 0.07f), mat, baseMat);
            wingL.transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
            var wingR = AddBox(arrow.transform, "HeadR", new Vector3(0.01f, 0f, -0.075f), new Vector3(0.18f, 0.014f, 0.07f), mat, baseMat);
            wingR.transform.localRotation = Quaternion.Euler(0f, -40f, 0f);

            return arrow;
        }

        private static void AddWorkpoints(Transform visualRoot, params (string Name, Vector3 Pos)[] points)
        {
            var wpGroup = new GameObject("10_WORKPOINTS");
            wpGroup.transform.SetParent(visualRoot, false);

            for (int i = 0; i < points.Length; i++)
            {
                var wp = new GameObject(points[i].Name);
                wp.transform.SetParent(wpGroup.transform, false);
                wp.transform.localPosition = points[i].Pos;

                Vector3 toCenter = new(-points[i].Pos.x, 0f, -points[i].Pos.z);
                if (toCenter.sqrMagnitude > 0.001f)
                    wp.transform.localRotation = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
            }
        }

        private static void AddModularPortsAndCouplers(
            GameObject root,
            Transform visualRoot,
            Material? baseMat,
            string equipmentId,
            Vector3 footprint,
            bool beltIn,
            bool beltOut,
            bool pipeIn,
            bool pipeOut)
        {
            float halfW = footprint.x * 0.5f;
            var anchors = new GameObject("11_INPUT_OUTPUT_ANCHORS");
            anchors.transform.SetParent(visualRoot, false);

            var couplers = new GameObject("Couplers");
            couplers.transform.SetParent(visualRoot, false);

            var dirGroup = new GameObject("DirectionIndicators");
            dirGroup.transform.SetParent(visualRoot, false);
            var dirIndicators = new List<GameObject>();

            if (beltIn)
            {
                var aIn = new GameObject("ANCHOR_BeltIn");
                aIn.transform.SetParent(anchors.transform, false);
                aIn.transform.localPosition = new Vector3(-halfW, StandardBeltHeight, 0f);
                AddBox(visualRoot, "PortFlange_BeltIn", new Vector3(-halfW + 0.015f, StandardBeltHeight, 0f), new Vector3(0.03f, 0.09f, StandardBeltWidth + 0.06f), MatStainless, baseMat);

                // Always-visible painted blue arrow pointing into the machine (+X) + ground Blueprint direction indicator
                AddFlowArrow3D(visualRoot, "FlowArrow_BeltIn", new Vector3(-halfW + 0.14f, StandardBeltHeight + 0.03f, 0f), Quaternion.identity, 0.58f, MatFlowArrowBlue, baseMat);
                var indIn = AddFlowArrow3D(dirGroup.transform, "DirIndicator_BeltIn", new Vector3(-halfW - 0.18f, 0.035f, 0f), Quaternion.identity, 0.90f, MatFlowArrowBlue, baseMat);
                indIn.SetActive(false);
                dirIndicators.Add(indIn);
            }

            if (beltOut)
            {
                var aOut = new GameObject("ANCHOR_BeltOut");
                aOut.transform.SetParent(anchors.transform, false);
                aOut.transform.localPosition = new Vector3(halfW, StandardBeltHeight, 0f);
                AddBox(visualRoot, "PortFlange_BeltOut", new Vector3(halfW - 0.015f, StandardBeltHeight, 0f), new Vector3(0.03f, 0.09f, StandardBeltWidth + 0.06f), MatStainless, baseMat);

                // Always-visible painted blue arrow pointing out of the machine (+X) + ground Blueprint direction indicator
                AddFlowArrow3D(visualRoot, "FlowArrow_BeltOut", new Vector3(halfW - 0.14f, StandardBeltHeight + 0.03f, 0f), Quaternion.identity, 0.58f, MatFlowArrowBlue, baseMat);
                var indOut = AddFlowArrow3D(dirGroup.transform, "DirIndicator_BeltOut", new Vector3(halfW + 0.22f, 0.035f, 0f), Quaternion.identity, 0.95f, MatFlowArrowBlue, baseMat);
                indOut.SetActive(false);
                dirIndicators.Add(indOut);

                // Dynamic Conveyor Bridge (auto-enabled & stretched along +X by FarmWorldController when coupled!)
                // Pivot sits at (halfW, StandardBeltHeight, 0) and unit mesh spans X=[0..1] so localScale.x = exact gap distance!
                var bridge = new GameObject("BeltBridge_Out");
                bridge.transform.SetParent(couplers.transform, false);
                bridge.transform.localPosition = new Vector3(halfW, StandardBeltHeight, 0f);
                AddBox(bridge.transform, "BridgeBelt", new Vector3(0.5f, -0.02f, 0f), new Vector3(1.0f, 0.04f, StandardBeltWidth - 0.08f), MatRubberBelt, baseMat);
                AddBox(bridge.transform, "BridgeRailF", new Vector3(0.5f, 0.01f, StandardBeltWidth * 0.5f + 0.02f), new Vector3(1.0f, 0.09f, 0.035f), MatStainless, baseMat);
                AddBox(bridge.transform, "BridgeRailB", new Vector3(0.5f, 0.01f, -(StandardBeltWidth * 0.5f + 0.02f)), new Vector3(1.0f, 0.09f, 0.035f), MatStainless, baseMat);
                AddChevronMark(bridge.transform, "BridgeChevron_0", new Vector3(0.30f, 0.005f, 0f), 0.85f, MatChevronYellow, baseMat);
                AddChevronMark(bridge.transform, "BridgeChevron_1", new Vector3(0.72f, 0.005f, 0f), 0.85f, MatChevronYellow, baseMat);
                AddBox(bridge.transform, "BridgeItem", new Vector3(0.5f, 0.08f, 0f), new Vector3(0.24f, 0.16f, 0.28f), MatHdpeGreen, baseMat);
                bridge.SetActive(false);
            }

            if (pipeIn)
            {
                var pIn = new GameObject("ANCHOR_PipeIn");
                pIn.transform.SetParent(anchors.transform, false);
                pIn.transform.localPosition = new Vector3(-halfW, StandardPipeHeight, 0f);
                var collar = AddCylinder(visualRoot, "PortCollar_PipeIn", new Vector3(-halfW + 0.02f, StandardPipeHeight, 0f), new Vector3(0.09f, 0.025f, 0.09f), MatFlowArrowCyan, baseMat);
                collar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

                AddFlowArrow3D(visualRoot, "FlowArrow_PipeIn", new Vector3(-halfW + 0.14f, 0.06f, 0.18f), Quaternion.identity, 0.52f, MatFlowArrowCyan, baseMat);
                if (!beltIn)
                {
                    var indPIn = AddFlowArrow3D(dirGroup.transform, "DirIndicator_PipeIn", new Vector3(-halfW - 0.18f, 0.035f, 0f), Quaternion.identity, 0.82f, MatFlowArrowCyan, baseMat);
                    indPIn.SetActive(false);
                    dirIndicators.Add(indPIn);
                }
            }

            if (pipeOut)
            {
                var pOut = new GameObject("ANCHOR_PipeOut");
                pOut.transform.SetParent(anchors.transform, false);
                pOut.transform.localPosition = new Vector3(halfW, StandardPipeHeight, 0f);
                var collar = AddCylinder(visualRoot, "PortCollar_PipeOut", new Vector3(halfW - 0.02f, StandardPipeHeight, 0f), new Vector3(0.09f, 0.025f, 0.09f), MatFlowArrowCyan, baseMat);
                collar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

                AddFlowArrow3D(visualRoot, "FlowArrow_PipeOut", new Vector3(halfW - 0.14f, 0.06f, -0.18f), Quaternion.identity, 0.52f, MatFlowArrowCyan, baseMat);
                if (!beltOut)
                {
                    var indPOut = AddFlowArrow3D(dirGroup.transform, "DirIndicator_PipeOut", new Vector3(halfW + 0.22f, 0.035f, 0f), Quaternion.identity, 0.82f, MatFlowArrowCyan, baseMat);
                    indPOut.SetActive(false);
                    dirIndicators.Add(indPOut);
                }

                // Dynamic Pipe Bridge (pivot at pOut, stretches along local +Z when oriented toward coupled target!)
                var pipeBridge = new GameObject("PipeBridge_Out");
                pipeBridge.transform.SetParent(couplers.transform, false);
                pipeBridge.transform.localPosition = new Vector3(halfW, StandardPipeHeight, 0f);
                var tube = AddCylinder(pipeBridge.transform, "PipeRun", new Vector3(0f, 0f, 0.5f), new Vector3(0.055f, 0.5f, 0.055f), MatPvcGrey, baseMat);
                tube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                AddBox(pipeBridge.transform, "ValveHandle", new Vector3(0f, 0.05f, 0.25f), new Vector3(0.03f, 0.04f, 0.12f), MatPumpBlue, baseMat);
                pipeBridge.SetActive(false);
            }

            // Green perimeter support zone around main objects (pens, crop stations, processing machines)
            // so players can see the exact area around the main object where required support items
            // (water/feed troughs, water/nutrient tanks, storage, etc.) can be placed.
            // Shown in Interior Designer via ItemController.directionIndicators.
            bool hasAroundZone = HasPerimeterSupportZone(equipmentId);
            if (hasAroundZone)
            {
                dirIndicators.Add(AddAroundSupportZone(
                    dirGroup.transform,
                    "SupportZone_Around",
                    footprint,
                    Production.ProductionLineService.SupportZonePaddingMeters,
                    baseMat));
            }
            else
            {
                // Side port drop-zones for conveyors & standalone support units
                if (beltIn || pipeIn)
                    dirIndicators.Add(AddPortZone(dirGroup.transform, "PortZone_Input", new Vector3(-halfW - 0.48f, 0.02f, 0f), true, baseMat));
                if (beltOut || pipeOut)
                    dirIndicators.Add(AddPortZone(dirGroup.transform, "PortZone_Output", new Vector3(halfW + 0.48f, 0.02f, 0f), false, baseMat));
            }

            // Wire directionIndicators & checkRenderersInChildren directly into Big Ambitions' ItemController!
            var ctrl = root.GetComponent<ItemController>();
            if (ctrl != null)
            {
                try
                {
                    if (dirIndicators.Count > 0)
                        DirectionIndicatorsField?.SetValue(ctrl, dirIndicators.ToArray());
                    CheckRenderersInChildrenField?.SetValue(ctrl, true);
                }
                catch { }
            }
        }

        private static readonly MatSpec MatZoneGreen = new(new Color(0.30f, 0.95f, 0.30f), 0f, 0.3f, 0.8f);
        private static readonly MatSpec MatZoneTriangle = new(new Color(0.10f, 0.55f, 1.00f), 0f, 0.4f, 0.6f);
        private static Mesh? _triangleMesh;

        private static bool HasPerimeterSupportZone(string equipmentId)
        {
            return equipmentId switch
            {
                "dairy_cow_pen" => true,
                "livestock_pen" => true,
                "pig_pen" => true,
                "chicken_pen" => true,
                "hydroponic_rack" => true,
                "vertical_rack" => true,
                "dwc_table" => true,
                "seedling_table" => true,
                "orchard_planter" => true,
                "vegetable_washer" => true,
                "washing_sorting_station" => true,
                "bagging_machine" => true,
                "juicer_machine" => true,
                "pasteurizer_machine" => true,
                "cheese_vat" => true,
                "yogurt_tank" => true,
                "bottle_filler" => true,
                "packaging_machine" => true,
                "butchery_station" => true,
                "egg_collection_table" => true,
                "compost_bin" => true,
                _ => false
            };
        }

        private static GameObject AddAroundSupportZone(Transform parent, string name, Vector3 footprint, float padding, Material? baseMat)
        {
            var zone = new GameObject(name);
            zone.transform.SetParent(parent, false);
            zone.transform.localPosition = new Vector3(0f, 0.025f, 0f);

            float zoneW = footprint.x + padding * 2f;
            float zoneD = footprint.z + padding * 2f;
            float halfW = zoneW * 0.5f;
            float halfD = zoneD * 0.5f;
            const float bar = 0.065f;
            const float h = 0.012f;

            // Crisp continuous green perimeter frame surrounding the main object
            AddBox(zone.transform, "BorderN", new Vector3(0f, 0f, halfD), new Vector3(zoneW + bar, h, bar), MatZoneGreen, baseMat);
            AddBox(zone.transform, "BorderS", new Vector3(0f, 0f, -halfD), new Vector3(zoneW + bar, h, bar), MatZoneGreen, baseMat);
            AddBox(zone.transform, "BorderW", new Vector3(-halfW, 0f, 0f), new Vector3(bar, h, zoneD + bar), MatZoneGreen, baseMat);
            AddBox(zone.transform, "BorderE", new Vector3(halfW, 0f, 0f), new Vector3(bar, h, zoneD + bar), MatZoneGreen, baseMat);

            // Reinforced L-shaped corner accents for quick readability in top-down Designer view
            const float cornerLen = 0.36f;
            const float cornerThick = 0.11f;
            float[] sx = { -1f, 1f };
            float[] sz = { -1f, 1f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    float cx = sx[ix] * halfW;
                    float cz = sz[iz] * halfD;
                    AddBox(zone.transform, $"CornerX_{ix}_{iz}",
                        new Vector3(cx - sx[ix] * (cornerLen * 0.5f), 0.004f, cz),
                        new Vector3(cornerLen, h, cornerThick), MatZoneGreen, baseMat);
                    AddBox(zone.transform, $"CornerZ_{ix}_{iz}",
                        new Vector3(cx, 0.004f, cz - sz[iz] * (cornerLen * 0.5f)),
                        new Vector3(cornerThick, h, cornerLen), MatZoneGreen, baseMat);
                }
            }

            zone.SetActive(false);
            return zone;
        }

        private static GameObject AddPortZone(Transform parent, string name, Vector3 center, bool isInput, Material? baseMat)
        {
            var zone = new GameObject(name);
            zone.transform.SetParent(parent, false);
            zone.transform.localPosition = center;
            const float size = 0.80f, bar = 0.05f;
            AddBox(zone.transform, "EdgeN", new Vector3(0f, 0f, size * 0.5f), new Vector3(size, 0.01f, bar), MatZoneGreen, baseMat);
            AddBox(zone.transform, "EdgeS", new Vector3(0f, 0f, -size * 0.5f), new Vector3(size, 0.01f, bar), MatZoneGreen, baseMat);
            AddBox(zone.transform, "EdgeW", new Vector3(-size * 0.5f, 0f, 0f), new Vector3(bar, 0.01f, size), MatZoneGreen, baseMat);
            AddBox(zone.transform, "EdgeE", new Vector3(size * 0.5f, 0f, 0f), new Vector3(bar, 0.01f, size), MatZoneGreen, baseMat);

            if (_triangleMesh == null)
            {
                _triangleMesh = new Mesh { name = "AgriPortTriangle" };
                _triangleMesh.vertices = new[] { new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, -0.5f) };
                _triangleMesh.triangles = new[] { 0, 2, 1 };
                _triangleMesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up };
                _triangleMesh.uv = new[] { new Vector2(1f, 0.5f), new Vector2(0f, 1f), new Vector2(0f, 0f) };
                _triangleMesh.RecalculateBounds();
            }
            var tri = new GameObject("FlowTriangle");
            tri.transform.SetParent(zone.transform, false);
            tri.transform.localPosition = new Vector3(isInput ? 0.10f : -0.10f, 0.01f, 0f);
            tri.transform.localScale = new Vector3(0.36f, 1f, 0.40f); // points +X = flow direction
            tri.AddComponent<MeshFilter>().sharedMesh = _triangleMesh;
            tri.AddComponent<MeshRenderer>();
            ApplyMaterial(tri, MatZoneTriangle, baseMat);

            zone.SetActive(false);
            return zone;
        }

        private static void ConfigurePlacementColliderAndNavObstacle(GameObject root, GameObject visualRoot, Vector3 footprint)
        {
            // Inset placement BoxCollider slightly (0.04m per side) so modular machines sit flush 0.00m end-to-end without overlap rejection
            var rootBox = root.GetComponent<BoxCollider>();
            if (rootBox != null)
            {
                rootBox.center = new Vector3(0f, footprint.y * 0.5f, 0f);
                rootBox.size = new Vector3(Mathf.Max(0.4f, footprint.x - 0.08f), footprint.y, Mathf.Max(0.4f, footprint.z - 0.08f));
            }

            var colGroup = new GameObject("08_COLLISION");
            colGroup.transform.SetParent(visualRoot.transform, false);
            var obs = colGroup.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, footprint.y * 0.5f, 0f);
            obs.size = new Vector3(Mathf.Max(0.4f, footprint.x - 0.06f), footprint.y, Mathf.Max(0.4f, footprint.z - 0.06f));
            obs.carving = true;
            obs.carveOnlyStationary = true;
        }

        // =========================================================================
        // CATEGORY 1: HYDROPONICS & GREENHOUSE MODELS (Concept Group 1 & HVR Spec)
        // =========================================================================

        private static void BuildVerticalFarmingRackHVR(Transform parent, Material? baseMat)
        {
            // HVR_FRAME (4-level / 5-beam vertical farming tower per Prototype Spec)
            AddSupportFrame4Post(parent, baseMat, 1.68f, 0.96f, 2.22f, MatMetalDark);

            // HVR_NUTRIENT & HVR_PUMP (integrated lower rear service bay)
            AddCylinder(parent, "HVR_NUTRIENT", new Vector3(-0.46f, 0.24f, -0.22f), new Vector3(0.36f, 0.20f, 0.36f), MatAccentTeal, baseMat);
            AddBox(parent, "HVR_PUMP", new Vector3(0.32f, 0.14f, -0.22f), new Vector3(0.28f, 0.18f, 0.20f), MatPumpBlue, baseMat);
            AddBox(parent, "AccentStripeTop", new Vector3(0f, 2.22f, 0.44f), new Vector3(1.66f, 0.05f, 0.02f), MatAccentTeal, baseMat);

            // HVR_PIPE_IN & HVR_PIPE_OUT (vertical PVC riser & return manifold + brass valves)
            AddCylinder(parent, "HVR_PIPE_IN", new Vector3(-0.74f, 1.10f, -0.38f), new Vector3(0.045f, 1.02f, 0.045f), MatHdpeBlue, baseMat);
            AddCylinder(parent, "HVR_PIPE_OUT", new Vector3(0.74f, 1.10f, -0.38f), new Vector3(0.050f, 1.02f, 0.050f), MatPvcGrey, baseMat);
            AddCylinder(parent, "ValveIn", new Vector3(-0.74f, 0.72f, -0.32f), new Vector3(0.08f, 0.02f, 0.08f), MatBrassValve, baseMat);

            // HVR_CONTROL (left-side HMI panel as shown in Concept Art #1.2)
            AddControlPanelHMI(parent, baseMat, new Vector3(-0.88f, 1.28f, 0.08f), Quaternion.Euler(0f, -90f, 0f));
            AddStackLight3Color(parent, baseMat, new Vector3(0.76f, 2.24f, 0.38f));

            // 4 Growing Levels: HVR_TRAY + HVR_CHANNEL + HVR_LIGHT + Foliage AnimPart
            var foliageGroup = new GameObject("AnimPart");
            foliageGroup.transform.SetParent(parent, false);

            for (int lv = 0; lv < 4; lv++)
            {
                float y = 0.46f + lv * 0.44f;
                AddBox(parent, $"HVR_TRAY_{lv}", new Vector3(0f, y, 0f), new Vector3(1.58f, 0.08f, 0.84f), MatPlasticWhite, baseMat);
                AddBox(parent, $"HVR_TrayAccent_{lv}", new Vector3(0f, y, 0.425f), new Vector3(1.56f, 0.025f, 0.01f), MatAccentTeal, baseMat);

                for (int ch = -1; ch <= 1; ch++)
                    AddBox(parent, $"HVR_CHANNEL_{lv}_{ch}", new Vector3(0f, y + 0.05f, ch * 0.24f), new Vector3(1.50f, 0.04f, 0.15f), MatMetalLight, baseMat);

                AddBox(parent, $"HVR_LIGHT_Housing_{lv}", new Vector3(0f, y + 0.36f, 0f), new Vector3(1.46f, 0.03f, 0.26f), MatPlasticWhite, baseMat);
                AddBox(parent, $"HVR_LIGHT_LED_{lv}", new Vector3(0f, y + 0.34f, 0f), new Vector3(1.40f, 0.015f, 0.20f), MatLedGrow, baseMat);

                for (int cx = -2; cx <= 2; cx++)
                {
                    var leafMat = (cx + lv) % 2 == 0 ? MatCropGreen : MatCropLime;
                    AddBox(foliageGroup.transform, $"Crop_{lv}_{cx}", new Vector3(cx * 0.28f, y + 0.14f, 0.12f), new Vector3(0.20f, 0.15f, 0.22f), leafMat, baseMat);
                    AddBox(foliageGroup.transform, $"CropB_{lv}_{cx}", new Vector3(cx * 0.28f, y + 0.14f, -0.14f), new Vector3(0.19f, 0.15f, 0.20f), (lv == 2 && cx % 2 == 0) ? MatBerryRed : leafMat, baseMat);
                }
            }
        }

        private static void BuildNftHydroponicRack(Transform parent, Material? baseMat)
        {
            // Wide 3-tier NFT rack matching Concept Art #1.1
            AddSupportFrame4Post(parent, baseMat, 1.92f, 0.88f, 1.82f, MatMetalDark);
            AddBox(parent, "LowerDrainPipe", new Vector3(0f, 0.20f, -0.34f), new Vector3(1.86f, 0.06f, 0.06f), MatPvcGrey, baseMat);

            var foliageGroup = new GameObject("AnimPart");
            foliageGroup.transform.SetParent(parent, false);

            for (int lv = 0; lv < 3; lv++)
            {
                float y = 0.44f + lv * 0.50f;
                AddBox(parent, $"CrossSupportL_{lv}", new Vector3(-0.90f, y - 0.04f, 0f), new Vector3(0.05f, 0.05f, 0.84f), MatMetalDark, baseMat);
                AddBox(parent, $"CrossSupportR_{lv}", new Vector3(0.90f, y - 0.04f, 0f), new Vector3(0.05f, 0.05f, 0.84f), MatMetalDark, baseMat);

                for (int ch = -1; ch <= 1; ch++)
                {
                    AddBox(parent, $"NFT_Gully_{lv}_{ch}", new Vector3(0f, y, ch * 0.25f), new Vector3(1.82f, 0.07f, 0.17f), MatPlasticWhite, baseMat);
                    AddBox(parent, $"NFT_Water_{lv}_{ch}", new Vector3(0f, y + 0.036f, ch * 0.25f), new Vector3(1.76f, 0.008f, 0.08f), MatWaterClear, baseMat);
                    for (int p = -3; p <= 3; p++)
                    {
                        var leafMat = (p + ch) % 2 == 0 ? MatCropGreen : MatCropLime;
                        AddBox(foliageGroup.transform, $"NftHead_{lv}_{ch}_{p}", new Vector3(p * 0.24f, y + 0.11f, ch * 0.25f), new Vector3(0.17f, 0.14f, 0.16f), leafMat, baseMat);
                    }
                }

                AddBox(parent, $"LED_BarL_{lv}", new Vector3(-0.42f, y + 0.39f, 0f), new Vector3(0.76f, 0.035f, 0.16f), MatLedGrow, baseMat);
                AddBox(parent, $"LED_BarR_{lv}", new Vector3(0.42f, y + 0.39f, 0f), new Vector3(0.76f, 0.035f, 0.16f), MatLedGrow, baseMat);
            }
        }

        private static void BuildDwcHydroponicTable(Transform parent, Material? baseMat)
        {
            // Deep-water raft table + under-frame centrifugal pump + overhead LED bar (Concept Art #1.3)
            AddSupportFrame4Post(parent, baseMat, 1.92f, 1.02f, 0.78f, MatMetalDark);
            AddBox(parent, "BasinOuter", new Vector3(0f, 0.82f, 0f), new Vector3(1.96f, 0.26f, 1.06f), MatPlasticWhite, baseMat);
            AddBox(parent, "WaterSurface", new Vector3(0f, 0.91f, 0f), new Vector3(1.84f, 0.03f, 0.94f), MatWaterClear, baseMat);
            AddBox(parent, "FloatingRaft", new Vector3(0f, 0.94f, 0f), new Vector3(1.80f, 0.03f, 0.90f), MatPlasticWhite, baseMat);

            // Under-table pump & recirculation pipes
            AddBox(parent, "SubPumpMotor", new Vector3(0.42f, 0.18f, 0f), new Vector3(0.32f, 0.22f, 0.22f), MatPumpBlue, baseMat);
            AddCylinder(parent, "SupplyRiser", new Vector3(-0.78f, 0.48f, 0.38f), new Vector3(0.05f, 0.32f, 0.05f), MatPvcGrey, baseMat);
            AddCylinder(parent, "DrainRiser", new Vector3(0.78f, 0.48f, -0.38f), new Vector3(0.055f, 0.32f, 0.055f), MatPvcGrey, baseMat);

            // Overhead light arch
            AddBox(parent, "LightMastL", new Vector3(-0.88f, 1.36f, 0f), new Vector3(0.04f, 0.88f, 0.04f), MatMetalLight, baseMat);
            AddBox(parent, "LightMastR", new Vector3(0.88f, 1.36f, 0f), new Vector3(0.04f, 0.88f, 0.04f), MatMetalLight, baseMat);
            AddBox(parent, "LightHood", new Vector3(0f, 1.78f, 0f), new Vector3(1.82f, 0.06f, 0.28f), MatMetalLight, baseMat);
            AddBox(parent, "LightGlow", new Vector3(0f, 1.74f, 0f), new Vector3(1.72f, 0.02f, 0.20f), MatLedGrow, baseMat);

            var foliageGroup = new GameObject("AnimPart");
            foliageGroup.transform.SetParent(parent, false);
            for (int r = -1; r <= 1; r++)
            {
                for (int c = -2; c <= 2; c++)
                {
                    AddBox(foliageGroup.transform, $"DwcPlant_{r}_{c}", new Vector3(c * 0.32f, 1.03f, r * 0.26f), new Vector3(0.19f, 0.16f, 0.19f), (c + r) % 2 == 0 ? MatCropGreen : MatCropLime, baseMat);
                }
            }
        }

        private static void BuildSeedlingTable(Transform parent, Material? baseMat)
        {
            // Concept Art #2.1: Steel propagation bench + dark nursery pots + overhead LED bar
            AddSupportFrame4Post(parent, baseMat, 1.72f, 0.84f, 0.82f, MatMetalDark);
            AddBox(parent, "BenchTop", new Vector3(0f, 0.84f, 0f), new Vector3(1.76f, 0.06f, 0.88f), MatMetalLight, baseMat);
            AddBox(parent, "ArchPostL", new Vector3(-0.80f, 1.24f, 0f), new Vector3(0.045f, 0.78f, 0.045f), MatMetalDark, baseMat);
            AddBox(parent, "ArchPostR", new Vector3(0.80f, 1.24f, 0f), new Vector3(0.045f, 0.78f, 0.045f), MatMetalDark, baseMat);
            AddBox(parent, "ArchBeam", new Vector3(0f, 1.62f, 0f), new Vector3(1.66f, 0.045f, 0.18f), MatMetalLight, baseMat);
            AddBox(parent, "ArchLed", new Vector3(0f, 1.59f, 0f), new Vector3(1.54f, 0.02f, 0.12f), MatLedGrow, baseMat);

            var seedlings = new GameObject("AnimPart");
            seedlings.transform.SetParent(parent, false);
            for (int r = -1; r <= 1; r++)
            {
                for (int c = -3; c <= 3; c++)
                {
                    AddCylinder(parent, $"Pot_{r}_{c}", new Vector3(c * 0.21f, 0.92f, r * 0.23f), new Vector3(0.13f, 0.055f, 0.13f), MatPlasticDark, baseMat);
                    AddBox(seedlings.transform, $"Sprout_{r}_{c}", new Vector3(c * 0.21f, 1.02f, r * 0.23f), new Vector3(0.11f, 0.11f, 0.11f), MatCropGreen, baseMat);
                }
            }
        }

        private static void BuildWaterPumpReservoirUnit(Transform parent, Material? baseMat)
        {
            // Concept Art #1.4: Blue cylindrical pressure/reservoir tank + floor centrifugal pump skid
            AddBox(parent, "SkidBase", new Vector3(0f, 0.05f, 0f), new Vector3(1.06f, 0.10f, 0.86f), MatMetalDark, baseMat);
            AddCylinder(parent, "BlueTank", new Vector3(-0.18f, 0.82f, 0f), new Vector3(0.66f, 0.68f, 0.66f), MatHdpeBlue, baseMat);
            AddCylinder(parent, "TopCap", new Vector3(-0.18f, 1.52f, 0f), new Vector3(0.22f, 0.05f, 0.22f), MatMetalDark, baseMat);

            // External centrifugal motor pump
            AddBox(parent, "PumpMotor", new Vector3(0.32f, 0.22f, 0.12f), new Vector3(0.32f, 0.24f, 0.22f), MatPumpBlue, baseMat);
            AddCylinder(parent, "PumpVolute", new Vector3(0.14f, 0.22f, 0.12f), new Vector3(0.22f, 0.06f, 0.22f), MatPumpBlue, baseMat);
            AddCylinder(parent, "RiserPipe", new Vector3(0.18f, 0.78f, -0.22f), new Vector3(0.055f, 0.56f, 0.055f), MatPvcGrey, baseMat);
        }

        private static void BuildNutrientSolutionTank(Transform parent, Material? baseMat)
        {
            // Concept Art #1.4: Tall white/translucent HDPE tank on 4 steel legs + level sight gauge
            for (int i = 0; i < 4; i++)
            {
                float lx = (i < 2 ? -0.28f : 0.28f);
                float lz = (i % 2 == 0 ? -0.28f : 0.28f);
                AddBox(parent, $"Leg_{i}", new Vector3(lx, 0.16f, lz), new Vector3(0.05f, 0.32f, 0.05f), MatMetalDark, baseMat);
            }
            AddCylinder(parent, "TankBody", new Vector3(0f, 0.96f, 0f), new Vector3(0.76f, 0.66f, 0.76f), MatHdpeWhite, baseMat);
            AddCylinder(parent, "AccentBand", new Vector3(0f, 1.42f, 0f), new Vector3(0.77f, 0.04f, 0.77f), MatAccentTeal, baseMat);
            AddBox(parent, "SightGauge", new Vector3(0f, 0.96f, 0.39f), new Vector3(0.05f, 0.92f, 0.03f), MatAccentTeal, baseMat);
            AddCylinder(parent, "AnimPart", new Vector3(0f, 1.66f, 0f), new Vector3(0.20f, 0.08f, 0.20f), MatPumpBlue, baseMat);
        }

        private static void BuildLedGrowLightGantry(Transform parent, Material? baseMat)
        {
            AddBox(parent, "FootL", new Vector3(-0.82f, 0.03f, 0f), new Vector3(0.14f, 0.06f, 0.48f), MatMetalDark, baseMat);
            AddBox(parent, "FootR", new Vector3(0.82f, 0.03f, 0f), new Vector3(0.14f, 0.06f, 0.48f), MatMetalDark, baseMat);
            AddBox(parent, "MastL", new Vector3(-0.82f, 0.98f, 0f), new Vector3(0.055f, 1.90f, 0.055f), MatMetalDark, baseMat);
            AddBox(parent, "MastR", new Vector3(0.82f, 0.98f, 0f), new Vector3(0.055f, 1.90f, 0.055f), MatMetalDark, baseMat);
            AddBox(parent, "Canopy", new Vector3(0f, 1.90f, 0f), new Vector3(1.74f, 0.07f, 0.44f), MatPlasticWhite, baseMat);
            AddBox(parent, "GlowBar1", new Vector3(0f, 1.86f, 0.11f), new Vector3(1.62f, 0.02f, 0.12f), MatLedGrow, baseMat);
            AddBox(parent, "GlowBar2", new Vector3(0f, 1.86f, -0.11f), new Vector3(1.62f, 0.02f, 0.12f), MatLedGrow, baseMat);
        }

        private static void BuildClimateControllerHvac(Transform parent, Material? baseMat)
        {
            // Concept Art #2.3: Industrial white/grey HVAC cabinet, right circular condenser fan, left digital HMI, green stripe
            AddBox(parent, "SkidL", new Vector3(-0.52f, 0.10f, 0f), new Vector3(0.08f, 0.20f, 0.66f), MatMetalDark, baseMat);
            AddBox(parent, "SkidR", new Vector3(0.52f, 0.10f, 0f), new Vector3(0.08f, 0.20f, 0.66f), MatMetalDark, baseMat);
            AddBox(parent, "Cabinet", new Vector3(0f, 0.82f, 0f), new Vector3(1.32f, 1.24f, 0.68f), MatPlasticWhite, baseMat);
            AddBox(parent, "AccentStripe", new Vector3(0f, 0.34f, 0.345f), new Vector3(1.30f, 0.06f, 0.01f), MatAccentTeal, baseMat);
            AddBox(parent, "AccentStripeTop", new Vector3(0f, 1.38f, 0.345f), new Vector3(1.30f, 0.04f, 0.01f), MatHdpeBlue, baseMat);
            AddBox(parent, "DisplayPanel", new Vector3(-0.36f, 0.96f, 0.345f), new Vector3(0.28f, 0.22f, 0.02f), MatScreenDark, baseMat);
            AddBox(parent, "DisplayGlow", new Vector3(-0.36f, 0.98f, 0.356f), new Vector3(0.20f, 0.10f, 0.005f), MatScreenGreen, baseMat);

            var shroud = AddCylinder(parent, "FanShroud", new Vector3(0.28f, 0.90f, 0.34f), new Vector3(0.68f, 0.03f, 0.68f), MatMetalDark, baseMat);
            shroud.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var rotor = new GameObject("AnimPart");
            rotor.transform.SetParent(parent, false);
            rotor.transform.localPosition = new Vector3(0.28f, 0.90f, 0.365f);
            AddBox(rotor.transform, "BladeH", Vector3.zero, new Vector3(0.56f, 0.09f, 0.02f), MatGalvanized, baseMat);
            AddBox(rotor.transform, "BladeV", Vector3.zero, new Vector3(0.09f, 0.56f, 0.02f), MatGalvanized, baseMat);
        }

        // =========================================================================
        // CATEGORY 2: ORCHARD & FARM EQUIPMENT MODELS (Concept Group 2)
        // =========================================================================

        private static void BuildOrchardPlanter(Transform parent, Material? baseMat)
        {
            AddBox(parent, "CornerFrame", new Vector3(0f, 0.28f, 0f), new Vector3(1.32f, 0.56f, 1.32f), MatMetalDark, baseMat);
            AddBox(parent, "WoodPanels", new Vector3(0f, 0.29f, 0f), new Vector3(1.26f, 0.52f, 1.26f), MatWoodPine, baseMat);
            AddBox(parent, "SoilBed", new Vector3(0f, 0.56f, 0f), new Vector3(1.14f, 0.04f, 1.14f), new MatSpec(new Color(0.26f, 0.19f, 0.12f), 0f, 0.2f), baseMat);
            AddCylinder(parent, "DripRing", new Vector3(0f, 0.59f, 0f), new Vector3(0.76f, 0.015f, 0.76f), MatPvcGrey, baseMat);
            AddCylinder(parent, "Trunk", new Vector3(0f, 1.08f, 0f), new Vector3(0.18f, 0.52f, 0.18f), MatWoodPine, baseMat);

            var canopyObj = new GameObject("AnimPart");
            canopyObj.transform.SetParent(parent, false);
            canopyObj.transform.localPosition = new Vector3(0f, 1.68f, 0f);
            AddBox(canopyObj.transform, "CanopyCore", Vector3.zero, new Vector3(1.00f, 0.72f, 1.00f), MatCropGreen, baseMat);
            AddBox(canopyObj.transform, "CanopyTop", new Vector3(0f, 0.32f, 0f), new Vector3(0.68f, 0.32f, 0.68f), MatCropGreen, baseMat);

            var redFruit = new MatSpec(new Color(0.90f, 0.22f, 0.18f), 0.05f, 0.65f);
            AddBox(canopyObj.transform, "Fruit1", new Vector3(0.36f, -0.08f, 0.50f), new Vector3(0.13f, 0.13f, 0.13f), redFruit, baseMat);
            AddBox(canopyObj.transform, "Fruit2", new Vector3(-0.32f, 0.08f, 0.50f), new Vector3(0.13f, 0.13f, 0.13f), redFruit, baseMat);
            AddBox(canopyObj.transform, "Fruit3", new Vector3(0.10f, -0.14f, -0.50f), new Vector3(0.13f, 0.13f, 0.13f), redFruit, baseMat);
        }

        private static void BuildIrrigationManifold(Transform parent, Material? baseMat)
        {
            AddSupportFrame4Post(parent, baseMat, 0.88f, 0.58f, 1.08f, MatMetalDark);
            AddCylinder(parent, "FilterL", new Vector3(-0.20f, 0.62f, 0f), new Vector3(0.22f, 0.34f, 0.22f), MatHdpeBlue, baseMat);
            AddCylinder(parent, "FilterR", new Vector3(0.20f, 0.62f, 0f), new Vector3(0.22f, 0.34f, 0.22f), MatHdpeBlue, baseMat);
            AddBox(parent, "HeaderPipe", new Vector3(0f, 0.98f, 0f), new Vector3(0.76f, 0.06f, 0.06f), MatPvcGrey, baseMat);
            AddBox(parent, "BoosterPump", new Vector3(0f, 0.20f, 0.12f), new Vector3(0.30f, 0.18f, 0.20f), MatPumpBlue, baseMat);
        }

        private static void BuildFertilizerMixerSkid(Transform parent, Material? baseMat)
        {
            // Concept Art #2.2: Dark steel skid frame + twin blue/yellow chemical tanks + top white PLC dosing box
            AddSupportFrame4Post(parent, baseMat, 1.28f, 0.84f, 1.62f, MatMetalDark);
            AddBox(parent, "BaseTray", new Vector3(0f, 0.18f, 0f), new Vector3(1.22f, 0.08f, 0.78f), MatMetalLight, baseMat);
            AddCylinder(parent, "TankA_Blue", new Vector3(-0.28f, 0.68f, 0f), new Vector3(0.48f, 0.44f, 0.48f), MatHdpeBlue, baseMat);
            AddCylinder(parent, "TankB_Yellow", new Vector3(0.28f, 0.68f, 0f), new Vector3(0.48f, 0.44f, 0.48f), MatHdpeYellow, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(-0.28f, 1.36f, 0.26f), Quaternion.identity);
            AddBox(parent, "DosingManifold", new Vector3(0.28f, 1.34f, 0.22f), new Vector3(0.36f, 0.26f, 0.18f), MatPlasticDark, baseMat);
        }

        private static void BuildOpticalSortingLine(Transform parent, Material? baseMat)
        {
            // Concept Art #2.4: Stainless conveyor bed + central optical scanner bridge + HMI + produce heads
            AddStandardConveyorBed(parent, baseMat, 2.36f);
            AddBox(parent, "ScannerCabinet", new Vector3(0f, 0.62f, 0f), new Vector3(0.68f, 0.96f, 0.86f), MatStainless, baseMat);
            AddBox(parent, "ScannerHood", new Vector3(0f, 1.12f, 0f), new Vector3(0.64f, 0.34f, 0.86f), MatMetalLight, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0f, 1.38f, 0.32f), Quaternion.Euler(18f, 0f, 0f));
            AddStackLight3Color(parent, baseMat, new Vector3(0.28f, 1.29f, -0.32f));

            var produce = new GameObject("AnimPart");
            produce.transform.SetParent(parent, false);
            float[] xs = { -0.82f, -0.52f, 0.52f, 0.84f };
            MatSpec[] mats = { MatCropGreen, MatBerryRed, MatCropLime, MatAccentOrange };
            for (int i = 0; i < xs.Length; i++)
                AddBox(produce.transform, $"Head_{i}", new Vector3(xs[i], StandardBeltHeight + 0.08f, (i % 2 == 0) ? 0.08f : -0.08f), new Vector3(0.18f, 0.15f, 0.18f), mats[i], baseMat);
        }

        private static void BuildAutomatedBaggingBoxingLine(Transform parent, Material? baseMat)
        {
            // Concept Art #2.5: Inline belt + cardboard box on belt + overhead weigher/dispenser + 3-color stack light
            AddStandardConveyorBed(parent, baseMat, 2.16f);
            AddBox(parent, "LowerCabinet", new Vector3(0.18f, 0.44f, 0f), new Vector3(1.10f, 0.68f, 0.72f), MatStainless, baseMat);
            AddBox(parent, "BeltAccentF", new Vector3(0.18f, 0.50f, 0.365f), new Vector3(1.06f, 0.08f, 0.01f), MatAccentOrange, baseMat);
            AddBox(parent, "WeighTower", new Vector3(0.22f, 1.24f, -0.18f), new Vector3(0.56f, 0.68f, 0.44f), MatStainless, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0.22f, 1.26f, 0.10f), Quaternion.identity);
            AddStackLight3Color(parent, baseMat, new Vector3(0.86f, StandardBeltHeight + 0.06f, -0.30f));

            var movingBox = new GameObject("AnimPart");
            movingBox.transform.SetParent(parent, false);
            AddBox(movingBox.transform, "OpenCarton", new Vector3(-0.42f, StandardBeltHeight + 0.15f, 0f), new Vector3(0.42f, 0.28f, 0.36f), MatCardboard, baseMat);
            AddBox(movingBox.transform, "PackedGreen", new Vector3(0.68f, StandardBeltHeight + 0.10f, 0f), new Vector3(0.36f, 0.16f, 0.32f), MatHdpeGreen, baseMat);
        }

        // =========================================================================
        // CATEGORY 3: LIVESTOCK MODELS (Concept Group 3)
        // =========================================================================

        private static void BuildWoodenChickenCoop(Transform parent, Material? baseMat)
        {
            // Concept Art #3.1: Colorful red-barn & pine coop with dark gable roof, mesh run, side 2-tier nest box & hens
            AddBox(parent, "BaseFrame", new Vector3(0.12f, 0.08f, 0f), new Vector3(2.04f, 0.16f, 1.54f), MatWoodDark, baseMat);
            AddBox(parent, "StrawFloor", new Vector3(0.12f, 0.17f, 0f), new Vector3(1.92f, 0.03f, 1.42f), MatStrawGold, baseMat);

            // Timber posts & wire mesh rails
            float[] px = { -0.86f, 0.12f, 1.10f };
            float[] pz = { -0.73f, 0.73f };
            foreach (float x in px)
                foreach (float z in pz)
                    AddBox(parent, $"CoopPost_{x}_{z}", new Vector3(x, 0.72f, z), new Vector3(0.08f, 1.24f, 0.08f), MatWoodPine, baseMat);

            AddBox(parent, "BackWallWood", new Vector3(-0.38f, 0.72f, -0.73f), new Vector3(1.00f, 1.16f, 0.05f), MatBarnRed, baseMat);
            AddBox(parent, "BackWallTrim", new Vector3(-0.38f, 1.24f, -0.71f), new Vector3(1.02f, 0.08f, 0.06f), MatBarnWhite, baseMat);
            AddBox(parent, "MeshScreenF", new Vector3(0.12f, 0.72f, 0.73f), new Vector3(1.96f, 1.06f, 0.02f), MatGalvanized, baseMat);
            AddBox(parent, "MeshScreenR", new Vector3(1.10f, 0.72f, 0f), new Vector3(0.02f, 1.06f, 1.44f), MatGalvanized, baseMat);

            // Pitched gable roof with crisp white fascia
            var roofF = AddBox(parent, "RoofSlopeF", new Vector3(0.12f, 1.52f, 0.42f), new Vector3(2.18f, 0.06f, 0.96f), MatRoofSlate, baseMat);
            roofF.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
            var roofB = AddBox(parent, "RoofSlopeB", new Vector3(0.12f, 1.52f, -0.42f), new Vector3(2.18f, 0.06f, 0.96f), MatRoofSlate, baseMat);
            roofB.transform.localRotation = Quaternion.Euler(-24f, 0f, 0f);

            // Left-side protruding 2-tier wooden nest box with eggs
            AddBox(parent, "SideNestBox", new Vector3(-1.04f, 0.48f, 0f), new Vector3(0.36f, 0.68f, 1.28f), MatBarnRed, baseMat);
            AddBox(parent, "NestRoof", new Vector3(-1.04f, 0.86f, 0f), new Vector3(0.40f, 0.05f, 1.34f), MatRoofSlate, baseMat);

            // Interior bell drinker & hens
            AddCylinder(parent, "DrinkerBase", new Vector3(0.62f, 0.22f, 0.15f), new Vector3(0.24f, 0.03f, 0.24f), MatSafetyRed, baseMat);
            AddCylinder(parent, "DrinkerJug", new Vector3(0.62f, 0.34f, 0.15f), new Vector3(0.16f, 0.11f, 0.16f), MatPlasticWhite, baseMat);

            var flock = new GameObject("AnimPart");
            flock.transform.SetParent(parent, false);
            var henBrown = new MatSpec(new Color(0.80f, 0.44f, 0.18f), 0f, 0.35f);
            Vector3[] henPos = { new(-0.18f, 0.32f, 0.22f), new(0.24f, 0.32f, -0.18f), new(0.74f, 0.32f, -0.24f) };
            _roundMode = true;
            for (int i = 0; i < henPos.Length; i++)
            {
                AddBox(flock.transform, $"Hen_{i}", henPos[i], new Vector3(0.26f, 0.22f, 0.18f), i == 1 ? MatBarnWhite : henBrown, baseMat);
                AddBox(flock.transform, $"HenComb_{i}", henPos[i] + new Vector3(0.10f, 0.14f, 0f), new Vector3(0.06f, 0.06f, 0.05f), MatSafetyRed, baseMat);
                AddBox(flock.transform, $"HenBeak_{i}", henPos[i] + new Vector3(0.15f, 0.07f, 0f), new Vector3(0.06f, 0.04f, 0.04f), MatHazardYellow, baseMat);
            }
            _roundMode = false;
        }

        private static void BuildEggCollectionGradingTable(Transform parent, Material? baseMat)
        {
            // Concept Art #3.2: 2-tier wooden & steel grading stand with brown & white egg trays
            AddSupportFrame4Post(parent, baseMat, 1.32f, 0.74f, 0.72f, MatMetalDark);
            AddBox(parent, "LowerDrawerTray", new Vector3(0f, 0.68f, 0.06f), new Vector3(1.26f, 0.16f, 0.68f), MatGalvanized, baseMat);
            AddBox(parent, "UpperWoodHutch", new Vector3(0f, 1.02f, -0.06f), new Vector3(1.26f, 0.36f, 0.52f), MatWoodPine, baseMat);
            AddBox(parent, "Divider", new Vector3(0f, 1.02f, -0.06f), new Vector3(0.04f, 0.34f, 0.50f), MatWoodPine, baseMat);

            var eggBrown = new MatSpec(new Color(0.86f, 0.66f, 0.46f), 0f, 0.55f);
            for (int i = -4; i <= 4; i++)
            {
                AddBox(parent, $"EggTop_{i}", new Vector3(i * 0.12f, 0.92f, -0.02f), new Vector3(0.07f, 0.08f, 0.07f), eggBrown, baseMat);
                AddBox(parent, $"EggBot_{i}", new Vector3(i * 0.12f, 0.78f, 0.14f), new Vector3(0.07f, 0.08f, 0.07f), i < 0 ? MatPlasticWhite : eggBrown, baseMat);
            }
        }

        private static void BuildDairyCowPen(Transform parent, Material? baseMat)
        {
            // Concrete curb pad + blue comfort rubber mats + golden straw bedding
            AddBox(parent, "CurbPad", new Vector3(0f, 0.06f, 0f), new Vector3(2.64f, 0.12f, 1.78f), MatMetalLight, baseMat);
            AddBox(parent, "ComfortMatL", new Vector3(-0.56f, 0.125f, -0.10f), new Vector3(0.92f, 0.02f, 1.24f), MatRubberMatBlue, baseMat);
            AddBox(parent, "ComfortMatR", new Vector3(0.56f, 0.125f, -0.10f), new Vector3(0.92f, 0.02f, 1.24f), MatRubberMatBlue, baseMat);
            AddBox(parent, "StrawBed", new Vector3(0f, 0.14f, -0.15f), new Vector3(2.26f, 0.03f, 1.04f), MatStrawGold, baseMat);

            // Classic Red & White Barn Back Wall with decorative X-brace trim
            AddBox(parent, "BarnWallBack", new Vector3(0f, 0.72f, -0.85f), new Vector3(2.60f, 1.20f, 0.07f), MatBarnRed, baseMat);
            AddBox(parent, "BarnTrimTop", new Vector3(0f, 1.32f, -0.83f), new Vector3(2.64f, 0.08f, 0.10f), MatBarnWhite, baseMat);
            AddBox(parent, "BarnTrimMid", new Vector3(0f, 0.72f, -0.81f), new Vector3(0.08f, 1.18f, 0.04f), MatBarnWhite, baseMat);
            AddBox(parent, "BarnWallSideL", new Vector3(-1.27f, 0.62f, 0f), new Vector3(0.07f, 1.00f, 1.74f), MatBarnRed, baseMat);
            AddBox(parent, "BarnWallSideR", new Vector3(1.27f, 0.62f, 0f), new Vector3(0.07f, 1.00f, 1.74f), MatBarnRed, baseMat);
            AddBox(parent, "BarnCapSideL", new Vector3(-1.27f, 1.14f, 0f), new Vector3(0.09f, 0.06f, 1.76f), MatBarnWhite, baseMat);
            AddBox(parent, "BarnCapSideR", new Vector3(1.27f, 1.14f, 0f), new Vector3(0.09f, 0.06f, 1.76f), MatBarnWhite, baseMat);

            // Angled Barn Canopy Roof with white fascia & warm barn light
            var roof = AddBox(parent, "BarnRoof", new Vector3(0f, 1.66f, -0.44f), new Vector3(2.74f, 0.07f, 1.05f), MatRoofSlate, baseMat);
            roof.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            AddBox(parent, "RoofFasciaFront", new Vector3(0f, 1.53f, 0.07f), new Vector3(2.74f, 0.08f, 0.05f), MatBarnWhite, baseMat);
            AddBox(parent, "BarnLampHousing", new Vector3(0f, 1.58f, -0.18f), new Vector3(0.32f, 0.05f, 0.18f), MatMetalDark, baseMat);
            AddBox(parent, "BarnLampGlow", new Vector3(0f, 1.55f, -0.18f), new Vector3(0.24f, 0.02f, 0.12f), MatWarmLamp, baseMat);

            // Galvanized Stall Divider Loops + Safety-Yellow Front Headlock Feed Stanchions
            float[] stallX = { -0.98f, 0f, 0.98f };
            for (int i = 0; i < stallX.Length; i++)
            {
                AddBox(parent, $"DividerTop_{i}", new Vector3(stallX[i], 0.94f, -0.18f), new Vector3(0.045f, 0.045f, 1.10f), MatGalvanized, baseMat);
                AddBox(parent, $"DividerPost_{i}", new Vector3(stallX[i], 0.56f, 0.34f), new Vector3(0.05f, 0.84f, 0.05f), MatGalvanized, baseMat);
            }
            AddBox(parent, "StanchionTopRail", new Vector3(0f, 1.04f, 0.80f), new Vector3(2.56f, 0.055f, 0.055f), MatHazardYellow, baseMat);
            AddBox(parent, "StanchionBotRail", new Vector3(0f, 0.44f, 0.80f), new Vector3(2.56f, 0.055f, 0.055f), MatGalvanized, baseMat);
            for (int b = -3; b <= 3; b++)
            {
                if (b == 0) continue;
                var yoke = AddBox(parent, $"YokeBar_{b}", new Vector3(b * 0.34f, 0.74f, 0.80f), new Vector3(0.035f, 0.56f, 0.035f), MatHazardYellow, baseMat);
                yoke.transform.localRotation = Quaternion.Euler(0f, 0f, (b % 2 == 0) ? 10f : -10f);
            }

            // Front Feed Manger (hay + golden grain) + Side Automatic Blue Water Bowl + Overhead Milk Pipeline
            AddBox(parent, "FeedManger", new Vector3(-0.18f, 0.24f, 0.72f), new Vector3(1.86f, 0.24f, 0.28f), MatGalvanized, baseMat);
            AddBox(parent, "MangerGrain", new Vector3(-0.18f, 0.36f, 0.72f), new Vector3(1.74f, 0.06f, 0.20f), MatStrawGold, baseMat);
            AddBox(parent, "WaterBowlBody", new Vector3(1.04f, 0.34f, 0.62f), new Vector3(0.30f, 0.22f, 0.28f), MatHdpeBlue, baseMat);
            AddBox(parent, "WaterBowlSurface", new Vector3(1.04f, 0.44f, 0.62f), new Vector3(0.24f, 0.03f, 0.22f), MatWaterClear, baseMat);
            AddBox(parent, "OverheadMilkLine", new Vector3(0f, 1.38f, 0.15f), new Vector3(2.54f, 0.045f, 0.045f), MatStainless, baseMat);
            AddBox(parent, "MilkDropPipeL", new Vector3(-0.56f, 1.18f, 0.15f), new Vector3(0.03f, 0.40f, 0.03f), MatHdpeBlue, baseMat);
            AddBox(parent, "MilkDropPipeR", new Vector3(0.56f, 1.18f, 0.15f), new Vector3(0.03f, 0.40f, 0.03f), MatHdpeBlue, baseMat);

            // AnimPart: 2 Detailed Multi-Part Holstein Dairy Cows
            var herd = new GameObject("AnimPart");
            herd.transform.SetParent(parent, false);
            BuildHolsteinCow(herd.transform, "CowA", new Vector3(-0.55f, 0.14f, 0.04f), Quaternion.Euler(0f, -90f, 0f), 1.00f, baseMat);
            BuildHolsteinCow(herd.transform, "CowB", new Vector3(0.56f, 0.14f, -0.02f), Quaternion.Euler(0f, -80f, 0f), 0.94f, baseMat);
        }

        private static void BuildHolsteinCow(Transform parent, string name, Vector3 pos, Quaternion rot, float scale, Material? baseMat)
        {
            bool prev = _roundMode; _roundMode = true;
            try { BuildHolsteinCowCore(parent, name, pos, rot, scale, baseMat); }
            finally { _roundMode = prev; }
        }

        private static void BuildHolsteinCowCore(Transform parent, string name, Vector3 pos, Quaternion rot, float scale, Material? baseMat)
        {
            var cow = new GameObject(name);
            cow.transform.SetParent(parent, false);
            cow.transform.localPosition = pos;
            cow.transform.localRotation = rot;
            cow.transform.localScale = Vector3.one * scale;

            // Body & asymmetric Holstein black patches
            AddBox(cow.transform, "Torso", new Vector3(0f, 0.68f, 0f), new Vector3(1.06f, 0.54f, 0.50f), MatCowWhite, baseMat);
            AddBox(cow.transform, "SpotSideL", new Vector3(-0.14f, 0.74f, 0.255f), new Vector3(0.38f, 0.30f, 0.02f), MatCowBlack, baseMat);
            AddBox(cow.transform, "SpotBack", new Vector3(0.18f, 0.94f, -0.06f), new Vector3(0.34f, 0.03f, 0.32f), MatCowBlack, baseMat);
            AddBox(cow.transform, "SpotRump", new Vector3(-0.38f, 0.72f, -0.255f), new Vector3(0.28f, 0.26f, 0.02f), MatCowBlack, baseMat);

            // Neck, Head, Pink Muzzle, Ears, Horns, Red Collar & Yellow Ear Tag
            AddBox(cow.transform, "Neck", new Vector3(0.52f, 0.76f, 0f), new Vector3(0.24f, 0.34f, 0.28f), MatCowBlack, baseMat);
            AddBox(cow.transform, "Collar", new Vector3(0.46f, 0.74f, 0f), new Vector3(0.06f, 0.38f, 0.32f), MatSafetyRed, baseMat);
            var head = new GameObject("HeadGroup");
            head.transform.SetParent(cow.transform, false);
            head.transform.localPosition = new Vector3(0.68f, 0.82f, 0f);
            head.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            AddBox(head.transform, "Skull", Vector3.zero, new Vector3(0.34f, 0.28f, 0.28f), MatCowBlack, baseMat);
            AddBox(head.transform, "Blaze", new Vector3(0.05f, 0.04f, 0f), new Vector3(0.26f, 0.16f, 0.12f), MatCowWhite, baseMat);
            AddBox(head.transform, "Muzzle", new Vector3(0.19f, -0.04f, 0f), new Vector3(0.12f, 0.14f, 0.22f), MatCowPink, baseMat);
            AddBox(head.transform, "EarL", new Vector3(-0.04f, 0.08f, 0.18f), new Vector3(0.07f, 0.06f, 0.13f), MatCowBlack, baseMat);
            AddBox(head.transform, "EarR", new Vector3(-0.04f, 0.08f, -0.18f), new Vector3(0.07f, 0.06f, 0.13f), MatCowBlack, baseMat);
            AddBox(head.transform, "EarTag", new Vector3(-0.04f, 0.04f, 0.22f), new Vector3(0.05f, 0.06f, 0.02f), MatHazardYellow, baseMat);
            AddBox(head.transform, "HornL", new Vector3(-0.02f, 0.16f, 0.10f), new Vector3(0.05f, 0.09f, 0.05f), MatHornCream, baseMat);
            AddBox(head.transform, "HornR", new Vector3(-0.02f, 0.16f, -0.10f), new Vector3(0.05f, 0.09f, 0.05f), MatHornCream, baseMat);

            // Udder & Tail
            AddBox(cow.transform, "Udder", new Vector3(-0.26f, 0.39f, 0f), new Vector3(0.24f, 0.14f, 0.22f), MatCowPink, baseMat);
            var tail = AddBox(cow.transform, "Tail", new Vector3(-0.56f, 0.62f, 0f), new Vector3(0.04f, 0.36f, 0.04f), MatCowWhite, baseMat);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            AddBox(cow.transform, "TailTuft", new Vector3(-0.60f, 0.43f, 0f), new Vector3(0.06f, 0.08f, 0.06f), MatCowBlack, baseMat);

            // 4 Legs + Dark Hooves
            for (int l = 0; l < 4; l++)
            {
                float lx = l < 2 ? -0.38f : 0.38f;
                float lz = l % 2 == 0 ? -0.16f : 0.16f;
                AddBox(cow.transform, $"Leg_{l}", new Vector3(lx, 0.24f, lz), new Vector3(0.11f, 0.40f, 0.11f), l == 2 ? MatCowBlack : MatCowWhite, baseMat);
                AddBox(cow.transform, $"Hoof_{l}", new Vector3(lx, 0.03f, lz), new Vector3(0.12f, 0.06f, 0.12f), MatHoofDark, baseMat);
            }
        }

        private static void BuildBeefCattlePen(Transform parent, Material? baseMat)
        {
            // Ranch Floor + Straw Bedding
            AddBox(parent, "CurbPad", new Vector3(0f, 0.06f, 0f), new Vector3(2.64f, 0.12f, 1.68f), MatWoodDark, baseMat);
            AddBox(parent, "DirtBase", new Vector3(0f, 0.125f, 0f), new Vector3(2.48f, 0.02f, 1.52f), MatMudWarm, baseMat);
            AddBox(parent, "StrawBed", new Vector3(-0.18f, 0.14f, -0.12f), new Vector3(1.88f, 0.03f, 1.12f), MatStrawGold, baseMat);

            // Warm Pine 3-Rail Ranch Corral with Dark Timber Corner Posts & White Rail Caps
            float[] px = { -1.26f, -0.42f, 0.42f, 1.26f };
            float[] pz = { -0.78f, 0.78f };
            foreach (float x in px)
                foreach (float z in pz)
                    AddBox(parent, $"RanchPost_{x}_{z}", new Vector3(x, 0.64f, z), new Vector3(0.09f, 1.16f, 0.09f), MatWoodDark, baseMat);

            float[] railH = { 0.42f, 0.72f, 1.02f };
            foreach (float ry in railH)
            {
                AddBox(parent, $"RailB_{ry}", new Vector3(0f, ry, -0.78f), new Vector3(2.56f, 0.08f, 0.05f), MatWoodPine, baseMat);
                AddBox(parent, $"RailL_{ry}", new Vector3(-1.26f, ry, 0f), new Vector3(0.05f, 0.08f, 1.60f), MatWoodPine, baseMat);
                AddBox(parent, $"RailR_{ry}", new Vector3(1.26f, ry, 0f), new Vector3(0.05f, 0.08f, 1.60f), MatWoodPine, baseMat);
                AddBox(parent, $"FrontGateRail_{ry}", new Vector3(0f, ry, 0.78f), new Vector3(2.52f, 0.075f, 0.045f), ry > 0.9f ? MatBarnWhite : MatWoodPine, baseMat);
            }
            AddBox(parent, "GateLatch", new Vector3(0.42f, 0.76f, 0.81f), new Vector3(0.10f, 0.14f, 0.04f), MatHazardYellow, baseMat);

            // Rear Lean-To Corrugated Shelter Roof
            var shelter = AddBox(parent, "ShelterRoof", new Vector3(0f, 1.56f, -0.34f), new Vector3(2.72f, 0.07f, 1.06f), MatRoofSlate, baseMat);
            shelter.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            AddBox(parent, "ShelterFascia", new Vector3(0f, 1.44f, 0.18f), new Vector3(2.72f, 0.07f, 0.05f), MatBarnRed, baseMat);

            // Corner Hay Rack + Galvanized Side Water Trough
            AddBox(parent, "HayRack", new Vector3(-0.92f, 0.56f, -0.56f), new Vector3(0.56f, 0.52f, 0.34f), MatGalvanized, baseMat);
            AddBox(parent, "HayBale", new Vector3(-0.92f, 0.62f, -0.56f), new Vector3(0.48f, 0.42f, 0.28f), MatStrawGold, baseMat);
            AddBox(parent, "WaterTrough", new Vector3(0.92f, 0.28f, 0.46f), new Vector3(0.56f, 0.28f, 0.34f), MatGalvanized, baseMat);
            AddBox(parent, "WaterSurface", new Vector3(0.92f, 0.41f, 0.46f), new Vector3(0.48f, 0.03f, 0.26f), MatWaterClear, baseMat);

            // AnimPart: 2 Detailed Hereford / Beef Cattle
            var herd = new GameObject("AnimPart");
            herd.transform.SetParent(parent, false);
            BuildHerefordBull(herd.transform, "BullA", new Vector3(-0.34f, 0.14f, 0.06f), Quaternion.Euler(0f, 22f, 0f), 1.04f, MatCattleBrown, baseMat);
            BuildHerefordBull(herd.transform, "SteerB", new Vector3(0.54f, 0.14f, -0.16f), Quaternion.Euler(0f, -155f, 0f), 0.88f, MatCattleTan, baseMat);
        }

        private static void BuildHerefordBull(Transform parent, string name, Vector3 pos, Quaternion rot, float scale, MatSpec coatMat, Material? baseMat)
        {
            bool prev = _roundMode; _roundMode = true;
            try { BuildHerefordBullCore(parent, name, pos, rot, scale, coatMat, baseMat); }
            finally { _roundMode = prev; }
        }

        private static void BuildHerefordBullCore(Transform parent, string name, Vector3 pos, Quaternion rot, float scale, MatSpec coatMat, Material? baseMat)
        {
            var bull = new GameObject(name);
            bull.transform.SetParent(parent, false);
            bull.transform.localPosition = pos;
            bull.transform.localRotation = rot;
            bull.transform.localScale = Vector3.one * scale;

            // Muscular beef torso + crisp Hereford white belly & neck stripe
            AddBox(bull.transform, "Torso", new Vector3(0f, 0.68f, 0f), new Vector3(1.12f, 0.58f, 0.54f), coatMat, baseMat);
            AddBox(bull.transform, "BellyCream", new Vector3(0f, 0.42f, 0f), new Vector3(0.88f, 0.10f, 0.44f), MatCattleCream, baseMat);
            AddBox(bull.transform, "NeckCrest", new Vector3(0.50f, 0.78f, 0f), new Vector3(0.28f, 0.40f, 0.34f), coatMat, baseMat);
            AddBox(bull.transform, "DewlapWhite", new Vector3(0.54f, 0.58f, 0f), new Vector3(0.20f, 0.18f, 0.20f), MatCattleCream, baseMat);

            // White Hereford face, horns, ears, yellow tag & pink nose
            AddBox(bull.transform, "Head", new Vector3(0.72f, 0.80f, 0f), new Vector3(0.32f, 0.30f, 0.30f), MatCattleCream, baseMat);
            AddBox(bull.transform, "Muzzle", new Vector3(0.89f, 0.74f, 0f), new Vector3(0.10f, 0.14f, 0.22f), MatCowPink, baseMat);
            AddBox(bull.transform, "HornL", new Vector3(0.68f, 0.96f, 0.14f), new Vector3(0.06f, 0.11f, 0.08f), MatHornCream, baseMat);
            AddBox(bull.transform, "HornR", new Vector3(0.68f, 0.96f, -0.14f), new Vector3(0.06f, 0.11f, 0.08f), MatHornCream, baseMat);
            AddBox(bull.transform, "EarL", new Vector3(0.64f, 0.85f, 0.19f), new Vector3(0.07f, 0.06f, 0.12f), coatMat, baseMat);
            AddBox(bull.transform, "EarR", new Vector3(0.64f, 0.85f, -0.19f), new Vector3(0.07f, 0.06f, 0.12f), coatMat, baseMat);
            AddBox(bull.transform, "EarTag", new Vector3(0.64f, 0.81f, 0.22f), new Vector3(0.05f, 0.06f, 0.02f), MatHazardYellow, baseMat);

            var tail = AddBox(bull.transform, "Tail", new Vector3(-0.59f, 0.60f, 0f), new Vector3(0.045f, 0.34f, 0.045f), coatMat, baseMat);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, -10f);

            for (int l = 0; l < 4; l++)
            {
                float lx = l < 2 ? -0.40f : 0.40f;
                float lz = l % 2 == 0 ? -0.18f : 0.18f;
                AddBox(bull.transform, $"Leg_{l}", new Vector3(lx, 0.22f, lz), new Vector3(0.13f, 0.38f, 0.13f), coatMat, baseMat);
                AddBox(bull.transform, $"Hoof_{l}", new Vector3(lx, 0.03f, lz), new Vector3(0.14f, 0.06f, 0.14f), MatHoofDark, baseMat);
            }
        }

        private static void BuildPigPen(Transform parent, Material? baseMat)
        {
            // Concrete Slatted Floor + Golden Straw Sleeping Pad (left) + Damp Mud Wallow (back-right)
            AddBox(parent, "ConcretePad", new Vector3(0f, 0.06f, 0f), new Vector3(2.44f, 0.12f, 1.38f), MatMetalLight, baseMat);
            AddBox(parent, "StrawBed", new Vector3(-0.56f, 0.13f, -0.06f), new Vector3(1.16f, 0.03f, 1.12f), MatStrawGold, baseMat);
            AddBox(parent, "MudWallowRim", new Vector3(0.68f, 0.13f, -0.20f), new Vector3(0.84f, 0.04f, 0.72f), MatWoodDark, baseMat);
            AddBox(parent, "MudWallowPool", new Vector3(0.68f, 0.145f, -0.20f), new Vector3(0.74f, 0.03f, 0.62f), MatMudWarm, baseMat);

            // Red & White Barn Corner Posts + Low Galvanized Pig Rails + Hinged Front Swing Gate
            Vector2[] corners = { new(-1.18f, -0.66f), new(1.18f, -0.66f), new(-1.18f, 0.66f), new(1.18f, 0.66f) };
            for (int i = 0; i < corners.Length; i++)
            {
                AddBox(parent, $"PigPost_{i}", new Vector3(corners[i].x, 0.52f, corners[i].y), new Vector3(0.09f, 0.92f, 0.09f), MatBarnRed, baseMat);
                AddBox(parent, $"PigPostCap_{i}", new Vector3(corners[i].x, 0.99f, corners[i].y), new Vector3(0.11f, 0.04f, 0.11f), MatBarnWhite, baseMat);
            }
            AddBox(parent, "BackWallBarn", new Vector3(0f, 0.50f, -0.66f), new Vector3(2.36f, 0.78f, 0.06f), MatBarnRed, baseMat);
            AddBox(parent, "BackWallTrim", new Vector3(0f, 0.89f, -0.66f), new Vector3(2.38f, 0.05f, 0.08f), MatBarnWhite, baseMat);

            // Low twin galvanized guard rails on sides & front gate
            float[] pRails = { 0.28f, 0.52f, 0.76f };
            foreach (float ry in pRails)
            {
                AddBox(parent, $"SideRailL_{ry}", new Vector3(-1.18f, ry, 0f), new Vector3(0.04f, 0.06f, 1.32f), MatGalvanized, baseMat);
                AddBox(parent, $"SideRailR_{ry}", new Vector3(1.18f, ry, 0f), new Vector3(0.04f, 0.06f, 1.32f), MatGalvanized, baseMat);
                AddBox(parent, $"FrontGateRail_{ry}", new Vector3(-0.36f, ry, 0.66f), new Vector3(1.56f, 0.055f, 0.045f), ry > 0.7f ? MatBarnWhite : MatGalvanized, baseMat);
            }
            AddBox(parent, "GatePostMid", new Vector3(0.42f, 0.48f, 0.66f), new Vector3(0.07f, 0.84f, 0.07f), MatBarnRed, baseMat);
            AddBox(parent, "GateLatch", new Vector3(0.42f, 0.68f, 0.70f), new Vector3(0.09f, 0.12f, 0.04f), MatHazardYellow, baseMat);

            // Sleeping Shelter Canopy Roof on Left + Glowing Amber Infrared Heat Lamp
            var pigRoof = AddBox(parent, "PigShelterRoof", new Vector3(-0.60f, 1.32f, -0.18f), new Vector3(1.36f, 0.06f, 1.06f), MatRoofSlate, baseMat);
            pigRoof.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            AddBox(parent, "PigShelterTrim", new Vector3(-0.60f, 1.20f, 0.34f), new Vector3(1.38f, 0.06f, 0.04f), MatBarnWhite, baseMat);
            // Support posts so the half-canopy reads as an intentional lean-to shelter (not a slipped lid)
            AddBox(parent, "PigShelterPostFL", new Vector3(-1.24f, 0.60f, 0.32f), new Vector3(0.07f, 1.20f, 0.07f), MatBarnRed, baseMat);
            AddBox(parent, "PigShelterPostFR", new Vector3(0.04f, 0.60f, 0.32f), new Vector3(0.07f, 1.20f, 0.07f), MatBarnRed, baseMat);
            AddBox(parent, "PigShelterPostBR", new Vector3(0.04f, 0.72f, -0.62f), new Vector3(0.07f, 1.44f, 0.07f), MatBarnRed, baseMat);
            AddCylinder(parent, "HeatLampShade", new Vector3(-0.60f, 1.08f, -0.10f), new Vector3(0.24f, 0.08f, 0.24f), MatSafetyRed, baseMat);
            AddCylinder(parent, "HeatLampBulb", new Vector3(-0.60f, 1.02f, -0.10f), new Vector3(0.14f, 0.05f, 0.14f), MatWarmLamp, baseMat);

            // Stainless Grain Feed Hopper (front-right) + Blue Nipple-Drinker Water Pipe
            AddBox(parent, "PigFeedHopper", new Vector3(0.78f, 0.42f, 0.52f), new Vector3(0.58f, 0.60f, 0.32f), MatStainless, baseMat);
            AddBox(parent, "HopperLid", new Vector3(0.78f, 0.74f, 0.52f), new Vector3(0.60f, 0.04f, 0.34f), MatHdpeYellow, baseMat);
            AddBox(parent, "PigFeedTrough", new Vector3(0.78f, 0.19f, 0.38f), new Vector3(0.54f, 0.12f, 0.22f), MatGrainFeed, baseMat);
            AddCylinder(parent, "WaterPipeDown", new Vector3(1.08f, 0.44f, -0.44f), new Vector3(0.04f, 0.32f, 0.04f), MatHdpeBlue, baseMat);
            AddBox(parent, "DrinkPan", new Vector3(1.02f, 0.20f, -0.44f), new Vector3(0.20f, 0.08f, 0.24f), MatWaterClear, baseMat);

            // AnimPart: 3 Detailed Rosy-Pink Pigs (2 Adults + 1 Piglet)
            var sounder = new GameObject("AnimPart");
            sounder.transform.SetParent(parent, false);
            BuildPigFigure(sounder.transform, "PigAdult1", new Vector3(-0.56f, 0.14f, 0.06f), Quaternion.Euler(0f, 20f, 0f), 1.00f, hasSpot: true, baseMat);
            BuildPigFigure(sounder.transform, "PigAdult2", new Vector3(0.52f, 0.14f, -0.14f), Quaternion.Euler(0f, -125f, 0f), 0.94f, hasSpot: false, baseMat);
            BuildPigFigure(sounder.transform, "Piglet1", new Vector3(0.08f, 0.14f, 0.22f), Quaternion.Euler(0f, 45f, 0f), 0.62f, hasSpot: false, baseMat);
        }

        private static void BuildPigFigure(Transform parent, string name, Vector3 pos, Quaternion rot, float scale, bool hasSpot, Material? baseMat)
        {
            bool prev = _roundMode; _roundMode = true;
            try { BuildPigFigureCore(parent, name, pos, rot, scale, hasSpot, baseMat); }
            finally { _roundMode = prev; }
        }

        private static void BuildPigFigureCore(Transform parent, string name, Vector3 pos, Quaternion rot, float scale, bool hasSpot, Material? baseMat)
        {
            var pig = new GameObject(name);
            pig.transform.SetParent(parent, false);
            pig.transform.localPosition = pos;
            pig.transform.localRotation = rot;
            pig.transform.localScale = Vector3.one * scale;

            // Plump barrel body
            AddBox(pig.transform, "Torso", new Vector3(0f, 0.34f, 0f), new Vector3(0.72f, 0.36f, 0.38f), MatPigPink, baseMat);
            if (hasSpot)
                AddBox(pig.transform, "CuteSpot", new Vector3(-0.10f, 0.42f, 0.195f), new Vector3(0.24f, 0.18f, 0.015f), MatPigPatch, baseMat);

            // Head, protruding flat pink snout, floppy ears & curly tail
            AddBox(pig.transform, "Head", new Vector3(0.40f, 0.37f, 0f), new Vector3(0.24f, 0.26f, 0.26f), MatPigPink, baseMat);
            AddBox(pig.transform, "Snout", new Vector3(0.54f, 0.33f, 0f), new Vector3(0.10f, 0.14f, 0.16f), MatPigSnout, baseMat);
            AddBox(pig.transform, "NostrilL", new Vector3(0.595f, 0.34f, 0.035f), new Vector3(0.015f, 0.035f, 0.03f), MatHoofDark, baseMat);
            AddBox(pig.transform, "NostrilR", new Vector3(0.595f, 0.34f, -0.035f), new Vector3(0.015f, 0.035f, 0.03f), MatHoofDark, baseMat);

            var earL = AddBox(pig.transform, "EarL", new Vector3(0.36f, 0.51f, 0.12f), new Vector3(0.09f, 0.08f, 0.05f), MatPigSnout, baseMat);
            earL.transform.localRotation = Quaternion.Euler(20f, 0f, -20f);
            var earR = AddBox(pig.transform, "EarR", new Vector3(0.36f, 0.51f, -0.12f), new Vector3(0.09f, 0.08f, 0.05f), MatPigSnout, baseMat);
            earR.transform.localRotation = Quaternion.Euler(-20f, 0f, -20f);

            var tail = AddBox(pig.transform, "CurlyTail", new Vector3(-0.39f, 0.40f, 0f), new Vector3(0.07f, 0.08f, 0.04f), MatPigSnout, baseMat);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);

            // 4 Stubby legs with hooves
            for (int l = 0; l < 4; l++)
            {
                float lx = l < 2 ? -0.22f : 0.22f;
                float lz = l % 2 == 0 ? -0.12f : 0.12f;
                AddBox(pig.transform, $"Leg_{l}", new Vector3(lx, 0.12f, lz), new Vector3(0.09f, 0.18f, 0.09f), MatPigPink, baseMat);
                AddBox(pig.transform, $"Hoof_{l}", new Vector3(lx, 0.025f, lz), new Vector3(0.10f, 0.05f, 0.10f), MatHoofDark, baseMat);
            }
        }

        private static void BuildGalvanizedFeedTrough(Transform parent, Material? baseMat)
        {
            // Concept Art #3.3: Galvanized trough on steel legs with top anti-spill rail & golden feed
            AddBox(parent, "LegL", new Vector3(-0.68f, 0.34f, 0f), new Vector3(0.06f, 0.68f, 0.48f), MatGalvanized, baseMat);
            AddBox(parent, "LegR", new Vector3(0.68f, 0.34f, 0f), new Vector3(0.06f, 0.68f, 0.48f), MatGalvanized, baseMat);
            AddBox(parent, "TroughBasin", new Vector3(0f, 0.32f, 0f), new Vector3(1.46f, 0.26f, 0.48f), MatGalvanized, baseMat);
            AddBox(parent, "TopGuardBar", new Vector3(0f, 0.66f, 0f), new Vector3(1.46f, 0.045f, 0.045f), MatPumpBlue, baseMat);
            AddBox(parent, "FeedFill", new Vector3(0f, 0.43f, 0f), new Vector3(1.36f, 0.08f, 0.38f), MatGrainFeed, baseMat);
        }

        private static void BuildAutomaticWatererTrough(Transform parent, Material? baseMat)
        {
            // Combines galvanized livestock water basin + red/white automatic float tower (Concept Art #3.4)
            AddBox(parent, "Basin", new Vector3(0.18f, 0.28f, 0f), new Vector3(0.96f, 0.36f, 0.48f), MatGalvanized, baseMat);
            AddBox(parent, "WaterSurface", new Vector3(0.18f, 0.44f, 0f), new Vector3(0.86f, 0.04f, 0.38f), MatWaterClear, baseMat);
            AddCylinder(parent, "DrinkerPan", new Vector3(-0.46f, 0.14f, 0f), new Vector3(0.42f, 0.06f, 0.42f), new MatSpec(new Color(0.86f, 0.20f, 0.16f), 0.1f, 0.55f), baseMat);
            AddCylinder(parent, "DrinkerTower", new Vector3(-0.46f, 0.48f, 0f), new Vector3(0.30f, 0.30f, 0.30f), MatPlasticWhite, baseMat);
        }

        private static void BuildAutomatedMilkingParlor(Transform parent, Material? baseMat)
        {
            // Concept Art #3.5: 3-bay stainless pipe frame, blue teat clusters, receiver jar & right HMI box
            AddSupportFrame4Post(parent, baseMat, 1.88f, 1.02f, 1.98f, MatStainless);
            AddBox(parent, "TopVacuumLine", new Vector3(0f, 2.02f, 0f), new Vector3(1.96f, 0.06f, 0.06f), MatStainless, baseMat);
            AddCylinder(parent, "ReceiverJar", new Vector3(0.76f, 1.10f, -0.22f), new Vector3(0.26f, 0.36f, 0.26f), MatGlassBottle, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0.96f, 1.24f, 0.18f), Quaternion.Euler(0f, 90f, 0f));

            for (int b = -1; b <= 1; b++)
            {
                float bx = b * 0.52f - 0.16f;
                AddBox(parent, $"StallDivider_{b}", new Vector3(bx + 0.26f, 0.96f, 0f), new Vector3(0.04f, 1.72f, 0.88f), MatStainless, baseMat);
                AddBox(parent, $"ClusterManifold_{b}", new Vector3(bx, 0.88f, 0.12f), new Vector3(0.18f, 0.24f, 0.18f), MatHdpeBlue, baseMat);
                AddCylinder(parent, $"MilkTube_{b}", new Vector3(bx, 1.44f, 0.12f), new Vector3(0.03f, 0.48f, 0.03f), MatHdpeBlue, baseMat);
            }
        }

        private static void BuildBulkMilkCoolingTank(Transform parent, Material? baseMat)
        {
            // Concept Art #3.6: Tall brushed stainless vertical cooling tank on 4 legs + side digital panel
            for (int i = 0; i < 4; i++)
            {
                float lx = i < 2 ? -0.36f : 0.36f;
                float lz = i % 2 == 0 ? -0.36f : 0.36f;
                AddBox(parent, $"Leg_{i}", new Vector3(lx, 0.22f, lz), new Vector3(0.065f, 0.44f, 0.065f), MatStainless, baseMat);
            }
            AddCylinder(parent, "MilkVessel", new Vector3(0f, 1.12f, 0f), new Vector3(1.06f, 0.68f, 1.06f), MatStainless, baseMat);
            AddCylinder(parent, "CoolingBand", new Vector3(0f, 0.90f, 0f), new Vector3(1.07f, 0.06f, 1.07f), MatHdpeBlue, baseMat);
            AddBox(parent, "MilkSightGauge", new Vector3(-0.34f, 1.10f, 0.42f), new Vector3(0.05f, 0.72f, 0.03f), MatMilkWhite, baseMat);
            AddCylinder(parent, "ManwayHatch", new Vector3(-0.18f, 1.82f, 0.14f), new Vector3(0.32f, 0.04f, 0.32f), MatStainless, baseMat);
            AddCylinder(parent, "AnimPart", new Vector3(0.12f, 1.88f, 0f), new Vector3(0.20f, 0.10f, 0.20f), MatPumpBlue, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0.54f, 1.05f, 0.18f), Quaternion.Euler(0f, 75f, 0f));
        }

        private static void BuildBarnVentilationFan(Transform parent, Material? baseMat)
        {
            AddBox(parent, "Housing", new Vector3(0f, 0.75f, 0f), new Vector3(0.98f, 1.46f, 0.58f), MatGalvanized, baseMat);
            var ring = AddCylinder(parent, "FanRing", new Vector3(0f, 0.92f, 0.30f), new Vector3(0.74f, 0.03f, 0.74f), MatMetalDark, baseMat);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var blades = new GameObject("AnimPart");
            blades.transform.SetParent(parent, false);
            blades.transform.localPosition = new Vector3(0f, 0.92f, 0.33f);
            AddBox(blades.transform, "Blade1", Vector3.zero, new Vector3(0.64f, 0.10f, 0.02f), MatStainless, baseMat);
            AddBox(blades.transform, "Blade2", Vector3.zero, new Vector3(0.10f, 0.64f, 0.02f), MatStainless, baseMat);
        }

        // =========================================================================
        // CATEGORY 4: FOOD PROCESSING & INLINE MODULES (Concept Group 4)
        // =========================================================================

        private static void BuildModularConveyorBelt(Transform parent, Material? baseMat)
        {
            // Concept Art #4.1: Clean 2.0m stainless transfer conveyor at Y = 0.85m
            AddStandardConveyorBed(parent, baseMat, 1.96f);
            var movingItems = new GameObject("AnimPart");
            movingItems.transform.SetParent(parent, false);
            AddBox(movingItems.transform, "CrateA", new Vector3(-0.42f, StandardBeltHeight + 0.10f, 0f), new Vector3(0.38f, 0.18f, 0.32f), MatHdpeGreen, baseMat);
            AddBox(movingItems.transform, "CrateAProduce", new Vector3(-0.42f, StandardBeltHeight + 0.20f, 0f), new Vector3(0.30f, 0.06f, 0.24f), MatBerryRed, baseMat);
            AddBox(movingItems.transform, "CrateB", new Vector3(0.42f, StandardBeltHeight + 0.10f, 0f), new Vector3(0.38f, 0.18f, 0.32f), MatAccentOrange, baseMat);
            AddBox(movingItems.transform, "CrateBProduce", new Vector3(0.42f, StandardBeltHeight + 0.20f, 0f), new Vector3(0.30f, 0.06f, 0.24f), MatCropLime, baseMat);
        }

        private static void BuildBubbleVegetableWasher(Transform parent, Material? baseMat)
        {
            // Concept Art #4.2: Rectangular stainless water agitation bath + overhead air-sparge pipe loop
            AddSupportFrame4Post(parent, baseMat, 1.92f, 0.88f, 0.56f, MatStainless);
            AddBox(parent, "WashTank", new Vector3(0f, 0.74f, 0f), new Vector3(1.96f, 0.44f, 0.90f), MatStainless, baseMat);
            AddBox(parent, "TankStripe", new Vector3(0f, 0.64f, 0.455f), new Vector3(1.90f, 0.06f, 0.01f), MatAccentTeal, baseMat);
            AddBox(parent, "AeratedWater", new Vector3(0f, 0.93f, 0f), new Vector3(1.82f, 0.04f, 0.76f), MatWaterClear, baseMat);
            AddBox(parent, "SpargePipeF", new Vector3(0f, 1.12f, 0.32f), new Vector3(1.66f, 0.04f, 0.04f), MatStainless, baseMat);
            AddBox(parent, "SpargePipeB", new Vector3(0f, 1.12f, -0.32f), new Vector3(1.66f, 0.04f, 0.04f), MatStainless, baseMat);
            AddBox(parent, "SpargeRiserL", new Vector3(-0.82f, 1.02f, 0f), new Vector3(0.04f, 0.22f, 0.68f), MatStainless, baseMat);
            AddBox(parent, "SpargeRiserR", new Vector3(0.82f, 1.02f, 0f), new Vector3(0.04f, 0.22f, 0.68f), MatStainless, baseMat);

            var greens = new GameObject("AnimPart");
            greens.transform.SetParent(parent, false);
            MatSpec[] vegColors = { MatCropGreen, MatBerryRed, MatCropLime, MatAccentOrange, MatCropGreen };
            for (int i = -2; i <= 2; i++)
                AddBox(greens.transform, $"FloatVeg_{i}", new Vector3(i * 0.30f, 0.96f, (i % 2 == 0) ? 0.12f : -0.10f), new Vector3(0.18f, 0.09f, 0.16f), vegColors[i + 2], baseMat);
        }

        private static void BuildSanitaryCutterButcheryLine(Transform parent, Material? baseMat)
        {
            // Concept Art #4.3: Stainless inspection/slicing conveyor with blade guard bridge
            AddStandardConveyorBed(parent, baseMat, 1.96f);
            AddBox(parent, "BladeGuardBridge", new Vector3(-0.10f, 1.04f, 0f), new Vector3(0.58f, 0.32f, 0.84f), MatStainless, baseMat);
            AddBox(parent, "SafetyTrimF", new Vector3(-0.10f, 1.18f, 0.425f), new Vector3(0.56f, 0.04f, 0.01f), MatSafetyRed, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(-0.10f, 1.12f, 0.44f), Quaternion.identity);

            var items = new GameObject("AnimPart");
            items.transform.SetParent(parent, false);
            AddBox(items.transform, "Portion1", new Vector3(-0.62f, StandardBeltHeight + 0.06f, 0f), new Vector3(0.24f, 0.10f, 0.22f), MatCropGreen, baseMat);
            AddBox(items.transform, "Portion2", new Vector3(0.56f, StandardBeltHeight + 0.06f, 0f), new Vector3(0.28f, 0.08f, 0.22f), new MatSpec(new Color(0.82f, 0.26f, 0.24f), 0.05f, 0.55f), baseMat);
        }

        private static void BuildColdPressJuicerMixer(Transform parent, Material? baseMat)
        {
            AddSupportFrame4Post(parent, baseMat, 1.42f, 0.86f, 0.82f, MatStainless);
            AddBox(parent, "PressCabinet", new Vector3(0f, 0.56f, 0f), new Vector3(1.38f, 0.72f, 0.82f), MatStainless, baseMat);
            AddBox(parent, "JuiceAccent", new Vector3(0f, 0.50f, 0.415f), new Vector3(1.34f, 0.06f, 0.01f), MatJuiceOrange, baseMat);
            AddCylinder(parent, "PressChamber", new Vector3(-0.24f, 1.18f, 0f), new Vector3(0.58f, 0.28f, 0.58f), MatStainless, baseMat);
            AddBox(parent, "JuiceSight", new Vector3(-0.24f, 1.18f, 0.295f), new Vector3(0.06f, 0.36f, 0.02f), MatJuiceOrange, baseMat);
            AddBox(parent, "FruitHopper", new Vector3(-0.24f, 1.54f, 0f), new Vector3(0.52f, 0.22f, 0.52f), MatAccentOrange, baseMat);
            AddCylinder(parent, "AnimPart", new Vector3(0.32f, 1.12f, 0f), new Vector3(0.36f, 0.22f, 0.36f), MatPumpBlue, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0.36f, 0.74f, 0.42f), Quaternion.identity);
        }

        private static void BuildHtstDairyPasteurizer(Transform parent, Material? baseMat)
        {
            AddBox(parent, "SkidPlatform", new Vector3(0f, 0.08f, 0f), new Vector3(1.74f, 0.16f, 0.92f), MatStainless, baseMat);
            AddCylinder(parent, "BalanceVatL", new Vector3(-0.46f, 0.86f, -0.06f), new Vector3(0.68f, 0.62f, 0.68f), MatStainless, baseMat);
            AddCylinder(parent, "PasteurVatR", new Vector3(0.46f, 0.94f, -0.06f), new Vector3(0.72f, 0.70f, 0.72f), MatStainless, baseMat);
            AddCylinder(parent, "DairyBandL", new Vector3(-0.46f, 1.15f, -0.06f), new Vector3(0.69f, 0.04f, 0.69f), MatHdpeBlue, baseMat);
            AddCylinder(parent, "DairyBandR", new Vector3(0.46f, 1.25f, -0.06f), new Vector3(0.73f, 0.04f, 0.73f), MatHdpeBlue, baseMat);
            AddBox(parent, "MilkLevelWin", new Vector3(-0.46f, 0.86f, 0.29f), new Vector3(0.05f, 0.52f, 0.02f), MatMilkWhite, baseMat);
            AddBox(parent, "HeatExchangerBridge", new Vector3(0f, 1.48f, -0.06f), new Vector3(0.92f, 0.08f, 0.08f), MatBrassValve, baseMat);
            AddCylinder(parent, "AnimPart", new Vector3(0.46f, 1.70f, -0.06f), new Vector3(0.22f, 0.09f, 0.22f), MatPumpBlue, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0f, 1.06f, 0.36f), Quaternion.identity);
            AddStackLight3Color(parent, baseMat, new Vector3(-0.46f, 1.50f, -0.06f));
        }

        private static void BuildRectangularCheeseVat(Transform parent, Material? baseMat)
        {
            // Concept Art #4.5: Rectangular stainless cabinet vat with twin hinged lids & angled front digital panel
            AddBox(parent, "VatBody", new Vector3(0f, 0.56f, 0f), new Vector3(1.58f, 0.96f, 0.98f), MatStainless, baseMat);
            AddBox(parent, "CheeseBand", new Vector3(0f, 0.48f, 0.495f), new Vector3(1.54f, 0.07f, 0.01f), MatCheeseGold, baseMat);
            AddBox(parent, "CurdWindow", new Vector3(-0.36f, 0.76f, 0.495f), new Vector3(0.32f, 0.24f, 0.015f), MatCheeseGold, baseMat);
            var lidL = AddBox(parent, "HingedLidL", new Vector3(-0.36f, 1.08f, -0.04f), new Vector3(0.68f, 0.06f, 0.76f), MatStainless, baseMat);
            lidL.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            var lidR = AddBox(parent, "HingedLidR", new Vector3(0.36f, 1.08f, -0.04f), new Vector3(0.68f, 0.06f, 0.76f), MatStainless, baseMat);
            lidR.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            AddBox(parent, "LidArchBar", new Vector3(0f, 1.18f, -0.04f), new Vector3(1.32f, 0.05f, 0.06f), MatStainless, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0.36f, 0.76f, 0.50f), Quaternion.Euler(-15f, 0f, 0f));
        }

        private static void BuildYogurtFermentationTank(Transform parent, Material? baseMat)
        {
            // Concept Art #4.6: Cylindrical stainless jacketed tank on 4 legs + blue top agitator motor + side panel
            for (int i = 0; i < 4; i++)
            {
                float lx = i < 2 ? -0.34f : 0.34f;
                float lz = i % 2 == 0 ? -0.34f : 0.34f;
                AddBox(parent, $"Leg_{i}", new Vector3(lx, 0.20f, lz), new Vector3(0.06f, 0.40f, 0.06f), MatStainless, baseMat);
            }
            AddCylinder(parent, "FermentTank", new Vector3(-0.06f, 0.96f, 0f), new Vector3(0.98f, 0.58f, 0.98f), MatStainless, baseMat);
            AddCylinder(parent, "CultureBand", new Vector3(-0.06f, 1.18f, 0f), new Vector3(0.99f, 0.05f, 0.99f), MatAccentTeal, baseMat);
            AddBox(parent, "YogurtSight", new Vector3(-0.34f, 0.96f, 0.44f), new Vector3(0.05f, 0.54f, 0.02f), MatMilkWhite, baseMat);
            AddCylinder(parent, "AnimPart", new Vector3(-0.06f, 1.64f, 0f), new Vector3(0.22f, 0.12f, 0.22f), MatPumpBlue, baseMat);
            AddControlPanelHMI(parent, baseMat, new Vector3(0.46f, 0.98f, 0.16f), Quaternion.Euler(0f, 75f, 0f));
        }

        private static void BuildAutomatedBottleFillerLine(Transform parent, Material? baseMat)
        {
            // Concept Art #4.4: 2.4m conveyor with glass bottles (green caps), multi-nozzle bridge, HMI & 3-color stack light
            AddStandardConveyorBed(parent, baseMat, 2.36f);
            AddBox(parent, "FillerCabinet", new Vector3(0.28f, 0.68f, -0.14f), new Vector3(0.92f, 1.24f, 0.56f), MatStainless, baseMat);
            AddBox(parent, "NozzleBridge", new Vector3(0.18f, 1.38f, 0.02f), new Vector3(0.76f, 0.28f, 0.62f), MatStainless, baseMat);
            for (int n = -1; n <= 1; n++)
                AddCylinder(parent, $"Nozzle_{n}", new Vector3(0.18f + n * 0.18f, 1.18f, 0f), new Vector3(0.04f, 0.10f, 0.04f), MatStainless, baseMat);

            AddControlPanelHMI(parent, baseMat, new Vector3(0.56f, 1.18f, 0.20f), Quaternion.identity);
            AddStackLight3Color(parent, baseMat, new Vector3(0.68f, 1.32f, -0.26f));

            var bottles = new GameObject("AnimPart");
            bottles.transform.SetParent(parent, false);
            for (int b = -4; b <= 3; b++)
            {
                float bx = b * 0.22f - 0.10f;
                var fillMat = (b % 3 == 0) ? MatJuiceOrange : MatMilkWhite;
                AddCylinder(bottles.transform, $"Bottle_{b}", new Vector3(bx, StandardBeltHeight + 0.11f, 0f), new Vector3(0.075f, 0.11f, 0.075f), MatGlassBottle, baseMat);
                AddCylinder(bottles.transform, $"Liquid_{b}", new Vector3(bx, StandardBeltHeight + 0.08f, 0f), new Vector3(0.062f, 0.07f, 0.062f), fillMat, baseMat);
                AddCylinder(bottles.transform, $"Cap_{b}", new Vector3(bx, StandardBeltHeight + 0.23f, 0f), new Vector3(0.045f, 0.018f, 0.045f), (b % 3 == 0) ? MatAccentOrange : MatHdpeGreen, baseMat);
            }
        }

        private static void BuildTraySealingLabelingLine(Transform parent, Material? baseMat)
        {
            AddStandardConveyorBed(parent, baseMat, 1.76f);
            AddBox(parent, "SealGantry", new Vector3(0f, 1.12f, 0f), new Vector3(0.68f, 0.52f, 0.84f), MatStainless, baseMat);
            var spool = AddCylinder(parent, "AnimPart", new Vector3(-0.18f, 1.48f, -0.18f), new Vector3(0.32f, 0.08f, 0.32f), MatPlasticWhite, baseMat);
            spool.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddControlPanelHMI(parent, baseMat, new Vector3(0.16f, 1.14f, 0.43f), Quaternion.identity);
            AddStackLight3Color(parent, baseMat, new Vector3(0.28f, 1.38f, -0.28f));
        }

        private static void BuildCompostTumbler(Transform parent, Material? baseMat)
        {
            AddBox(parent, "StandL", new Vector3(-0.52f, 0.48f, 0f), new Vector3(0.07f, 0.96f, 0.68f), MatMetalDark, baseMat);
            AddBox(parent, "StandR", new Vector3(0.52f, 0.48f, 0f), new Vector3(0.07f, 0.96f, 0.68f), MatMetalDark, baseMat);
            AddBox(parent, "BaseBar", new Vector3(0f, 0.06f, 0f), new Vector3(1.10f, 0.06f, 0.64f), MatMetalDark, baseMat);
            var drumGo = AddCylinder(parent, "AnimPart", new Vector3(0f, 0.80f, 0f), new Vector3(0.64f, 0.46f, 0.64f), MatHdpeGreen, baseMat);
            drumGo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        // =========================================================================
        // CATEGORY 5: LOGISTICS LOADING DOCK PORTAL (Concept Group 5 #7)
        // =========================================================================

        private static void BuildLoadingDockPortal(Transform parent, Material? baseMat)
        {
            // Concept Art #5.7: Black/yellow hazard dock arch, inclined roller ramp, safety bollards & scanner kiosk
            AddBox(parent, "DockHousing", new Vector3(0.15f, 1.12f, -0.55f), new Vector3(2.10f, 2.24f, 1.10f), MatMetalDark, baseMat);
            AddBox(parent, "HazardHeader", new Vector3(0.15f, 2.08f, 0.02f), new Vector3(2.06f, 0.22f, 0.06f), MatHazardYellow, baseMat);
            for (int h = -3; h <= 3; h += 2)
                AddBox(parent, $"HazardBand_{h}", new Vector3(0.15f + h * 0.26f, 2.08f, 0.055f), new Vector3(0.14f, 0.20f, 0.01f), MatRubberBelt, baseMat);
            AddBox(parent, "PortalCavity", new Vector3(0.15f, 1.02f, -0.02f), new Vector3(1.66f, 1.72f, 0.12f), MatRubberBelt, baseMat);

            var ramp = AddBox(parent, "InclinedRamp", new Vector3(0.15f, 0.34f, 0.68f), new Vector3(1.38f, 0.10f, 1.62f), MatRubberBelt, baseMat);
            ramp.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
            var rampRailL = AddBox(parent, "RampRailL", new Vector3(-0.56f, 0.39f, 0.68f), new Vector3(0.06f, 0.16f, 1.62f), MatHazardYellow, baseMat);
            rampRailL.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
            var rampRailR = AddBox(parent, "RampRailR", new Vector3(0.86f, 0.39f, 0.68f), new Vector3(0.06f, 0.16f, 1.62f), MatHazardYellow, baseMat);
            rampRailR.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);

            // Safety bollards & left scanner terminal
            AddCylinder(parent, "BollardL", new Vector3(-0.74f, 0.45f, 0.16f), new Vector3(0.12f, 0.45f, 0.12f), MatHazardYellow, baseMat);
            AddCylinder(parent, "BollardR", new Vector3(1.04f, 0.45f, 0.16f), new Vector3(0.12f, 0.45f, 0.12f), MatHazardYellow, baseMat);
            AddBox(parent, "ScannerKiosk", new Vector3(-1.12f, 0.85f, -0.20f), new Vector3(0.24f, 1.70f, 0.24f), MatMetalLight, baseMat);
            AddBox(parent, "KioskScreen", new Vector3(-1.12f, 1.38f, -0.07f), new Vector3(0.16f, 0.22f, 0.02f), MatScreenGlow, baseMat);
        }

        // =========================================================================
        // PRIMITIVES & CACHED PBR MATERIAL BUILDER
        // =========================================================================

        // When true (animal figures), AddBox emits smooth spheres/capsules instead of cubes.
        private static bool _roundMode;

        private static GameObject AddRound(Transform parent, string name, Vector3 pos, Vector3 s, MatSpec spec, Material? baseMat)
        {
            var wrap = new GameObject(name);
            wrap.transform.SetParent(parent, false);
            wrap.transform.localPosition = pos;

            float max = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            float minOther;
            PrimitiveType type = PrimitiveType.Sphere;
            Quaternion r = Quaternion.identity;
            Vector3 ls = s * 1.08f; // spheres are inscribed in the box; grow slightly to keep volume
            if (max == s.y) { minOther = Mathf.Max(s.x, s.z); if (s.y > minOther * 1.6f) { type = PrimitiveType.Capsule; ls = new Vector3(s.x * 1.05f, s.y * 0.5f, s.z * 1.05f); } }
            else if (max == s.x) { minOther = Mathf.Max(s.y, s.z); if (s.x > minOther * 1.6f) { type = PrimitiveType.Capsule; r = Quaternion.Euler(0f, 0f, 90f); ls = new Vector3(s.y * 1.05f, s.x * 0.5f, s.z * 1.05f); } }
            else { minOther = Mathf.Max(s.x, s.y); if (s.z > minOther * 1.6f) { type = PrimitiveType.Capsule; r = Quaternion.Euler(90f, 0f, 0f); ls = new Vector3(s.x * 1.05f, s.z * 0.5f, s.y * 1.05f); } }

            var go = GameObject.CreatePrimitive(type);
            go.name = name + "_Mesh";
            go.transform.SetParent(wrap.transform, false);
            go.transform.localRotation = r;
            go.transform.localScale = ls;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            ApplyMaterial(go, spec, baseMat);
            return wrap;
        }

        private static GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, MatSpec spec, Material? baseMat)
        {
            if (_roundMode)
                return AddRound(parent, name, pos, scale, spec, baseMat);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            ApplyMaterial(go, spec, baseMat);
            return go;
        }

        private static GameObject AddCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, MatSpec spec, Material? baseMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            ApplyMaterial(go, spec, baseMat);
            return go;
        }

        private static bool _loggedShader;

        private static void ApplyMaterial(GameObject go, MatSpec spec, Material? baseMat)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null)
                return;

            int baseId = baseMat != null ? baseMat.GetInstanceID() : 0;
            var key = (baseId, spec);
            if (!MaterialCache.TryGetValue(key, out var mat) || mat == null)
            {
                // Big Ambitions renders with HDRP (Unity.RenderPipelines.HighDefinition.Runtime.dll).
                // Prefer a clean HDRP/Lit material; fall back to cloning the native template.
                Shader? hdrpLit = Shader.Find("HDRP/Lit");
                if (baseMat != null && baseMat.shader != null && baseMat.shader.name == "HDRP/Lit")
                    mat = new Material(baseMat);
                else if (hdrpLit != null)
                    mat = new Material(hdrpLit);
                else
                    mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Standard"));
                mat.name = "AgriMat_" + spec.Color.ToString();

                if (!_loggedShader)
                {
                    _loggedShader = true;
                    Debug.Log("[AgricultureExpansion] Procedural model shader = " + (mat.shader != null ? mat.shader.name : "null")
                        + " (template = " + (baseMat != null && baseMat.shader != null ? baseMat.shader.name : "none") + ")");
                }

                // FIX (black models): previously albedo slots were set to null. In HDRP/ShaderGraph a null
                // albedo binds the shader default, which can be BLACK -> BaseColor * black = black.
                // Albedo slots now get a WHITE texture so _BaseColor tint shows exactly.
                string[] albedoProps = { "_BaseColorMap", "_MainTex", "_BaseMap" };
                for (int i = 0; i < albedoProps.Length; i++)
                    if (mat.HasProperty(albedoProps[i]))
                        mat.SetTexture(albedoProps[i], Texture2D.whiteTexture);

                // Detail/normal/mask maps: remove and disable their keywords so scalar _Metallic/_Smoothness are used.
                string[] clearProps = { "_NormalMap", "_BumpMap", "_MaskMap", "_DetailMap", "_DetailAlbedoMap", "_MetallicGlossMap", "_OcclusionMap", "_SpecGlossMap", "_EmissiveColorMap" };
                for (int i = 0; i < clearProps.Length; i++)
                    if (mat.HasProperty(clearProps[i]))
                        mat.SetTexture(clearProps[i], null);
                string[] kw = { "_NORMALMAP", "_NORMALMAP_TANGENT_SPACE", "_MASKMAP", "_DETAIL_MAP", "_METALLICSPECGLOSSMAP", "_EMISSIVE_COLOR_MAP" };
                for (int i = 0; i < kw.Length; i++)
                    mat.DisableKeyword(kw[i]);
                if (mat.HasProperty("_AORemapMin")) mat.SetFloat("_AORemapMin", 1f);
                if (mat.HasProperty("_AORemapMax")) mat.SetFloat("_AORemapMax", 1f);

                Color col = spec.Color;
                mat.color = col;
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color"))
                    mat.SetColor("_Color", col);

                // Cap metallic: fully metallic surfaces with no baked reflection probe in player buildings render near-black.
                float metallic = Mathf.Min(spec.MetallicByte / 255f, 0.45f);
                float smoothness = spec.SmoothnessByte / 255f;
                if (mat.HasProperty("_Metallic"))
                    mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Glossiness"))
                    mat.SetFloat("_Glossiness", smoothness);

                if (spec.EmissiveByte > 0 && mat.HasProperty("_EmissionColor"))
                {
                    float em = spec.EmissiveByte / 50f;
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", col * em);
                }
                else if (mat.HasProperty("_EmissiveColor"))
                {
                    mat.SetColor("_EmissiveColor", Color.black);
                }
                if (spec.EmissiveByte > 0 && mat.HasProperty("_EmissiveColor"))
                    mat.SetColor("_EmissiveColor", col * (spec.EmissiveByte / 50f) * 100f);

                mat.enableInstancing = true;
                MaterialCache[key] = mat;
            }
            renderer.sharedMaterial = mat;
        }
    }

    /// <summary>
    /// Event-only helper attached to custom equipment prefabs (zero per-frame Update cost).
    /// Immediately hides the native warning icon (!) the instant an item is deleted, packed, or hidden —
    /// works in Farm buildings, regular warehouses, Interior Designer, and Blueprint Creator alike,
    /// and prunes any destroyed controllers from ItemWarningIconManager._activeIcons so UpdatePositions()
    /// never throws NullReferenceException or leaves floating ghost (!) icons.
    /// </summary>
    internal sealed class AgriWarningIconCleaner : MonoBehaviour
    {
        private static readonly FieldInfo? ActiveIconsField =
            typeof(Player.HUD.ItemWarningIcons.ItemWarningIconManager).GetField("_activeIcons", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? HideByIdMethod =
            typeof(Player.HUD.ItemWarningIcons.ItemWarningIconManager).GetMethod("HideWarningIcon", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);
        private static Player.HUD.ItemWarningIcons.ItemWarningIconManager[]? _cachedManagers;
        private static readonly List<int> StaleKeysBuffer = new();

        private ItemController? _ctrl;

        private void Awake() => _ctrl = GetComponent<ItemController>();

        private void OnDisable() => CleanUpWarningIcon();

        private void OnDestroy() => CleanUpWarningIcon();

        private void CleanUpWarningIcon()
        {
            if (_ctrl == null) _ctrl = GetComponent<ItemController>();
            if (_ctrl == null) return;

            try
            {
                // Refresh cached manager list only if unset or if any cached manager was destroyed (scene change)
                bool needFind = _cachedManagers == null || _cachedManagers.Length == 0;
                if (!needFind)
                {
                    for (int i = 0; i < _cachedManagers!.Length; i++)
                    {
                        if (_cachedManagers[i] == null) { needFind = true; break; }
                    }
                }
                if (needFind)
                    _cachedManagers = UnityEngine.Object.FindObjectsOfType<Player.HUD.ItemWarningIcons.ItemWarningIconManager>(true);

                if (_cachedManagers != null)
                {
                    for (int i = 0; i < _cachedManagers.Length; i++)
                    {
                        var wm = _cachedManagers[i];
                        if (wm == null) continue;

                        wm.HideWarningIcon(_ctrl);

                        // Also prune any destroyed ItemController entries so UpdatePositions() never throws NRE
                        if (ActiveIconsField?.GetValue(wm) is Dictionary<int, Player.HUD.ItemWarningIcons.ItemWarningIcon> activeIcons &&
                            activeIcons.Count > 0 && HideByIdMethod != null)
                        {
                            StaleKeysBuffer.Clear();
                            foreach (var kv in activeIcons)
                            {
                                var icon = kv.Value;
                                if (icon == null || icon.linkedItemController == null || !icon.linkedItemController.gameObject.activeInHierarchy)
                                    StaleKeysBuffer.Add(kv.Key);
                            }
                            for (int k = 0; k < StaleKeysBuffer.Count; k++)
                                HideByIdMethod.Invoke(wm, new object[] { StaleKeysBuffer[k] });
                            StaleKeysBuffer.Clear();
                        }
                    }
                }
            }
            catch { }

            FarmWorldController.NotifyItemHiddenOrDestroyed(_ctrl);
        }
    }
}
