#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Core;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using Helpers;
using UnityEngine;
using UnityEngine.AI;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// In-world physical farm controller: scans real placed farm stations & indoor Employees
    /// whenever the player enters a farm warehouse, guides on-shift Employee NavMeshAgents to walk
    /// between active Hydroponic Racks, Orchard Planters, Livestock Pens, Troughs, Processing Machines,
    /// and Compost Bins, and drives visual animations (crop growth scale, fan blades, compost drum, machines).
    /// </summary>
    public sealed class FarmWorldController : MonoBehaviour
    {
        private sealed class StationVisualEntry
        {
            public string EquipmentId { get; set; } = string.Empty;
            public Transform Transform { get; set; } = null!;
            public Transform? AnimPart { get; set; }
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
        private bool _isInsideFarm;
        private bool _cachedStaffed;
        private float _nextNavTime;
        private float _nextRescanTime;
        private float _nextStaffCheckTime;

        private readonly List<StationVisualEntry> _stations = new();
        private readonly List<WorkerEntry> _workers = new();
        private readonly Dictionary<string, (int StationIndex, float NextSwitchTime)> _workerPlan = new(StringComparer.OrdinalIgnoreCase);

        public static FarmWorldController Create(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            var go = new GameObject("AgricultureExpansion_WorldController");
            var ctrl = go.AddComponent<FarmWorldController>();
            ctrl._coordinator = coordinator;
            ctrl._saveManager = saveManager;
            GlobalEvents.onEnterBuildingDelayed += ctrl.HandleEnterBuilding;
            GlobalEvents.onExitBuilding += ctrl.HandleExitBuilding;
            ctrl.RefreshRoomContext();
            return ctrl;
        }

        private void OnDestroy()
        {
            GlobalEvents.onEnterBuildingDelayed -= HandleEnterBuilding;
            GlobalEvents.onExitBuilding -= HandleExitBuilding;
        }

        private void HandleEnterBuilding(Address address) => RefreshRoomContext(address);

        private void HandleExitBuilding(Address _)
        {
            _isInsideFarm = false;
            _currentAddressKey = null;
            _stations.Clear();
            _workers.Clear();
            _workerPlan.Clear();
        }

        public void RefreshRoomContext(Address? address = null)
        {
            _isInsideFarm = false;
            _currentAddressKey = null;
            _stations.Clear();
            _workers.Clear();

            try
            {
                var targetAddr = address;
                if (targetAddr == null && SaveGameManager.Current != null && !string.IsNullOrEmpty(SaveGameManager.Current.CurrentStreetName))
                    targetAddr = new Address(SaveGameManager.Current.CurrentStreetName, SaveGameManager.Current.CurrentStreetNumber);

                if (targetAddr == null)
                    return;

                var reg = BuildingHelper.GetBuildingRegistration(targetAddr);
                if (reg == null || !GameBusinessTypeRegistrar.TryMapBusinessTypeToKind(reg.businessTypeName, out _))
                    return;

                _currentAddressKey = GameFarmWorldAdapter.FormatAddressKey(reg.Address);
                _isInsideFarm = true;
                _nextRescanTime = Time.time + 20f;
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
            _workers.Clear();

            var items = UnityEngine.Object.FindObjectsOfType<ItemController>();
            for (int i = 0; i < items.Length; i++)
            {
                var ic = items[i];
                if (ic == null || string.IsNullOrEmpty(ic.itemName))
                    continue;

                string? eqId = GameEquipmentRegistrar.TryExtractEquipmentId(ic.itemName, _coordinator?.Config);
                if (string.IsNullOrEmpty(eqId))
                    continue;

                var visual = ic.transform.Find("AGRI_Visual_" + eqId);
                _stations.Add(new StationVisualEntry
                {
                    EquipmentId = eqId!,
                    Transform = ic.transform,
                    AnimPart = visual != null ? visual.Find("AnimPart") : null
                });
            }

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

        private void Update()
        {
            if (!_isInsideFarm || _coordinator == null || string.IsNullOrEmpty(_currentAddressKey) || Time.timeScale <= 0.001f)
                return;

            float t = Time.time;

            if (t >= _nextRescanTime)
            {
                _nextRescanTime = t + 20f;
                try { ScanRoomObjects(); } catch { }
            }

            if (t >= _nextStaffCheckTime)
            {
                _nextStaffCheckTime = t + 2.5f;
                _cachedStaffed = _coordinator.World.IsFarmActivelyStaffedNow(
                    _currentAddressKey!,
                    TimeHelper.CurrentHour,
                    Plugin.AgriModSettings.RequireStaffForFarmWork);
            }

            // Animate continuous equipment parts (ventilation fans, climate fans, compost tumbler)
            for (int i = 0; i < _stations.Count; i++)
            {
                var st = _stations[i];
                if (st.AnimPart == null) continue;

                if (st.EquipmentId == "climate_control" || st.EquipmentId == "ventilation_unit")
                {
                    st.AnimPart.Rotate(Vector3.forward, 220f * Time.deltaTime, Space.Self);
                }
                else if (st.EquipmentId == "compost_bin")
                {
                    st.AnimPart.Rotate(Vector3.right, 18f * Time.deltaTime, Space.Self);
                }
                else if (st.EquipmentId == "pasteurizer_machine" || st.EquipmentId == "juicer_machine" || st.EquipmentId == "packaging_machine")
                {
                    if (_cachedStaffed)
                        st.AnimPart.Rotate(Vector3.up, 75f * Time.deltaTime, Space.Self);
                }
            }

            if (!_cachedStaffed || _stations.Count == 0 || _workers.Count == 0 || t < _nextNavTime)
                return;

            _nextNavTime = t + 1.5f;

            // Guide on-shift indoor employees to walk between physical farm stations
            for (int i = 0; i < _workers.Count; i++)
            {
                var w = _workers[i];
                if (w.Employee == null || !w.Employee.gameObject.activeInHierarchy)
                    continue;

                if (!_workerPlan.TryGetValue(w.EmployeeId, out var plan) ||
                    plan.StationIndex >= _stations.Count ||
                    t >= plan.NextSwitchTime)
                {
                    int nextIdx = _stations.Count == 1 ? 0 : ((plan.StationIndex + 1 + i) % _stations.Count);
                    plan = (nextIdx, t + 10f + (i % 4) * 3f);
                    _workerPlan[w.EmployeeId] = plan;
                }

                var target = _stations[plan.StationIndex];
                if (target.Transform != null)
                    GuideWorkerToStation(w, target.Transform, 1.35f);
            }
        }

        private static void GuideWorkerToStation(WorkerEntry worker, Transform targetTf, float standOffset)
        {
            try
            {
                var agent = worker.Agent;
                if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                    return;

                Vector3 workerPos = worker.Employee.transform.position;
                Vector3 standPos = FindSafeStandPosition(targetTf, workerPos, standOffset);
                float distSqr = (workerPos - standPos).sqrMagnitude;

                if (distSqr > 0.50f * 0.50f)
                {
                    agent.stoppingDistance = 0.25f;
                    agent.SetDestination(standPos);
                }
                else
                {
                    if (agent.hasPath)
                        agent.ResetPath();

                    Vector3 lookDir = targetTf.position - workerPos;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.01f)
                        worker.Employee.transform.rotation = Quaternion.LookRotation(lookDir.normalized);

                    if (worker.HasWorkAnimHash && worker.Animator != null && worker.Animator.isActiveAndEnabled)
                        worker.Animator.SetBool(worker.WorkAnimHash, true);
                }
            }
            catch { }
        }

        private static Vector3 FindSafeStandPosition(Transform targetTf, Vector3 workerPos, float standOffset)
        {
            Vector3 center = targetTf.position;
            StandDirs[0] = targetTf.forward;
            StandDirs[1] = -targetTf.forward;
            StandDirs[2] = targetTf.right;
            StandDirs[3] = -targetTf.right;

            Vector3 best = center + targetTf.forward * standOffset;
            float bestDist = float.MaxValue;

            for (int i = 0; i < 4; i++)
            {
                Vector3 candidate = center + StandDirs[i] * standOffset;
                if (NavMesh.SamplePosition(candidate, out var hit, 0.80f, NavMesh.AllAreas))
                {
                    float dx = hit.position.x - center.x;
                    float dz = hit.position.z - center.z;
                    if (dx * dx + dz * dz < 0.85f * 0.85f)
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
