#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Core;
using AgricultureExpansion.Models;
using AgricultureExpansion.Production;
using AgricultureExpansion.Utilities;
using BigAmbitions.Items;
using Helpers;
using Player.HUD.ItemWarningIcons;
using UnityEngine;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Native Big Ambitions FurnitureRequirement implementation so placed agricultural equipment
    /// automatically displays the game's built-in red exclamation warning icon (!) and dark
    /// "Missing Requirements" hover tooltip whenever required production-line connections are missing.
    /// </summary>
    public sealed class AgriProductionLineRequirement : FurnitureRequirement
    {
        public AgriRequirementKind RequirementKind;

        private static float _lastCacheUnscaledTime = -10f;
        private static bool _hasCachedSnapshot;
        private static bool _lastScanUsedSceneFind;
        private static int _lastControllerCount = -1;
        private static readonly List<PlacedStationSnapshot> CachedLiveSnapshot = new();
        private static readonly Dictionary<ItemInstance, string> CachedInstanceToId = new();
        private static readonly Dictionary<string, string> CachedStringIdToLiveId = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, StationConnectionFlags> CachedFlagsById = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, (bool Valid, string EquipmentId, StationKind Kind)> ItemResolutionCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<AgriProductionLineRequirement> CreatedRequirements = new();

        public static AgriProductionLineRequirement Create(AgriRequirementKind kind, string locKey)
        {
            var req = CreateInstance<AgriProductionLineRequirement>();
            req.RequirementKind = kind;
            req.localizationKey = locKey;
            req.localizationArguments = Array.Empty<string>();
            req.showIfMet = false;
            req.hideFlags = HideFlags.HideAndDontSave;
            CreatedRequirements.Add(req);
            return req;
        }

        public static void InvalidateCache()
        {
            _lastCacheUnscaledTime = -10f;
            _hasCachedSnapshot = false;
            _lastScanUsedSceneFind = false;
            _lastControllerCount = -1;
            CachedLiveSnapshot.Clear();
            CachedInstanceToId.Clear();
            CachedStringIdToLiveId.Clear();
            CachedFlagsById.Clear();
        }

        public static void CleanupAll()
        {
            InvalidateCache();
            ItemResolutionCache.Clear();
            for (int i = 0; i < CreatedRequirements.Count; i++)
            {
                if (CreatedRequirements[i] != null)
                    Destroy(CreatedRequirements[i]);
            }
            CreatedRequirements.Clear();
        }

        public static List<FurnitureRequirement> BuildRequirementsForEquipment(string equipmentId)
        {
            var list = new List<FurnitureRequirement>();
            switch (equipmentId)
            {
                case "hydroponic_rack":
                case "vertical_rack":
                case "dwc_table":
                case "seedling_table":
                case "orchard_planter":
                    list.Add(Create(AgriRequirementKind.WaterSupply, "agrifarm.req.connect_water"));
                    list.Add(Create(AgriRequirementKind.NutrientSupply, "agrifarm.req.connect_nutrient"));
                    break;

                case "dairy_cow_pen":
                    list.Add(Create(AgriRequirementKind.WaterTrough, "agrifarm.req.connect_water_trough"));
                    list.Add(Create(AgriRequirementKind.FeedTrough, "agrifarm.req.connect_feed_trough"));
                    list.Add(Create(AgriRequirementKind.MilkingStation, "agrifarm.req.connect_milking"));
                    break;

                case "livestock_pen":
                case "pig_pen":
                    list.Add(Create(AgriRequirementKind.WaterTrough, "agrifarm.req.connect_water_trough"));
                    list.Add(Create(AgriRequirementKind.FeedTrough, "agrifarm.req.connect_feed_trough"));
                    list.Add(Create(AgriRequirementKind.ButcheryStation, "agrifarm.req.connect_butchery"));
                    break;

                case "chicken_pen":
                    list.Add(Create(AgriRequirementKind.WaterTrough, "agrifarm.req.connect_water_trough"));
                    list.Add(Create(AgriRequirementKind.FeedTrough, "agrifarm.req.connect_feed_trough"));
                    break;

                case "vegetable_washer":
                case "washing_sorting_station":
                    list.Add(Create(AgriRequirementKind.WasherWaterOrUpstream, "agrifarm.req.connect_washer_line"));
                    break;

                case "bagging_machine":
                case "juicer_machine":
                case "pasteurizer_machine":
                case "cheese_vat":
                case "yogurt_tank":
                case "bottle_filler":
                case "packaging_machine":
                case "butchery_station":
                case "egg_collection_table":
                    list.Add(Create(AgriRequirementKind.ProcessingLineConnection, "agrifarm.req.connect_processing_line"));
                    break;

                case "compost_bin":
                    list.Add(Create(AgriRequirementKind.CompostConnection, "agrifarm.req.connect_compost"));
                    break;
            }
            return list;
        }

        public override bool IsRequirementMet(ItemInstance itemInstance)
        {
            if (!Plugin.AgriModSettings.RequireConnectedProductionLines || itemInstance == null)
                return true;

            var config = FarmConfigLoader.GetCached();
            if (config == null)
                return true;

            RefreshLiveSnapshotIfNeeded(config, forceSceneScan: false);

            string? targetId = ResolveCachedLiveId(itemInstance, config);

            // Fast path: reuse batch-evaluated connection flags computed once per building snapshot (O(1) lookup)
            if (!string.IsNullOrEmpty(targetId))
            {
                if (CachedFlagsById.TryGetValue(targetId!, out var cachedFlags))
                    return ProductionLineService.EvaluateRequirementFlags(RequirementKind, cachedFlags);

                if (!ProductionLineService.EvaluateItemClusterConnections(targetId!, CachedLiveSnapshot, config, out cachedFlags))
                    return true;
                CachedFlagsById[targetId!] = cachedFlags;
                return ProductionLineService.EvaluateRequirementFlags(RequirementKind, cachedFlags);
            }

            // If we are inside a live building (BuildingManager exists) and the item is not in the live
            // snapshot (e.g., ghost/preview item currently being dragged or edited), skip expensive scene
            // scans and return true so in-game placement/edit mode stays smooth with zero FPS drop!
            if (BuildingManager.Instance != null)
                return true;

            // Blueprint Creator / offline fallback only: avoid repeating scene scans within the cache window
            if (!_lastScanUsedSceneFind)
            {
                RefreshLiveSnapshotIfNeeded(config, forceSceneScan: true);
                targetId = ResolveCachedLiveId(itemInstance, config);
                if (!string.IsNullOrEmpty(targetId) && CachedFlagsById.TryGetValue(targetId!, out var scannedFlags))
                    return ProductionLineService.EvaluateRequirementFlags(RequirementKind, scannedFlags);
            }

            return true;
        }

        private static string? ResolveCachedLiveId(ItemInstance itemInstance, FarmConfigDatabase config)
        {
            if (CachedInstanceToId.TryGetValue(itemInstance, out var mappedId))
                return mappedId;

            if (!string.IsNullOrEmpty(itemInstance.id) &&
                CachedStringIdToLiveId.TryGetValue(itemInstance.id, out var byStrId))
            {
                return byStrId;
            }

            // Position-based fallback for Blueprint Creator / Interior Designer clones where
            // ItemInstance references differ or ItemInstance.id is empty.
            if (!string.IsNullOrEmpty(itemInstance.itemName) &&
                TryResolveEquipmentIdAndKind(itemInstance.itemName, config, out var eqId, out _))
            {
                float tx = itemInstance.position.x;
                float tz = itemInstance.position.z;
                string? bestId = null;
                float bestDistSq = 0.55f * 0.55f;

                for (int i = 0; i < CachedLiveSnapshot.Count; i++)
                {
                    var snap = CachedLiveSnapshot[i];
                    if (!string.Equals(snap.EquipmentId, eqId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    float dx = snap.PositionX - tx;
                    float dz = snap.PositionZ - tz;
                    float dSq = dx * dx + dz * dz;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestId = snap.InstanceId;
                    }
                }

                if (!string.IsNullOrEmpty(bestId))
                    return bestId;
            }

            return null;
        }

        public static bool EvaluateFlags(AgriRequirementKind kind, in StationConnectionFlags flags)
            => ProductionLineService.EvaluateRequirementFlags(kind, flags);

        private static void RefreshLiveSnapshotIfNeeded(FarmConfigDatabase config, bool forceSceneScan)
        {
            var bm = BuildingManager.Instance;
            if (!forceSceneScan && _hasCachedSnapshot)
            {
                // In live City / Farm interiors, keep the cached connection graph valid indefinitely
                // until FarmWorldController explicitly calls InvalidateCache() on enter/exit/layout change
                // or the building's item controller count changes. This eliminates the 1.0s periodic O(N^2) rebuild spike.
                if (bm != null)
                {
                    int curCount = bm.allItemControllers != null ? bm.allItemControllers.Count : 0;
                    if (curCount == _lastControllerCount)
                        return;
                }
                else if (Time.unscaledTime - _lastCacheUnscaledTime < 1.0f)
                {
                    return;
                }
            }

            using var _pm = FarmPerfDiagnostics.MarkerRequirementEval.Auto();
            using var _sw = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.RequirementEval);

            _lastCacheUnscaledTime = Time.unscaledTime;
            _hasCachedSnapshot = true;
            CachedLiveSnapshot.Clear();
            CachedInstanceToId.Clear();
            CachedStringIdToLiveId.Clear();
            CachedFlagsById.Clear();

            try
            {
                // ALWAYS prefer Big Ambitions' own BuildingManager.Instance.allItemControllers (O(N) in current
                // building, zero FindObjectsOfType scene-scan overhead!) even when paused / in-game edit mode!
                // Only fall back to FindObjectsOfType when BuildingManager is absent (Blueprint Creator).
                IReadOnlyList<ItemController>? controllers = (!forceSceneScan && bm != null)
                    ? bm.allItemControllers
                    : null;

                if (controllers == null || controllers.Count == 0)
                {
                    if (bm == null || forceSceneScan)
                    {
                        controllers = UnityEngine.Object.FindObjectsOfType<ItemController>();
                        _lastScanUsedSceneFind = true;
                        _lastControllerCount = -1;
                    }
                    else
                    {
                        _lastScanUsedSceneFind = false;
                        _lastControllerCount = 0;
                        return;
                    }
                }
                else
                {
                    _lastScanUsedSceneFind = false;
                    _lastControllerCount = controllers.Count;
                }

                for (int i = 0; i < controllers.Count; i++)
                {
                    var ic = controllers[i];
                    if (ic == null || !ic.gameObject.activeInHierarchy)
                        continue;

                    string? resolvedName = !string.IsNullOrEmpty(ic.ItemInstance?.itemName)
                        ? ic.ItemInstance!.itemName
                        : ic.itemName;
                    if (string.IsNullOrEmpty(resolvedName))
                        continue;

                    if (!TryResolveEquipmentIdAndKind(resolvedName!, config, out var eqId, out var kind))
                        continue;

                    // Always use a guaranteed-unique Unity instance ID so Blueprint Creator / Designer items
                    // with empty or duplicate ItemInstance.id values never collide in the snapshot dictionary.
                    string liveId = $"live_{ic.GetInstanceID()}";

                    var pos = ic.transform.position;
                    float rotY = ic.transform.eulerAngles.y;

                    CachedLiveSnapshot.Add(new PlacedStationSnapshot
                    {
                        InstanceId = liveId,
                        EquipmentId = eqId,
                        Kind = kind,
                        HasWorldTransform = true,
                        PositionX = pos.x,
                        PositionZ = pos.z,
                        RotationY = rotY
                    });

                    if (ic.ItemInstance != null)
                    {
                        CachedInstanceToId[ic.ItemInstance] = liveId;
                        if (!string.IsNullOrEmpty(ic.ItemInstance.id) &&
                            !CachedStringIdToLiveId.ContainsKey(ic.ItemInstance.id))
                        {
                            CachedStringIdToLiveId[ic.ItemInstance.id] = liveId;
                        }
                    }
                }

                // Single-pass batch evaluation for all items in the building so subsequent IsRequirementMet calls are O(1)
                if (CachedLiveSnapshot.Count > 0)
                    ProductionLineService.EvaluateAllClusterConnections(CachedLiveSnapshot, config, CachedFlagsById);
            }
            catch { }
        }

        private static List<PlacedStationSnapshot>? BuildRegistrationSnapshot(
            ItemInstance target,
            FarmConfigDatabase config,
            out string? targetId)
        {
            targetId = null;
            try
            {
                var addr = target.AddressCached;
                if (addr == null && !string.IsNullOrEmpty(target.streetName))
                    addr = new Address(target.streetName, target.streetNumber);
                if (addr == null)
                    return null;

                var reg = BuildingHelper.GetBuildingRegistration(addr);
                if (reg?.itemInstances == null)
                    return null;

                var list = new List<PlacedStationSnapshot>(reg.itemInstances.Count);
                foreach (var kv in reg.itemInstances)
                {
                    var inst = kv.Value;
                    if (inst == null || string.IsNullOrEmpty(inst.itemName))
                        continue;

                    if (!TryResolveEquipmentIdAndKind(inst.itemName, config, out var eqId, out var kind))
                        continue;

                    string id = !string.IsNullOrEmpty(inst.id) ? inst.id : kv.Key.ToString();
                    if (ReferenceEquals(inst, target) ||
                        (!string.IsNullOrEmpty(target.id) && string.Equals(id, target.id, StringComparison.OrdinalIgnoreCase)))
                    {
                        targetId = id;
                    }

                    list.Add(new PlacedStationSnapshot
                    {
                        InstanceId = id,
                        EquipmentId = eqId,
                        Kind = kind,
                        HasWorldTransform = true,
                        PositionX = inst.position.x,
                        PositionZ = inst.position.z,
                        RotationY = inst.yRotation
                    });
                }

                return list;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryResolveEquipmentIdAndKind(
            string itemName,
            FarmConfigDatabase config,
            out string equipmentId,
            out StationKind kind)
        {
            if (ItemResolutionCache.TryGetValue(itemName, out var cached))
            {
                equipmentId = cached.EquipmentId;
                kind = cached.Kind;
                return cached.Valid;
            }

            kind = StationKind.Support;
            string? eqId = GameEquipmentRegistrar.TryExtractEquipmentId(itemName, config);
            if (string.IsNullOrEmpty(eqId))
            {
                var def = ItemsGetter.GetByName(itemName, suppressError: true);
                bool isShelf = def != null && (def.type & ItemType.StorageShelf) != 0;
                if (GameFarmWorldAdapter.TryClassifyNativeFarmItem(itemName, isShelf, out var nativeMapped))
                    eqId = nativeMapped;
            }

            if (string.IsNullOrEmpty(eqId))
            {
                equipmentId = string.Empty;
                ItemResolutionCache[itemName] = (false, string.Empty, StationKind.Support);
                return false;
            }

            equipmentId = eqId!;
            var eqDef = config.GetEquipment(equipmentId);
            kind = eqDef?.StationKind switch
            {
                "CropStation" => StationKind.CropStation,
                "OrchardStation" => StationKind.OrchardStation,
                "LivestockPen" => StationKind.LivestockPen,
                "ProcessingMachine" => StationKind.ProcessingMachine,
                "Storage" => StationKind.Storage,
                _ => StationKind.Support
            };
            ItemResolutionCache[itemName] = (true, equipmentId, kind);
            return true;
        }
    }

    /// <summary>
    /// Lightweight unscaled-time layout watcher for Blueprint Creator (where FarmWorldController is not loaded)
    /// so placing, moving, rotating, or deleting troughs, tanks, milking machines, or conveyors immediately
    /// re-evaluates native red exclamation (!) warning icons on all nearby agricultural equipment.
    /// </summary>
    public sealed class AgriBlueprintWarningRefresher : MonoBehaviour
    {
        private static readonly MethodInfo? ReleaseAllIconsMethod =
            typeof(ItemWarningIconManager).GetMethod("ReleaseAllIcons", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        private static readonly MethodInfo? UpdatePositionsMethod =
            typeof(ItemWarningIconManager).GetMethod("UpdatePositions", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        private static readonly FieldInfo? WarningManagerIsVisibleField =
            typeof(ItemWarningIconManager).GetField("_isVisible", BindingFlags.NonPublic | BindingFlags.Instance);

        private static AgriBlueprintWarningRefresher? _instance;
        private float _nextCheckTime;
        private int _lastLayoutSignature;
        private ItemWarningIconManager[]? _cachedManagers;

        public static void EnsureCreated()
        {
            if (_instance != null)
            {
                _instance._lastLayoutSignature = 0;
                _instance._nextCheckTime = 0f;
                _instance._cachedManagers = null;
                AgriProductionLineRequirement.InvalidateCache();
                return;
            }

            var go = new GameObject("AgricultureExpansion_BlueprintWarningRefresher");
            _instance = go.AddComponent<AgriBlueprintWarningRefresher>();
            AgriProductionLineRequirement.InvalidateCache();
        }

        public static void DestroyIfExists()
        {
            if (_instance != null)
            {
                Destroy(_instance.gameObject);
                _instance = null;
            }
        }

        public static void NotifyLayoutChanged()
        {
            if (_instance == null)
                return;
            _instance._lastLayoutSignature = 0;
            _instance._nextCheckTime = 0f;
            AgriProductionLineRequirement.InvalidateCache();
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            float ut = Time.unscaledTime;
            if (ut < _nextCheckTime)
                return;
            _nextCheckTime = ut + 0.60f;

            try
            {
                var controllers = FindObjectsOfType<ItemController>();
                if (controllers == null || controllers.Length == 0)
                    return;

                bool hasAnyAgriItem = false;
                int sig = 17;
                unchecked
                {
                    for (int i = 0; i < controllers.Length; i++)
                    {
                        var ic = controllers[i];
                        if (ic == null || !ic.gameObject.activeInHierarchy)
                            continue;

                        string? name = !string.IsNullOrEmpty(ic.ItemInstance?.itemName)
                            ? ic.ItemInstance!.itemName
                            : ic.itemName;
                        if (!hasAnyAgriItem && !string.IsNullOrEmpty(name) &&
                            name!.StartsWith("agrifarm:", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAnyAgriItem = true;
                        }

                        var pos = ic.transform.position;
                        int qx = Mathf.RoundToInt(pos.x * 20f);
                        int qz = Mathf.RoundToInt(pos.z * 20f);
                        int qr = Mathf.RoundToInt(ic.transform.eulerAngles.y);
                        sig = (sig * 31) ^ ic.GetInstanceID();
                        sig = (sig * 31) ^ qx;
                        sig = (sig * 31) ^ qz;
                        sig = (sig * 31) ^ qr;
                    }
                }

                if (!hasAnyAgriItem || sig == _lastLayoutSignature)
                    return;

                _lastLayoutSignature = sig;
                AgriProductionLineRequirement.InvalidateCache();

                bool needFind = _cachedManagers == null || _cachedManagers.Length == 0;
                if (!needFind)
                {
                    for (int i = 0; i < _cachedManagers!.Length; i++)
                    {
                        if (_cachedManagers[i] == null) { needFind = true; break; }
                    }
                }
                if (needFind)
                    _cachedManagers = FindObjectsOfType<ItemWarningIconManager>(true);

                if (_cachedManagers == null)
                    return;

                for (int i = 0; i < _cachedManagers.Length; i++)
                {
                    var wm = _cachedManagers[i];
                    if (wm == null || !wm.isActiveAndEnabled)
                        continue;

                    bool isVisible = WarningManagerIsVisibleField == null ||
                                     (WarningManagerIsVisibleField.GetValue(wm) is bool v && v);

                    try { ReleaseAllIconsMethod?.Invoke(wm, null); } catch { }

                    if (isVisible)
                    {
                        for (int c = 0; c < controllers.Length; c++)
                        {
                            var ic = controllers[c];
                            if (ic != null && ic.gameObject.activeInHierarchy)
                                wm.UpdateWarningIcon(ic);
                        }
                        try { UpdatePositionsMethod?.Invoke(wm, null); } catch { }
                    }
                }
            }
            catch { }
        }
    }
}
