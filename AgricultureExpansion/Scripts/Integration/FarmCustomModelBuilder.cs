#nullable enable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Builds distinct, Big-Ambitions-proportioned procedural 3D prefabs for all physical farm equipment
    /// (Hydroponic Racks, Vertical Towers, Tanks, LED Lights, Orchard Planters, Chicken Coops, Cow Stalls,
    /// Livestock Pens, Troughs, Processing Machines, and Compost Tumblers) using native cloned materials
    /// and NavMeshObstacle carving so employees walk cleanly around aisles and stop at access points.
    /// </summary>
    public static class FarmCustomModelBuilder
    {
        private static GameObject? _inactivePrefabHolder;
        private static readonly Dictionary<(int BaseMatId, Color32 Color), Material> MaterialCache = new();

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
        }

        public static GameObject CreateCustomEquipmentPrefab(string equipmentId, GameObject templatePrefab)
        {
            var holder = GetPrefabHolder();
            var root = UnityEngine.Object.Instantiate(templatePrefab, holder, false);
            root.name = "AGRI_Prefab_" + equipmentId;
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

            switch (equipmentId)
            {
                case "hydroponic_rack":
                    BuildHydroponicRack(visualRoot.transform, baseMat, tiers: 2);
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.85f, 0f), new Vector3(1.55f, 1.70f, 0.78f));
                    break;
                case "vertical_rack":
                    BuildHydroponicRack(visualRoot.transform, baseMat, tiers: 4);
                    AddNavObstacle(visualRoot, new Vector3(0f, 1.25f, 0f), new Vector3(1.55f, 2.50f, 0.82f));
                    break;
                case "water_tank":
                    BuildTank(visualRoot.transform, baseMat, new Color(0.16f, 0.56f, 0.88f), new Color(0.78f, 0.84f, 0.88f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.85f, 0f), new Vector3(0.95f, 1.70f, 0.95f));
                    break;
                case "nutrient_tank":
                    BuildTank(visualRoot.transform, baseMat, new Color(0.14f, 0.72f, 0.58f), new Color(0.86f, 0.88f, 0.90f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.85f, 0f), new Vector3(0.90f, 1.70f, 0.90f));
                    break;
                case "led_grow_light":
                    BuildLedGrowLight(visualRoot.transform, baseMat);
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.90f, 0f), new Vector3(1.40f, 1.80f, 0.50f));
                    break;
                case "climate_control":
                case "ventilation_unit":
                    BuildClimateUnit(visualRoot.transform, baseMat, equipmentId == "ventilation_unit");
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.85f, 0f), new Vector3(0.96f, 1.70f, 0.72f));
                    break;
                case "orchard_planter":
                    BuildOrchardPlanter(visualRoot.transform, baseMat);
                    AddNavObstacle(visualRoot, new Vector3(0f, 1.00f, 0f), new Vector3(1.30f, 2.00f, 1.30f));
                    break;
                case "irrigation_system":
                    BuildIrrigationManifold(visualRoot.transform, baseMat);
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.55f, 0f), new Vector3(0.85f, 1.10f, 0.65f));
                    break;
                case "chicken_pen":
                    BuildChickenPen(visualRoot.transform, baseMat);
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.65f, 0f), new Vector3(1.65f, 1.30f, 1.25f));
                    break;
                case "dairy_cow_pen":
                case "livestock_pen":
                    BuildLivestockPen(visualRoot.transform, baseMat, isDairy: equipmentId == "dairy_cow_pen");
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.80f, 0f), new Vector3(2.10f, 1.60f, 1.60f));
                    break;
                case "feed_trough":
                    BuildTrough(visualRoot.transform, baseMat, new Color(0.78f, 0.62f, 0.24f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.35f, 0f), new Vector3(1.35f, 0.70f, 0.55f));
                    break;
                case "water_trough":
                    BuildTrough(visualRoot.transform, baseMat, new Color(0.20f, 0.65f, 0.94f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.35f, 0f), new Vector3(1.35f, 0.70f, 0.55f));
                    break;
                case "milking_machine":
                    BuildProcessingMachine(visualRoot.transform, baseMat, new Color(0.86f, 0.92f, 0.96f), new Color(0.22f, 0.66f, 0.92f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.75f, 0f), new Vector3(1.15f, 1.50f, 0.85f));
                    break;
                case "washing_sorting_station":
                    BuildProcessingMachine(visualRoot.transform, baseMat, new Color(0.76f, 0.86f, 0.90f), new Color(0.24f, 0.74f, 0.82f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.75f, 0f), new Vector3(1.60f, 1.50f, 0.85f));
                    break;
                case "juicer_machine":
                    BuildProcessingMachine(visualRoot.transform, baseMat, new Color(0.86f, 0.88f, 0.90f), new Color(0.95f, 0.56f, 0.14f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.80f, 0f), new Vector3(1.20f, 1.60f, 0.85f));
                    break;
                case "pasteurizer_machine":
                    BuildProcessingMachine(visualRoot.transform, baseMat, new Color(0.88f, 0.90f, 0.93f), new Color(0.18f, 0.52f, 0.88f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.85f, 0f), new Vector3(1.45f, 1.70f, 0.90f));
                    break;
                case "packaging_machine":
                    BuildProcessingMachine(visualRoot.transform, baseMat, new Color(0.82f, 0.84f, 0.87f), new Color(0.32f, 0.74f, 0.42f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.80f, 0f), new Vector3(1.55f, 1.60f, 0.88f));
                    break;
                case "butchery_station":
                    BuildProcessingMachine(visualRoot.transform, baseMat, new Color(0.85f, 0.87f, 0.90f), new Color(0.78f, 0.24f, 0.24f));
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.75f, 0f), new Vector3(1.50f, 1.50f, 0.85f));
                    break;
                case "compost_bin":
                    BuildCompostTumbler(visualRoot.transform, baseMat);
                    AddNavObstacle(visualRoot, new Vector3(0f, 0.65f, 0f), new Vector3(1.10f, 1.30f, 0.85f));
                    break;
            }

            return root;
        }

        private static void BuildHydroponicRack(Transform parent, Material? baseMat, int tiers)
        {
            var steel = new Color(0.78f, 0.82f, 0.86f);
            var tray = new Color(0.92f, 0.94f, 0.96f);
            var water = new Color(0.18f, 0.64f, 0.88f);
            var plant = new Color(0.24f, 0.74f, 0.30f);
            var led = new Color(0.88f, 0.52f, 0.96f);

            float height = 0.55f + tiers * 0.48f;
            AddBox(parent, "PostFL", new Vector3(-0.70f, height * 0.5f, 0.30f), new Vector3(0.06f, height, 0.06f), steel, baseMat);
            AddBox(parent, "PostFR", new Vector3(0.70f, height * 0.5f, 0.30f), new Vector3(0.06f, height, 0.06f), steel, baseMat);
            AddBox(parent, "PostBL", new Vector3(-0.70f, height * 0.5f, -0.30f), new Vector3(0.06f, height, 0.06f), steel, baseMat);
            AddBox(parent, "PostBR", new Vector3(0.70f, height * 0.5f, -0.30f), new Vector3(0.06f, height, 0.06f), steel, baseMat);

            // Base reservoir
            AddBox(parent, "Reservoir", new Vector3(0f, 0.16f, 0f), new Vector3(1.36f, 0.28f, 0.60f), water, baseMat);

            var foliageGroup = new GameObject("AnimPart");
            foliageGroup.transform.SetParent(parent, false);

            for (int t = 0; t < tiers; t++)
            {
                float y = 0.48f + t * 0.46f;
                AddBox(parent, $"Tray_{t}", new Vector3(0f, y, 0f), new Vector3(1.38f, 0.09f, 0.58f), tray, baseMat);
                AddBox(parent, $"LedBar_{t}", new Vector3(0f, y + 0.36f, 0f), new Vector3(1.30f, 0.04f, 0.14f), led, baseMat);

                for (int c = -2; c <= 2; c++)
                {
                    AddBox(foliageGroup.transform, $"Crop_{t}_{c}", new Vector3(c * 0.25f, y + 0.13f, 0f), new Vector3(0.18f, 0.16f, 0.36f), plant, baseMat);
                }
            }
        }

        private static void BuildTank(Transform parent, Material? baseMat, Color tankColor, Color frameColor)
        {
            AddBox(parent, "Base", new Vector3(0f, 0.10f, 0f), new Vector3(0.88f, 0.20f, 0.88f), frameColor, baseMat);
            AddCylinder(parent, "TankBody", new Vector3(0f, 0.85f, 0f), new Vector3(0.76f, 0.68f, 0.76f), tankColor, baseMat);
            AddCylinder(parent, "AnimPart", new Vector3(0f, 1.58f, 0f), new Vector3(0.24f, 0.10f, 0.24f), frameColor, baseMat);
        }

        private static void BuildLedGrowLight(Transform parent, Material? baseMat)
        {
            var steel = new Color(0.24f, 0.28f, 0.32f);
            var glow = new Color(0.92f, 0.62f, 0.98f);
            AddBox(parent, "PoleL", new Vector3(-0.62f, 0.95f, 0f), new Vector3(0.06f, 1.90f, 0.06f), steel, baseMat);
            AddBox(parent, "PoleR", new Vector3(0.62f, 0.95f, 0f), new Vector3(0.06f, 1.90f, 0.06f), steel, baseMat);
            AddBox(parent, "Panel", new Vector3(0f, 1.88f, 0f), new Vector3(1.32f, 0.08f, 0.42f), glow, baseMat);
        }

        private static void BuildClimateUnit(Transform parent, Material? baseMat, bool isFan)
        {
            var body = new Color(0.84f, 0.87f, 0.90f);
            var dark = new Color(0.20f, 0.24f, 0.28f);
            var accent = isFan ? new Color(0.28f, 0.72f, 0.56f) : new Color(0.22f, 0.62f, 0.92f);
            AddBox(parent, "Housing", new Vector3(0f, 0.78f, 0f), new Vector3(0.88f, 1.56f, 0.64f), body, baseMat);
            AddBox(parent, "Vent", new Vector3(0f, 1.05f, 0.33f), new Vector3(0.62f, 0.62f, 0.04f), dark, baseMat);
            AddBox(parent, "AnimPart", new Vector3(0f, 1.05f, 0.36f), new Vector3(0.52f, 0.10f, 0.03f), accent, baseMat);
        }

        private static void BuildOrchardPlanter(Transform parent, Material? baseMat)
        {
            var wood = new Color(0.52f, 0.34f, 0.18f);
            var soil = new Color(0.28f, 0.20f, 0.13f);
            var trunk = new Color(0.42f, 0.28f, 0.16f);
            var canopy = new Color(0.22f, 0.64f, 0.24f);
            var fruit = new Color(0.90f, 0.24f, 0.20f);

            AddBox(parent, "PlanterBox", new Vector3(0f, 0.26f, 0f), new Vector3(1.20f, 0.52f, 1.20f), wood, baseMat);
            AddBox(parent, "Soil", new Vector3(0f, 0.53f, 0f), new Vector3(1.08f, 0.04f, 1.08f), soil, baseMat);
            AddCylinder(parent, "Trunk", new Vector3(0f, 1.05f, 0f), new Vector3(0.18f, 0.55f, 0.18f), trunk, baseMat);

            var canopyObj = new GameObject("AnimPart");
            canopyObj.transform.SetParent(parent, false);
            canopyObj.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            AddBox(canopyObj.transform, "Leaves", Vector3.zero, new Vector3(0.95f, 0.75f, 0.95f), canopy, baseMat);
            AddBox(canopyObj.transform, "Fruit1", new Vector3(0.32f, -0.10f, 0.48f), new Vector3(0.14f, 0.14f, 0.14f), fruit, baseMat);
            AddBox(canopyObj.transform, "Fruit2", new Vector3(-0.30f, 0.08f, 0.48f), new Vector3(0.14f, 0.14f, 0.14f), fruit, baseMat);
        }

        private static void BuildIrrigationManifold(Transform parent, Material? baseMat)
        {
            var steel = new Color(0.28f, 0.34f, 0.40f);
            var blue = new Color(0.16f, 0.62f, 0.92f);
            AddBox(parent, "Base", new Vector3(0f, 0.25f, 0f), new Vector3(0.75f, 0.50f, 0.55f), steel, baseMat);
            AddCylinder(parent, "Pump", new Vector3(0f, 0.68f, 0f), new Vector3(0.28f, 0.24f, 0.28f), blue, baseMat);
        }

        private static void BuildChickenPen(Transform parent, Material? baseMat)
        {
            var wood = new Color(0.64f, 0.44f, 0.24f);
            var bedding = new Color(0.84f, 0.74f, 0.42f);
            var white = new Color(0.95f, 0.94f, 0.90f);
            var comb = new Color(0.88f, 0.20f, 0.18f);

            AddBox(parent, "Floor", new Vector3(0f, 0.08f, 0f), new Vector3(1.56f, 0.16f, 1.16f), bedding, baseMat);
            AddBox(parent, "NestBox", new Vector3(-0.56f, 0.42f, 0f), new Vector3(0.38f, 0.56f, 1.08f), wood, baseMat);
            AddBox(parent, "RailF", new Vector3(0f, 0.52f, 0.56f), new Vector3(1.56f, 0.10f, 0.06f), wood, baseMat);
            AddBox(parent, "RailB", new Vector3(0f, 0.52f, -0.56f), new Vector3(1.56f, 0.10f, 0.06f), wood, baseMat);
            AddBox(parent, "RailR", new Vector3(0.76f, 0.52f, 0f), new Vector3(0.06f, 0.10f, 1.16f), wood, baseMat);

            var flock = new GameObject("AnimPart");
            flock.transform.SetParent(parent, false);
            AddBox(flock.transform, "Hen1", new Vector3(0.12f, 0.30f, 0.18f), new Vector3(0.26f, 0.24f, 0.20f), white, baseMat);
            AddBox(flock.transform, "Hen1Comb", new Vector3(0.22f, 0.44f, 0.18f), new Vector3(0.06f, 0.06f, 0.06f), comb, baseMat);
            AddBox(flock.transform, "Hen2", new Vector3(0.38f, 0.30f, -0.22f), new Vector3(0.26f, 0.24f, 0.20f), white, baseMat);
        }

        private static void BuildLivestockPen(Transform parent, Material? baseMat, bool isDairy)
        {
            var wood = new Color(0.54f, 0.36f, 0.20f);
            var straw = new Color(0.82f, 0.72f, 0.38f);
            var animalColor = isDairy ? new Color(0.92f, 0.92f, 0.92f) : new Color(0.76f, 0.52f, 0.44f);
            var spot = new Color(0.16f, 0.16f, 0.18f);

            AddBox(parent, "Floor", new Vector3(0f, 0.06f, 0f), new Vector3(2.00f, 0.12f, 1.50f), straw, baseMat);
            AddBox(parent, "FenceL", new Vector3(-0.98f, 0.55f, 0f), new Vector3(0.08f, 0.96f, 1.50f), wood, baseMat);
            AddBox(parent, "FenceR", new Vector3(0.98f, 0.55f, 0f), new Vector3(0.08f, 0.96f, 1.50f), wood, baseMat);
            AddBox(parent, "FenceB", new Vector3(0f, 0.55f, -0.72f), new Vector3(2.00f, 0.96f, 0.08f), wood, baseMat);

            var animal = new GameObject("AnimPart");
            animal.transform.SetParent(parent, false);
            AddBox(animal.transform, "Body", new Vector3(0f, 0.72f, 0f), new Vector3(1.10f, 0.62f, 0.56f), animalColor, baseMat);
            AddBox(animal.transform, "Head", new Vector3(0.66f, 0.88f, 0f), new Vector3(0.34f, 0.32f, 0.32f), isDairy ? spot : animalColor, baseMat);
            if (isDairy)
                AddBox(animal.transform, "Spot", new Vector3(-0.15f, 0.78f, 0.29f), new Vector3(0.36f, 0.28f, 0.02f), spot, baseMat);
        }

        private static void BuildTrough(Transform parent, Material? baseMat, Color fillColor)
        {
            var metal = new Color(0.68f, 0.72f, 0.76f);
            AddBox(parent, "Basin", new Vector3(0f, 0.28f, 0f), new Vector3(1.28f, 0.38f, 0.48f), metal, baseMat);
            AddBox(parent, "Fill", new Vector3(0f, 0.44f, 0f), new Vector3(1.16f, 0.10f, 0.38f), fillColor, baseMat);
        }

        private static void BuildProcessingMachine(Transform parent, Material? baseMat, Color bodyColor, Color accentColor)
        {
            var dark = new Color(0.18f, 0.22f, 0.26f);
            AddBox(parent, "Chassis", new Vector3(0f, 0.52f, 0f), new Vector3(1.36f, 1.04f, 0.78f), bodyColor, baseMat);
            AddBox(parent, "Hopper", new Vector3(-0.34f, 1.24f, 0f), new Vector3(0.46f, 0.42f, 0.46f), accentColor, baseMat);
            AddBox(parent, "ControlPanel", new Vector3(0.36f, 1.18f, 0.34f), new Vector3(0.36f, 0.26f, 0.06f), dark, baseMat);
            AddCylinder(parent, "AnimPart", new Vector3(0.28f, 1.14f, 0f), new Vector3(0.32f, 0.16f, 0.32f), accentColor, baseMat);
        }

        private static void BuildCompostTumbler(Transform parent, Material? baseMat)
        {
            var frame = new Color(0.28f, 0.30f, 0.34f);
            var drum = new Color(0.22f, 0.48f, 0.26f);
            AddBox(parent, "StandL", new Vector3(-0.46f, 0.45f, 0f), new Vector3(0.08f, 0.90f, 0.62f), frame, baseMat);
            AddBox(parent, "StandR", new Vector3(0.46f, 0.45f, 0f), new Vector3(0.08f, 0.90f, 0.62f), frame, baseMat);
            var drumGo = AddCylinder(parent, "AnimPart", new Vector3(0f, 0.76f, 0f), new Vector3(0.58f, 0.42f, 0.58f), drum, baseMat);
            drumGo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private static void AddNavObstacle(GameObject target, Vector3 center, Vector3 size)
        {
            var obs = target.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = center;
            obs.size = size;
            obs.carving = true;
            obs.carveOnlyStationary = true;
        }

        private static GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, Material? baseMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            ApplyColor(go, color, baseMat);
            return go;
        }

        private static GameObject AddCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, Material? baseMat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            ApplyColor(go, color, baseMat);
            return go;
        }

        private static void ApplyColor(GameObject go, Color color, Material? baseMat)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null)
                return;

            int baseId = baseMat != null ? baseMat.GetInstanceID() : 0;
            var key = (baseId, (Color32)color);
            if (!MaterialCache.TryGetValue(key, out var mat) || mat == null)
            {
                mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Standard"));
                mat.color = color;
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", color);
                MaterialCache[key] = mat;
            }
            renderer.sharedMaterial = mat;
        }
    }
}
