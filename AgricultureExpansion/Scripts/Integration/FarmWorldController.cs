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
        private enum StationAnimKind : byte
        {
            None = 0,
            FanZ = 1,
            CompostX = 2,
            AgitatorY = 3,
            AnimalBob = 4
        }

        private sealed class StationVisualEntry
        {
            public string InstanceId { get; set; } = string.Empty;
            public string EquipmentId { get; set; } = string.Empty;
            public Transform Transform { get; set; } = null!;
            public Transform? AnimPart { get; set; }
            public StationAnimKind AnimKind { get; set; }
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

        private struct WorkerPlan
        {
            public int StationIndex;
            public float NextSwitchTime;
            public Vector3 TargetStandPos;
            public bool HasTargetStandPos;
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
        private float _nextWorkerRescanTime;
        private float _nextStaffCheckTime;
        private int _lastStaffCheckHour = -1;
        private float _nextStateSyncTime;
        private bool _visualStateDirty = true;
        private float _nextUnscaledLayoutCheck;
        private float _nextShelfVisualCheckTime;
        private int _lastLayoutSignature;
        private int _pendingLayoutSignature;
        private bool _hasPendingLayoutChange;
        private bool _roomHasAnyAgriItem;
        private int _lastCheckedControllerCount = -1;

        private readonly List<StationVisualEntry> _stations = new();
        private readonly List<StationVisualEntry> _animatedStations = new();
        private readonly List<StationVisualEntry> _workableStations = new();
        private readonly List<WorkerEntry> _workers = new();
        private readonly Dictionary<string, WorkerEntry> _workerByIdCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, WorkerPlan> _workerPlan = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FarmStationState> _stateByIdCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly MethodInfo? ReleaseAllIconsMethod =
            typeof(ItemWarningIconManager).GetMethod("ReleaseAllIcons", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        private static readonly MethodInfo? UpdatePositionsMethod =
            typeof(ItemWarningIconManager).GetMethod("UpdatePositions", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        private static readonly FieldInfo? WarningManagerIsVisibleField =
            typeof(ItemWarningIconManager).GetField("_isVisible", BindingFlags.NonPublic | BindingFlags.Instance);
        private static FarmWorldController? _activeInstance;
        private ItemWarningIconManager[]? _cachedWarningManagers;

        public static void MarkVisualStateDirty()
        {
            var inst = _activeInstance;
            if (inst != null)
                inst._visualStateDirty = true;
        }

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
            _lastCheckedControllerCount = -1;
            _nextUnscaledLayoutCheck = 0f;
            AgriProductionLineRequirement.InvalidateCache();
            try { GameItemVisualHelper.RefreshBuildingShelvesFast(forceRescan: true); } catch { }
        }

        private void HandleEnterBuilding(Address address)
        {
            _lastLayoutSignature = 0;
            _hasPendingLayoutChange = false;
            _roomHasAnyAgriItem = false;
            _lastCheckedControllerCount = -1;
            _nextShelfVisualCheckTime = Time.unscaledTime + 2.0f;
            _visualStateDirty = true;
            AgriProductionLineRequirement.InvalidateCache();
            GameItemVisualHelper.ClearSceneShelfCache();
            RefreshRoomContext(address);
            try { GameItemVisualHelper.RefreshBuildingShelvesFast(forceRescan: true); } catch { }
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
            _hasPendingLayoutChange = false;
            _roomHasAnyAgriItem = false;
            _lastCheckedControllerCount = -1;
            _lastStaffCheckHour = -1;
            AgriProductionLineRequirement.InvalidateCache();
            GameItemVisualHelper.ClearSceneShelfCache();
            _stations.Clear();
            _animatedStations.Clear();
            _workableStations.Clear();
            _workers.Clear();
            _workerByIdCache.Clear();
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
            _animatedStations.Clear();
            _workableStations.Clear();
            _workers.Clear();
            _workerByIdCache.Clear();
            _workerPlan.Clear();
            _stateByIdCache.Clear();
            _lastStaffCheckHour = -1;
            _visualStateDirty = true;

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
                _roomHasAnyAgriItem = true;
                _isRivalFarm = !reg.RentedByPlayer && !string.IsNullOrEmpty(reg.businessOwnerRivalId);
                _nextWorkerRescanTime = Time.time + 25f;
                _nextUnscaledLayoutCheck = Time.unscaledTime + 1.0f;
                ScanRoomObjects();
                // Initialize baseline layout signature immediately so the first CheckUnscaledLayout tick
                // does not trigger a redundant full rescan + warning icon refresh 2 seconds after entering.
                if (TryComputeLayoutSignature(out int initialSig, out bool hasAgri, out int ctrlCount))
                {
                    _lastLayoutSignature = initialSig;
                    _roomHasAnyAgriItem = hasAgri;
                    _lastCheckedControllerCount = ctrlCount;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"FarmWorldController.RefreshRoomContext error: {ex.Message}");
            }
        }

        private static StationAnimKind ResolveAnimKind(string eqId)
        {
            return eqId switch
            {
                "climate_control" or "ventilation_unit" => StationAnimKind.FanZ,
                "compost_bin" => StationAnimKind.CompostX,
                "nutrient_tank" or "milk_tank" or "yogurt_tank" or
                "pasteurizer_machine" or "juicer_machine" or "packaging_machine" => StationAnimKind.AgitatorY,
                "dairy_cow_pen" or "livestock_pen" or "pig_pen" or "chicken_pen" => StationAnimKind.AnimalBob,
                _ => StationAnimKind.None
            };
        }

        private void ScanRoomObjects()
        {
            _stations.Clear();
            _animatedStations.Clear();
            _workableStations.Clear();
            _workerPlan.Clear();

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
                var animPart = visual != null ? visual.Find("AnimPart") : null;
                var animKind = animPart != null ? ResolveAnimKind(eqId!) : StationAnimKind.None;

                var entry = new StationVisualEntry
                {
                    InstanceId = ic.ItemInstance?.id ?? string.Empty,
                    EquipmentId = eqId!,
                    Transform = ic.transform,
                    AnimPart = animPart,
                    AnimKind = animKind,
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
                if (animKind != StationAnimKind.None)
                    _animatedStations.Add(entry);
                if (!isNativeShelf && eqId != "conveyor_belt")
                    _workableStations.Add(entry);
            }

            UpdateVisualLineCouplers();
            SyncStationVisualStates();
            RefreshRoomWorkers();
        }

        private void RefreshRoomWorkers()
        {
            _workers.Clear();
            var emps = UnityEngine.Object.FindObjectsOfType<Employee>();
            for (int i = 0; i < emps.Length; i++)
            {
                var emp = emps[i];
                if (emp == null || emp.isPlayer || emp.employeeInstance == null)
                    continue;

                string empId = emp.employeeInstance.id;
                if (_workerByIdCache.TryGetValue(empId, out var cached) && ReferenceEquals(cached.Employee, emp))
                {
                    _workers.Add(cached);
                    continue;
                }

                var entry = new WorkerEntry
                {
                    Employee = emp,
                    EmployeeId = empId,
                    Agent = emp.GetComponent<NavMeshAgent>(),
                    Animator = emp.GetComponentInChildren<Animator>()
                };

                if (entry.Animator != null && entry.Animator.parameterCount > 0)
                {
                    var parameters = entry.Animator.parameters;
                    for (int p = 0; p < parameters.Length; p++)
                    {
                        var param = parameters[p];
                        if (param.type == AnimatorControllerParameterType.Bool &&
                            (param.name.IndexOf("work", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             param.name.IndexOf("interact", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            entry.WorkAnimHash = param.nameHash;
                            entry.HasWorkAnimHash = true;
                            break;
                        }
                    }
                }

                _workerByIdCache[empId] = entry;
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

        private static void SetLocalScaleIfChanged(Transform tf, Vector3 target)
        {
            if ((tf.localScale - target).sqrMagnitude > 1e-6f)
                tf.localScale = target;
        }

        private void SyncStationVisualStates()
        {
            using var _pm = FarmPerfDiagnostics.MarkerVisualSync.Auto();
            using var _sw = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.VisualSync);

            _visualStateDirty = false;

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

                // Update 3-color StackLight status lenses (only dirty transform when scale actually changed)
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

                    SetLocalScaleIfChanged(st.LensGreen, isRun ? new Vector3(0.064f, 0.032f, 0.064f) : new Vector3(0.046f, 0.024f, 0.046f));
                    SetLocalScaleIfChanged(st.LensAmber, isWarn ? new Vector3(0.064f, 0.032f, 0.064f) : new Vector3(0.046f, 0.024f, 0.046f));
                    SetLocalScaleIfChanged(st.LensRed, isErr ? new Vector3(0.066f, 0.034f, 0.066f) : new Vector3(0.046f, 0.024f, 0.046f));
                }

                // Scale crop foliage based on live growth progress
                if (st.AnimPart != null && (sim.Kind == StationKind.CropStation || sim.Kind == StationKind.OrchardStation))
                {
                    if (!sim.IsSeeded)
                    {
                        SetLocalScaleIfChanged(st.AnimPart, new Vector3(0.20f, 0.15f, 0.20f));
                    }
                    else
                    {
                        var crop = _coordinator.Config.GetCrop(sim.SelectedCropId);
                        float req = crop != null ? Mathf.Max(1f, crop.GrowthHours) : 72f;
                        float ratio = Mathf.Clamp01(sim.GrowthProgressHours / req);
                        float s = Mathf.Lerp(0.35f, 1.0f, ratio);
                        SetLocalScaleIfChanged(st.AnimPart, new Vector3(s, s, s));
                    }
                }
            }
        }

        private bool TryComputeLayoutSignature(out int sig, out bool hasAnyAgriItem, out int controllerCount)
        {
            sig = 17;
            hasAnyAgriItem = _isInsideFarm;
            controllerCount = 0;

            IReadOnlyList<ItemController>? controllers = BuildingManager.Instance != null
                ? BuildingManager.Instance.allItemControllers
                : null;

            if (controllers == null || controllers.Count == 0)
                return false;

            controllerCount = controllers.Count;
            unchecked
            {
                for (int i = 0; i < controllerCount; i++)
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

                    // Only hash agricultural items & native conveyors relevant to farm lines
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

            return true;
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

            using var _pm = FarmPerfDiagnostics.MarkerLayoutCheck.Auto();
            using var _sw = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.LayoutCheck);

            try
            {
                IReadOnlyList<ItemController>? controllers = BuildingManager.Instance != null
                    ? BuildingManager.Instance.allItemControllers
                    : null;

                if (controllers == null || controllers.Count == 0)
                    return;

                // Fast O(1) skip for non-farm interiors (R&D Lab, Apartment, Office, Retail Store)
                // once we verified the building contains zero agrifarm:* items and item count is unchanged.
                if (!_isInsideFarm && !_roomHasAnyAgriItem && controllers.Count == _lastCheckedControllerCount)
                    return;

                if (!TryComputeLayoutSignature(out int sig, out bool hasAnyAgriItem, out int ctrlCount))
                    return;

                _roomHasAnyAgriItem = hasAnyAgriItem;
                _lastCheckedControllerCount = ctrlCount;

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
            FarmPerfDiagnostics.RecordFrame(_isInsideFarm, _isInsideAnyBuilding);

            if (!_isInsideFarm && !_isInsideAnyBuilding)
                return;

            using var _pm = FarmPerfDiagnostics.MarkerWorldUpdate.Auto();
            using var _sw = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.WorldUpdate);

            CheckUnscaledLayoutAndRefreshNativeWarnings();

            if (Time.unscaledTime >= _nextShelfVisualCheckTime)
            {
                _nextShelfVisualCheckTime = Time.unscaledTime + 2.0f;
                using var _pmShelf = FarmPerfDiagnostics.MarkerShelfPatch.Auto();
                using var _swShelf = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.ShelfPatch);
                try { GameItemVisualHelper.RefreshBuildingShelvesFast(forceRescan: false); } catch { }
            }

            if (!_isInsideFarm || _coordinator == null || string.IsNullOrEmpty(_currentAddressKey) || Time.timeScale <= 0.001f)
                return;

            float t = Time.time;
            int currentHour = TimeHelper.CurrentHour;

            if (t >= _nextWorkerRescanTime)
            {
                _nextWorkerRescanTime = t + 25f;
                try { RefreshRoomWorkers(); } catch { }
            }

            if (_visualStateDirty || t >= _nextStateSyncTime)
            {
                _nextStateSyncTime = t + 10.0f;
                try { SyncStationVisualStates(); } catch { }
            }

            if (currentHour != _lastStaffCheckHour || t >= _nextStaffCheckTime)
            {
                _lastStaffCheckHour = currentHour;
                _nextStaffCheckTime = t + 10.0f;
                _cachedStaffed = _isRivalFarm
                    ? (currentHour >= 6 && currentHour < 22)
                    : _coordinator.World.IsFarmActivelyStaffedNow(
                        _currentAddressKey!,
                        currentHour,
                        Plugin.AgriModSettings.RequireStaffForFarmWork);
            }

            // Animate ONLY stations that have active animated parts (compact list, enum switch, zero string comparisons)
            if (_animatedStations.Count > 0)
            {
                using var _pmAnim = FarmPerfDiagnostics.MarkerVisualAnimate.Auto();
                float dt = Time.deltaTime;
                for (int i = 0; i < _animatedStations.Count; i++)
                {
                    var st = _animatedStations[i];
                    var animPart = st.AnimPart;
                    if (animPart == null) continue;

                    switch (st.AnimKind)
                    {
                        case StationAnimKind.FanZ:
                            animPart.Rotate(Vector3.forward, 240f * dt, Space.Self);
                            break;
                        case StationAnimKind.CompostX:
                            animPart.Rotate(Vector3.right, 18f * dt, Space.Self);
                            break;
                        case StationAnimKind.AgitatorY:
                            if (_cachedStaffed)
                                animPart.Rotate(Vector3.up, 75f * dt, Space.Self);
                            break;
                        case StationAnimKind.AnimalBob:
                            animPart.localPosition = new Vector3(0f, Mathf.Sin(t * 2.2f + i) * 0.015f, 0f);
                            break;
                    }
                }
            }

            if (!_cachedStaffed || _workableStations.Count == 0 || _workers.Count == 0 || t < _nextNavTime)
                return;

            _nextNavTime = t + 1.5f;

            using var _pmNav = FarmPerfDiagnostics.MarkerWorkerNav.Auto();
            using var _swNav = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.WorkerNav);

            // Guide on-shift indoor employees to walk between physical farm stations via 10_WORKPOINTS
            for (int i = 0; i < _workers.Count; i++)
            {
                var w = _workers[i];
                if (w.Employee == null || !w.Employee.gameObject.activeInHierarchy)
                    continue;

                bool hasPlan = _workerPlan.TryGetValue(w.EmployeeId, out var plan);
                bool needSwitch = !hasPlan ||
                                  plan.StationIndex >= _workableStations.Count ||
                                  t >= plan.NextSwitchTime;

                if (needSwitch)
                {
                    int nextIdx = _workableStations.Count == 1 ? 0 : (((hasPlan ? plan.StationIndex : -1) + 1 + i) % _workableStations.Count);
                    plan = new WorkerPlan
                    {
                        StationIndex = nextIdx,
                        NextSwitchTime = t + 10f + (i % 4) * 3f,
                        HasTargetStandPos = false
                    };
                }

                var target = _workableStations[plan.StationIndex];
                if (target.Transform != null)
                {
                    if (!plan.HasTargetStandPos)
                    {
                        plan.TargetStandPos = FindSafeStandPosition(target, w.Employee.transform.position, 1.30f);
                        plan.HasTargetStandPos = true;
                        _workerPlan[w.EmployeeId] = plan;
                        GuideWorkerToStation(w, target, plan.TargetStandPos, forceSetDestination: true);
                    }
                    else
                    {
                        if (needSwitch)
                            _workerPlan[w.EmployeeId] = plan;
                        GuideWorkerToStation(w, target, plan.TargetStandPos, forceSetDestination: false);
                    }
                }
            }
        }

        private static void GuideWorkerToStation(WorkerEntry worker, StationVisualEntry station, Vector3 standPos, bool forceSetDestination)
        {
            try
            {
                var agent = worker.Agent;
                if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                    return;

                Vector3 workerPos = worker.Employee.transform.position;
                float distSqr = (workerPos - standPos).sqrMagnitude;

                if (distSqr > 0.48f * 0.48f)
                {
                    // Only recalculate NavMesh path when target changed, agent has no active path,
                    // or destination drifted — prevents redundant Detour A* pathfinding every 1.5s.
                    if (forceSetDestination ||
                        (!agent.hasPath && !agent.pathPending) ||
                        (agent.destination - standPos).sqrMagnitude > 0.35f * 0.35f)
                    {
                        agent.stoppingDistance = 0.25f;
                        agent.SetDestination(standPos);
                    }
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
