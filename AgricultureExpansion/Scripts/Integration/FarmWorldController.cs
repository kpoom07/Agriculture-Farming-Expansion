#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Core;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using Helpers;
using Player.HUD.ItemWarningIcons;
using UnityEngine;
using UnityEngine.AI;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// In-world physical farm & production line controller:
    /// - Scans placed stations, native conveyors, and native storage shelves inside the active warehouse
    /// - Dynamically activates & bridges BeltBridge_Out and PipeBridge_Out couplers between connected models
    /// - Drives live visual states (3-color StackLight, real crop growth scaling, agitators, fans, compost drums)
    /// - Guides on-shift indoor Employee NavMeshAgents to real Spec 10_WORKPOINTS (WP_*) transforms.
    /// </summary>
    public sealed class FarmWorldController : MonoBehaviour
    {
        private sealed class StationVisualEntry
        {
            public string InstanceId { get; set; } = string.Empty;
            public string EquipmentId { get; set; } = string.Empty;
            public Transform Transform { get; set; } = null!;
            public Transform? AnimPart { get; set; }
            public Transform? AnchorBeltIn { get; set; }
            public Transform? AnchorBeltOut { get; set; }
            public Transform? AnchorPipeIn { get; set; }
            public Transform? AnchorPipeOut { get; set; }
            public GameObject? BeltBridgeOut { get; set; }
            public GameObject? PipeBridgeOut { get; set; }
            public Transform? LensGreen { get; set; }
            public Transform? LensAmber { get; set; }
            public Transform? LensRed { get; set; }
            public List<Transform> Workpoints { get; } = new();
            public bool IsNativeShelfOrSink { get; set; }
        }

        private sealed class WorkerEntry
        {
            public Employee Employee { get; set; } = null!;
            public string EmployeeId { get; set; } = string.Empty;
            public NavMeshAgent? Agent { get; set; }
            public Animator? Animator { get; set; }
            public int WorkAnimHash { get; set; }
            public bool HasWorkAnimHash { get; set; }
        }

        private static readonly Vector3[] StandDirs = new Vector3[4];

        private FarmSimulationCoordinator? _coordinator;
        private FarmSaveManager? _saveManager;
        private string? _currentAddressKey;
        private bool _isInsideAnyBuilding;
        private bool _isInsideFarm;
        private bool _isRivalFarm;
        private bool _cachedStaffed;
        private float _nextNavTime;
        private float _nextRescanTime;
        private float _nextStaffCheckTime;
        private float _nextStateSyncTime;
        private float _nextUnscaledLayoutCheck;
        private float _nextShelfVisualCheckTime;
        private int _lastLayoutSignature;
        private int _pendingLayoutSignature;
        private bool _hasPendingLayoutChange;

        private readonly List<StationVisualEntry> _stations = new();
        private readonly List<StationVisualEntry> _workableStations = new();
        private readonly List<WorkerEntry> _workers = new();
        private readonly Dictionary<string, (int StationIndex, float NextSwitchTime)> _workerPlan = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FarmStationState> _stateByIdCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly MethodInfo? ReleaseAllIconsMethod =
            typeof(ItemWarningIconManager).GetMethod("ReleaseAllIcons", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        private static readonly MethodInfo? UpdatePositionsMethod =
            typeof(ItemWarningIconManager).GetMethod("UpdatePositions", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        private static readonly FieldInfo? WarningManagerIsVisibleField =
            typeof(ItemWarningIconManager).GetField("_isVisible", BindingFlags.NonPublic | BindingFlags.Instance);
        private static FarmWorldController? _activeInstance;
        private ItemWarningIconManager[]? _cachedWarningManagers;

        public static void NotifyItemHiddenOrDestroyed(ItemController? ctrl)
        {
            AgriBlueprintWarningRefresher.NotifyLayoutChanged();

            var inst = _activeInstance;
            if (inst == null || ctrl == null)
                return;

            try
            {
                if (inst._cachedWarningManagers != null)
                {
                    for (int i = 0; i < inst._cachedWarningManagers.Length; i++)
                    {
                        var wm = inst._cachedWarningManagers[i];
                        if (wm != null)
                            wm.HideWarningIcon(ctrl);
                    }
                }
                // Trigger an immediate layout re-check on the next tick so neighboring stations update too
                inst._lastLayoutSignature = 0;
                inst._nextUnscaledLayoutCheck = 0f;
            }
            catch { }
        }
        private FarmFacilityData? _cachedFarmData;

        public static FarmWorldController Create(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            var go = new GameObject("AgricultureExpansion_WorldController");
            var ctrl = go.AddComponent<FarmWorldController>();
            _activeInstance = ctrl;
            ctrl._coordinator = coordinator;
            ctrl._saveManager = saveManager;
            GlobalEvents.onEnterBuildingDelayed += ctrl.HandleEnterBuilding;
            GlobalEvents.onExitBuilding += ctrl.HandleExitBuilding;
            GlobalEvents.onItemDropped += ctrl.HandleItemDropped;
            ctrl.RefreshRoomContext();
            return ctrl;
        }

        private void OnDestroy()
        {
            if (_activeInstance == this)
                _activeInstance = null;
            GlobalEvents.onEnterBuildingDelayed -= HandleEnterBuilding;
            GlobalEvents.onExitBuilding -= HandleExitBuilding;
            GlobalEvents.onItemDropped -= HandleItemDropped;
        }

        private void HandleItemDropped(ItemController _)
        {
            _nextShelfVisualCheckTime = 0f;
            try { GameItemVisualHelper.PatchAllSceneShelves(); } catch { }
        }

        private void HandleEnterBuilding(Address address)
        {
            _lastLayoutSignature = 0;
            _nextShelfVisualCheckTime = 0f;
            AgriProductionLineRequirement.InvalidateCache();
            GameItemVisualHelper.ClearSceneShelfCache();
            RefreshRoomContext(address);
            try { GameItemVisualHelper.PatchAllSceneShelves(); } catch { }
        }

        private void HandleExitBuilding(Address _)
        {
            _isInsideAnyBuilding = false;
            _isInsideFarm = false;
            _isRivalFarm = false;
            _currentAddressKey = null;
            _cachedFarmData = null;
            _cachedWarningManagers = null;
            _lastLayoutSignature = 0;
            AgriProductionLineRequirement.InvalidateCache();
            GameItemVisualHelper.ClearSceneShelfCache();
            _stations.Clear();
            _workableStations.Clear();
            _workers.Clear();
            _workerPlan.Clear();
            _stateByIdCache.Clear();
        }

        public void RefreshRoomContext(Address? address = null)
        {
            _isInsideAnyBuilding = false;
            _isInsideFarm = false;
            _isRivalFarm = false;
            _currentAddressKey = null;
            _cachedFarmData = null;
            _cachedWarningManagers = null;
            _stations.Clear();
            _workableStations.Clear();
            _workers.Clear();
            _stateByIdCache.Clear();

            try
            {
                var targetAddr = address;
                if (targetAddr == null && SaveGameManager.Current != null && !string.IsNullOrEmpty(SaveGameManager.Current.CurrentStreetName))
                    targetAddr = new Address(SaveGameManager.Current.CurrentStreetName, SaveGameManager.Current.CurrentStreetNumber);

                if (targetAddr == null)
                    return;

                _isInsideAnyBuilding = true;
                var reg = BuildingHelper.GetBuildingRegistration(targetAddr);
                if (reg == null || !GameBusinessTypeRegistrar.TryMapBusinessTypeToKind(reg.businessTypeName, out _))
                    return;

                _currentAddressKey = GameFarmWorldAdapter.FormatAddressKey(reg.Address);
                _isInsideFarm = true;
                _isRivalFarm = !reg.RentedByPlayer && !string.IsNullOrEmpty(reg.businessOwnerRivalId);
                _nextRescanTime = Time.time + 20f;
                _nextUnscaledLayoutCheck = Time.unscaledTime + 1.0f;
                ScanRoomObjects();
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"FarmWorldController.RefreshRoomContext error: {ex.Message}");
            }
        }

        private void ScanRoomObjects()
        {
            _stations.Clear();
            _workableStations.Clear();
            _workers.Clear();

            IReadOnlyList<ItemController>? items = BuildingManager.Instance != null &&
                                                   BuildingManager.Instance.allItemControllers != null &&
                                                   BuildingManager.Instance.allItemControllers.Count > 0
                ? BuildingManager.Instance.allItemControllers
                : UnityEngine.Object.FindObjectsOfType<ItemController>();

            for (int i = 0; i < items.Count; i++)
            {
                var ic = items[i];
                if (ic == null || string.IsNullOrEmpty(ic.itemName))
                    continue;

                string? eqId = GameEquipmentRegistrar.TryExtractEquipmentId(ic.itemName, _coordinator?.Config);
                bool isNativeShelf = false;

                if (string.IsNullOrEmpty(eqId))
                {
                    if (string.Equals(ic.itemName, "ba:itemname_conveyorbelt", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(ic.itemName, "ba:itemname_conveyorbeltsplitter", StringComparison.OrdinalIgnoreCase))
                    {
                        eqId = "conveyor_belt";
                    }
                    else if (GameFarmWorldAdapter.TryClassifyNativeFarmItem(ic.itemName, null, out var nativeMappedId))
                    {
                        eqId = nativeMappedId;
                        isNativeShelf = eqId == "farm_storage_rack" || eqId == "farm_cold_storage";
                    }
                }

                if (string.IsNullOrEmpty(eqId))
                    continue;

                var visual = ic.transform.Find("AGRI_Visual_" + eqId);
                var anchors = visual != null ? visual.Find("11_INPUT_OUTPUT_ANCHORS") : null;
                var couplers = visual != null ? visual.Find("Couplers") : null;
                var stackLight = visual != null ? visual.Find("StackLight") : null;
                var wpRoot = visual != null ? visual.Find("10_WORKPOINTS") : null;

                var entry = new StationVisualEntry
                {
                    InstanceId = ic.ItemInstance?.id ?? string.Empty,
                    EquipmentId = eqId!,
                    Transform = ic.transform,
                    AnimPart = visual != null ? visual.Find("AnimPart") : null,
                    AnchorBeltIn = anchors != null ? anchors.Find("ANCHOR_BeltIn") : null,
                    AnchorBeltOut = anchors != null ? anchors.Find("ANCHOR_BeltOut") : null,
                    AnchorPipeIn = anchors != null ? anchors.Find("ANCHOR_PipeIn") : null,
                    AnchorPipeOut = anchors != null ? anchors.Find("ANCHOR_PipeOut") : null,
                    BeltBridgeOut = couplers != null ? couplers.Find("BeltBridge_Out")?.gameObject : null,
                    PipeBridgeOut = couplers != null ? couplers.Find("PipeBridge_Out")?.gameObject : null,
                    LensGreen = stackLight != null ? stackLight.Find("Lens_Green") : null,
                    LensAmber = stackLight != null ? stackLight.Find("Lens_Amber") : null,
                    LensRed = stackLight != null ? stackLight.Find("Lens_Red") : null,
                    IsNativeShelfOrSink = isNativeShelf || eqId == "loading_station"
                };

                if (wpRoot != null)
                {
                    for (int w = 0; w < wpRoot.childCount; w++)
                        entry.Workpoints.Add(wpRoot.GetChild(w));
                }

                _stations.Add(entry);
                if (!isNativeShelf && eqId != "conveyor_belt")
                    _workableStations.Add(entry);
            }

            UpdateVisualLineCouplers();
            SyncStationVisualStates();

            var emps = UnityEngine.Object.FindObjectsOfType<Employee>();
            for (int i = 0; i < emps.Length; i++)
            {
                var emp = emps[i];
                if (emp == null || emp.isPlayer || emp.employeeInstance == null)
                    continue;

                var entry = new WorkerEntry
                {
                    Employee = emp,
                    EmployeeId = emp.employeeInstance.id,
                    Agent = emp.GetComponent<NavMeshAgent>(),
                    Animator = emp.GetComponentInChildren<Animator>()
                };

                if (entry.Animator != null && entry.Animator.parameterCount > 0)
                {
                    foreach (var p in entry.Animator.parameters)
                    {
                        if (p.type == AnimatorControllerParameterType.Bool &&
                            (p.name.IndexOf("work", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             p.name.IndexOf("interact", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            entry.WorkAnimHash = p.nameHash;
                            entry.HasWorkAnimHash = true;
                            break;
                        }
                    }
                }

                _workers.Add(entry);
            }
        }

        /// <summary>
        /// Physically bridges BeltBridge_Out and PipeBridge_Out meshes whenever two compatible models
        /// (or native conveyors / native storage shelves) are placed side-by-side / end-to-end.
        /// </summary>
        private void UpdateVisualLineCouplers()
        {
            for (int i = 0; i < _stations.Count; i++)
            {
                var src = _stations[i];

                // 1. Conveyor / Inline Machine Coupler
                if (src.BeltBridgeOut != null && src.AnchorBeltOut != null)
                {
                    Vector3 outPos = src.AnchorBeltOut.position;
                    Vector3 bestTarget = Vector3.zero;
                    float bestGap = 1.25f;
                    bool foundBelt = false;

                    for (int j = 0; j < _stations.Count; j++)
                    {
                        if (i == j) continue;
                        var dst = _stations[j];

                        Vector3 dstPos;
                        if (dst.AnchorBeltIn != null)
                        {
                            dstPos = dst.AnchorBeltIn.position;
                        }
                        else if (dst.EquipmentId == "conveyor_belt" || dst.IsNativeShelfOrSink)
                        {
                            // Native conveyor or native storage shelf: snap toward nearest edge at standard belt height
                            Vector3 c = dst.Transform.position;
                            Vector3 dir = (outPos - c);
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.01f) dir.Normalize();
                            dstPos = new Vector3(c.x + dir.x * 0.65f, FarmCustomModelBuilder.StandardBeltHeight, c.z + dir.z * 0.45f);
                        }
                        else
                        {
                            continue;
                        }

                        Vector3 flatDelta = new(dstPos.x - outPos.x, 0f, dstPos.z - outPos.z);
                        float dist = flatDelta.magnitude;
                        if (dist > bestGap)
                            continue;

                        // Must generally lie in front of the +X output side (not backwards through the machine body)
                        if (dist > 0.04f && Vector3.Dot(src.Transform.right, flatDelta.normalized) < 0.25f)
                            continue;

                        bestGap = dist;
                        bestTarget = dstPos;
                        foundBelt = true;
                    }

                    if (foundBelt)
                    {
                        float bridgeLen = Mathf.Max(0.10f, bestGap + 0.06f);
                        src.BeltBridgeOut.SetActive(true);
                        Vector3 worldDir = bestTarget - outPos;
                        worldDir.y = 0f;
                        if (worldDir.sqrMagnitude > 0.0004f)
                        {
                            // Align local +X of BeltBridge_Out toward bestTarget
                            Quaternion targetWorldRot = Quaternion.LookRotation(Vector3.Cross(worldDir.normalized, Vector3.up), Vector3.up);
                            src.BeltBridgeOut.transform.rotation = targetWorldRot;
                        }
                        else
                        {
                            src.BeltBridgeOut.transform.localRotation = Quaternion.identity;
                        }
                        src.BeltBridgeOut.transform.localScale = new Vector3(bridgeLen, 1f, 1f);
                    }
                    else
                    {
                        src.BeltBridgeOut.SetActive(false);
                    }
                }

                // 2. Sanitary / PVC Pipe Coupler
                if (src.PipeBridgeOut != null && src.AnchorPipeOut != null)
                {
                    Vector3 outPos = src.AnchorPipeOut.position;
                    Vector3 bestTarget = Vector3.zero;
                    float bestDist = 1.95f;
                    bool foundPipe = false;

                    for (int j = 0; j < _stations.Count; j++)
                    {
                        if (i == j) continue;
                        var dst = _stations[j];
                        if (dst.AnchorPipeIn == null) continue;

                        Vector3 inPos = dst.AnchorPipeIn.position;
                        Vector3 delta = new(inPos.x - outPos.x, 0f, inPos.z - outPos.z);
                        float dist = delta.magnitude;
                        if (dist >= 0.05f && dist < bestDist && Vector3.Dot(src.Transform.right, delta.normalized) > -0.15f)
                        {
                            bestDist = dist;
                            bestTarget = inPos;
                            foundPipe = true;
                        }
                    }

                    if (foundPipe)
                    {
                        src.PipeBridgeOut.SetActive(true);
                        Vector3 dir = bestTarget - outPos;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.001f)
                            src.PipeBridgeOut.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        src.PipeBridgeOut.transform.localScale = new Vector3(1f, 1f, Mathf.Max(0.10f, bestDist));
                    }
                    else
                    {
                        src.PipeBridgeOut.SetActive(false);
                    }
                }
            }
        }

        private void SyncStationVisualStates()
        {
            if (_saveManager == null || _coordinator == null || string.IsNullOrEmpty(_currentAddressKey))
                return;

            var farms = _saveManager.CurrentData.Farms;
            if (_cachedFarmData == null || !string.Equals(_cachedFarmData.AddressKey, _currentAddressKey, StringComparison.OrdinalIgnoreCase))
            {
                _cachedFarmData = null;
                for (int i = 0; i < farms.Count; i++)
                {
                    if (string.Equals(farms[i].AddressKey, _currentAddressKey, StringComparison.OrdinalIgnoreCase))
                    {
                        _cachedFarmData = farms[i];
                        break;
                    }
                }
            }

            if (_cachedFarmData == null)
                return;

            _stateByIdCache.Clear();
            var simStations = _cachedFarmData.Stations;
            for (int i = 0; i < simStations.Count; i++)
            {
                var s = simStations[i];
                if (!string.IsNullOrEmpty(s.InstanceId))
                    _stateByIdCache[s.InstanceId] = s;
            }

            for (int i = 0; i < _stations.Count; i++)
            {
                var st = _stations[i];
                if (string.IsNullOrEmpty(st.InstanceId) || !_stateByIdCache.TryGetValue(st.InstanceId, out var sim))
                    continue;

                // Update 3-color StackLight status lenses
                if (st.LensGreen != null && st.LensAmber != null && st.LensRed != null)
                {
                    bool isOff = !sim.IsEnabled || sim.WorkState == StationWorkState.Disabled;
                    bool isErr = sim.WorkState == StationWorkState.Broken ||
                                 sim.WorkState == StationWorkState.Infested ||
                                 sim.WorkState == StationWorkState.MissingConnection;
                    bool isWarn = sim.WorkState == StationWorkState.WaitingForInputs ||
                                  sim.WorkState == StationWorkState.WaitingForStaff ||
                                  sim.WorkState == StationWorkState.StorageFull ||
                                  sim.WorkState == StationWorkState.ReadyToHarvest;
                    bool isRun = !isOff && !isErr && !isWarn && sim.WorkState == StationWorkState.Running;

                    st.LensGreen.localScale = isRun ? new Vector3(0.064f, 0.032f, 0.064f) : new Vector3(0.046f, 0.024f, 0.046f);
                    st.LensAmber.localScale = isWarn ? new Vector3(0.064f, 0.032f, 0.064f) : new Vector3(0.046f, 0.024f, 0.046f);
                    st.LensRed.localScale = isErr ? new Vector3(0.066f, 0.034f, 0.066f) : new Vector3(0.046f, 0.024f, 0.046f);
                }

                // Scale crop foliage based on live growth progress
                if (st.AnimPart != null && (sim.Kind == StationKind.CropStation || sim.Kind == StationKind.OrchardStation))
                {
                    if (!sim.IsSeeded)
                    {
                        st.AnimPart.localScale = new Vector3(0.20f, 0.15f, 0.20f);
                    }
                    else
                    {
                        var crop = _coordinator.Config.GetCrop(sim.SelectedCropId);
                        float req = crop != null ? Mathf.Max(1f, crop.GrowthHours) : 72f;
                        float ratio = Mathf.Clamp01(sim.GrowthProgressHours / req);
                        float s = Mathf.Lerp(0.35f, 1.0f, ratio);
                        st.AnimPart.localScale = new Vector3(s, s, s);
                    }
                }
            }
        }

        private void CheckUnscaledLayoutAndRefreshNativeWarnings()
        {
            // Run while inside any building (including newly rented warehouses in Interior Designer before
            // the business type is assigned), never out on the open city streets.
            if (!_isInsideFarm && !_isInsideAnyBuilding)
                return;

            float ut = Time.unscaledTime;
            if (ut < _nextUnscaledLayoutCheck)
                return;
            _nextUnscaledLayoutCheck = ut + 1.0f;

            try
            {
                // Always use BuildingManager.Instance.allItemControllers (O(N) for current building only,
                // never full-scene FindObjectsOfType during in-game pause/edit mode!).
                IReadOnlyList<ItemController>? controllers = BuildingManager.Instance != null
                    ? BuildingManager.Instance.allItemControllers
                    : null;

                if (controllers == null || controllers.Count == 0)
                    return;

                bool hasAnyAgriItem = _isInsideFarm;
                int sig = 17;
                unchecked
                {
                    for (int i = 0; i < controllers.Count; i++)
                    {
                        var ic = controllers[i];
                        if (ic == null || !ic.gameObject.activeInHierarchy)
                            continue;

                        string? name = !string.IsNullOrEmpty(ic.ItemInstance?.itemName)
                            ? ic.ItemInstance!.itemName
                            : ic.itemName;
                        if (string.IsNullOrEmpty(name))
                            continue;

                        bool isAgri = name!.StartsWith("agrifarm:", StringComparison.OrdinalIgnoreCase);
                        if (isAgri)
                            hasAnyAgriItem = true;

                        // Only hash agricultural items & native conveyors/shelves relevant to farm lines
                        if (!isAgri &&
                            !string.Equals(name, "ba:itemname_conveyorbelt", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(name, "ba:itemname_conveyorbeltsplitter", StringComparison.OrdinalIgnoreCase))
                            continue;

                        var pos = ic.transform.position;
                        int qx = Mathf.RoundToInt(pos.x * 10f);
                        int qz = Mathf.RoundToInt(pos.z * 10f);
                        int qr = Mathf.RoundToInt(ic.transform.eulerAngles.y);
                        sig = (sig * 31) ^ ic.GetInstanceID();
                        sig = (sig * 31) ^ qx;
                        sig = (sig * 31) ^ qz;
                        sig = (sig * 31) ^ qr;
                    }
                }

                if (!hasAnyAgriItem)
                    return;

                // Debounce: while player is actively dragging/rotating an item in edit mode, wait until
                // the layout signature stays unchanged for 1 check cycle before refreshing couplers & icons.
                if (sig != _lastLayoutSignature)
                {
                    if (!_hasPendingLayoutChange || _pendingLayoutSignature != sig)
                    {
                        _pendingLayoutSignature = sig;
                        _hasPendingLayoutChange = true;
                        return;
                    }

                    _hasPendingLayoutChange = false;
                    _lastLayoutSignature = sig;
                    AgriProductionLineRequirement.InvalidateCache();
                    if (_isInsideFarm)
                        ScanRoomObjects();

                    // Cache all ItemWarningIconManagers once
                    if (_cachedWarningManagers == null || _cachedWarningManagers.Length == 0)
                        _cachedWarningManagers = UnityEngine.Object.FindObjectsOfType<ItemWarningIconManager>(true);

                    if (_cachedWarningManagers != null)
                    {
                        for (int i = 0; i < _cachedWarningManagers.Length; i++)
                        {
                            var wm = _cachedWarningManagers[i];
                            if (wm == null || !wm.isActiveAndEnabled)
                                continue;

                            bool isVisible = WarningManagerIsVisibleField == null ||
                                             (WarningManagerIsVisibleField.GetValue(wm) is bool v && v);

                            if (!isVisible)
                                continue;

                            // Only refresh warning icons for agrifarm:* items (never iterate/reset all 300+ building items)
                            for (int c = 0; c < controllers.Count; c++)
                            {
                                var ic = controllers[c];
                                if (ic == null || !ic.gameObject.activeInHierarchy)
                                    continue;

                                string? name = !string.IsNullOrEmpty(ic.ItemInstance?.itemName)
                                    ? ic.ItemInstance!.itemName
                                    : ic.itemName;
                                if (!string.IsNullOrEmpty(name) &&
                                    name!.StartsWith("agrifarm:", StringComparison.OrdinalIgnoreCase))
                                {
                                    wm.UpdateWarningIcon(ic);
                                }
                            }
                            try { UpdatePositionsMethod?.Invoke(wm, null); } catch { }
                        }
                    }
                }
                else
                {
                    _hasPendingLayoutChange = false;
                }
            }
            catch { }
        }

        private void Update()
        {
            if (!_isInsideFarm && !_isInsideAnyBuilding)
                return;

            CheckUnscaledLayoutAndRefreshNativeWarnings();

            if (Time.unscaledTime >= _nextShelfVisualCheckTime)
            {
                _nextShelfVisualCheckTime = Time.unscaledTime + 1.5f;
                try { GameItemVisualHelper.PatchAllSceneShelves(); } catch { }
            }

            if (!_isInsideFarm || _coordinator == null || string.IsNullOrEmpty(_currentAddressKey) || Time.timeScale <= 0.001f)
                return;

            float t = Time.time;

            if (t >= _nextRescanTime)
            {
                _nextRescanTime = t + 20f;
                try { ScanRoomObjects(); } catch { }
            }

            if (t >= _nextStateSyncTime)
            {
                _nextStateSyncTime = t + 3.0f;
                try
                {
                    SyncStationVisualStates();
                }
                catch { }
            }

            if (t >= _nextStaffCheckTime)
            {
                _nextStaffCheckTime = t + 2.5f;
                _cachedStaffed = _isRivalFarm
                    ? (TimeHelper.CurrentHour >= 6 && TimeHelper.CurrentHour < 22)
                    : _coordinator.World.IsFarmActivelyStaffedNow(
                        _currentAddressKey!,
                        TimeHelper.CurrentHour,
                        Plugin.AgriModSettings.RequireStaffForFarmWork);
            }

            // Animate continuous equipment parts (fans, compost drum, tank agitators)
            for (int i = 0; i < _stations.Count; i++)
            {
                var st = _stations[i];
                if (st.AnimPart == null) continue;

                switch (st.EquipmentId)
                {
                    case "climate_control":
                    case "ventilation_unit":
                        st.AnimPart.Rotate(Vector3.forward, 240f * Time.deltaTime, Space.Self);
                        break;
                    case "compost_bin":
                        st.AnimPart.Rotate(Vector3.right, 18f * Time.deltaTime, Space.Self);
                        break;
                    case "nutrient_tank":
                    case "milk_tank":
                    case "yogurt_tank":
                    case "pasteurizer_machine":
                    case "juicer_machine":
                    case "packaging_machine":
                        if (_cachedStaffed)
                            st.AnimPart.Rotate(Vector3.up, 75f * Time.deltaTime, Space.Self);
                        break;
                    case "dairy_cow_pen":
                    case "livestock_pen":
                    case "pig_pen":
                    case "chicken_pen":
                        st.AnimPart.localPosition = new Vector3(0f, Mathf.Sin(t * 2.2f + i) * 0.015f, 0f);
                        break;
                }
            }

            if (!_cachedStaffed || _workableStations.Count == 0 || _workers.Count == 0 || t < _nextNavTime)
                return;

            _nextNavTime = t + 1.5f;

            // Guide on-shift indoor employees to walk between physical farm stations via 10_WORKPOINTS
            for (int i = 0; i < _workers.Count; i++)
            {
                var w = _workers[i];
                if (w.Employee == null || !w.Employee.gameObject.activeInHierarchy)
                    continue;

                if (!_workerPlan.TryGetValue(w.EmployeeId, out var plan) ||
                    plan.StationIndex >= _workableStations.Count ||
                    t >= plan.NextSwitchTime)
                {
                    int nextIdx = _workableStations.Count == 1 ? 0 : ((plan.StationIndex + 1 + i) % _workableStations.Count);
                    plan = (nextIdx, t + 10f + (i % 4) * 3f);
                    _workerPlan[w.EmployeeId] = plan;
                }

                var target = _workableStations[plan.StationIndex];
                if (target.Transform != null)
                    GuideWorkerToStation(w, target, 1.30f);
            }
        }

        private static void GuideWorkerToStation(WorkerEntry worker, StationVisualEntry station, float fallbackOffset)
        {
            try
            {
                var agent = worker.Agent;
                if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                    return;

                Vector3 workerPos = worker.Employee.transform.position;
                Vector3 standPos = FindSafeStandPosition(station, workerPos, fallbackOffset);
                float distSqr = (workerPos - standPos).sqrMagnitude;

                if (distSqr > 0.48f * 0.48f)
                {
                    agent.stoppingDistance = 0.25f;
                    agent.SetDestination(standPos);
                }
                else
                {
                    if (agent.hasPath)
                        agent.ResetPath();

                    Vector3 lookDir = station.Transform.position - workerPos;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.01f)
                        worker.Employee.transform.rotation = Quaternion.LookRotation(lookDir.normalized);

                    if (worker.HasWorkAnimHash && worker.Animator != null && worker.Animator.isActiveAndEnabled)
                        worker.Animator.SetBool(worker.WorkAnimHash, true);
                }
            }
            catch { }
        }

        private static Vector3 FindSafeStandPosition(StationVisualEntry station, Vector3 workerPos, float standOffset)
        {
            Transform targetTf = station.Transform;
            Vector3 center = targetTf.position;
            Vector3 best = center + targetTf.forward * standOffset;
            float bestDist = float.MaxValue;

            // Prefer explicit Spec 10_WORKPOINTS (WP_*) first!
            for (int i = 0; i < station.Workpoints.Count; i++)
            {
                var wp = station.Workpoints[i];
                if (wp == null) continue;
                if (NavMesh.SamplePosition(wp.position, out var wpHit, 0.75f, NavMesh.AllAreas))
                {
                    float d = (workerPos - wpHit.position).sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = wpHit.position;
                    }
                }
            }

            if (bestDist < float.MaxValue)
                return best;

            StandDirs[0] = targetTf.forward;
            StandDirs[1] = -targetTf.forward;
            StandDirs[2] = targetTf.right;
            StandDirs[3] = -targetTf.right;

            for (int i = 0; i < 4; i++)
            {
                Vector3 candidate = center + StandDirs[i] * standOffset;
                if (NavMesh.SamplePosition(candidate, out var hit, 0.80f, NavMesh.AllAreas))
                {
                    float dx = hit.position.x - center.x;
                    float dz = hit.position.z - center.z;
                    if (dx * dx + dz * dz < 0.80f * 0.80f)
                        continue;

                    float d = (workerPos - hit.position).sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = hit.position;
                    }
                }
            }

            return best;
        }
    }
}
