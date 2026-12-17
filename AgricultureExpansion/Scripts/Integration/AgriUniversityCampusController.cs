#nullable enable
using System;
using System.Collections.Generic;
using AgricultureExpansion.Education;
using BigAmbitions.Items;
using Helpers;
using UnityEngine;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Tracks whether the player is physically at the University Campus (EducationDoorController)
    /// or near a Home Computer/Laptop (ItemController) so On-Campus & Online learning rules
    /// work authentically in-world without per-frame allocations.
    /// </summary>
    public sealed class AgriUniversityCampusController : MonoBehaviour
    {
        private AgriEducationAdapter? _adapter;
        private readonly List<Transform> _campusDoors = new();
        private readonly List<Transform> _roomComputers = new();
        private float _nextCheckTime;
        private bool _insideBuilding;

        public static AgriUniversityCampusController Create(AgriEducationAdapter adapter)
        {
            var go = new GameObject("AgricultureExpansion_UniversityCampusController");
            var ctrl = go.AddComponent<AgriUniversityCampusController>();
            ctrl._adapter = adapter;
            GlobalEvents.onEnterBuildingDelayed += ctrl.HandleEnterBuilding;
            GlobalEvents.onExitBuilding += ctrl.HandleExitBuilding;
            ctrl.ScanCampusDoors();
            ctrl.ScanRoomComputers();
            return ctrl;
        }

        private void OnDestroy()
        {
            GlobalEvents.onEnterBuildingDelayed -= HandleEnterBuilding;
            GlobalEvents.onExitBuilding -= HandleExitBuilding;
        }

        private void HandleEnterBuilding(Address _)
        {
            _insideBuilding = true;
            ScanRoomComputers();
            if (_campusDoors.Count == 0)
                ScanCampusDoors();
            _nextCheckTime = 0f;
        }

        private void HandleExitBuilding(Address _)
        {
            _insideBuilding = false;
            _roomComputers.Clear();
            if (_adapter != null)
                _adapter.IsPlayerAtHomeComputer = false;
            _nextCheckTime = 0f;
        }

        private void ScanCampusDoors()
        {
            _campusDoors.Clear();
            try
            {
                var doors = UnityEngine.Object.FindObjectsOfType<EducationDoorController>();
                if (doors != null)
                {
                    foreach (var d in doors)
                        if (d != null) _campusDoors.Add(d.transform);
                }
            }
            catch { }
        }

        private void ScanRoomComputers()
        {
            _roomComputers.Clear();
            try
            {
                IReadOnlyList<ItemController>? items = BuildingManager.Instance != null &&
                                                       BuildingManager.Instance.allItemControllers != null &&
                                                       BuildingManager.Instance.allItemControllers.Count > 0
                    ? BuildingManager.Instance.allItemControllers
                    : UnityEngine.Object.FindObjectsOfType<ItemController>();
                if (items == null) return;

                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    if (it == null || string.IsNullOrEmpty(it.itemName)) continue;
                    bool isComp = it.itemName.IndexOf("computer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  it.itemName.IndexOf("laptop", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isComp)
                    {
                        var def = ItemsGetter.GetByName(it.itemName, suppressError: true);
                        if (def != null && (def.type & ItemType.Computer) != 0)
                            isComp = true;
                    }
                    if (isComp) _roomComputers.Add(it.transform);
                }
            }
            catch { }
        }

        private void Update()
        {
            if (_adapter == null || Time.time < _nextCheckTime)
                return;

            _nextCheckTime = Time.time + 1.0f;

            try
            {
                Vector3 pPos = PlayerHelper.GetPosition();

                bool nearCampus = false;
                for (int i = 0; i < _campusDoors.Count; i++)
                {
                    var d = _campusDoors[i];
                    if (d != null && (pPos - d.position).sqrMagnitude <= 144f)
                    {
                        nearCampus = true;
                        break;
                    }
                }
                _adapter.IsPlayerAtUniversityCampus = nearCampus;

                bool nearComputer = false;
                if (_insideBuilding)
                {
                    for (int i = 0; i < _roomComputers.Count; i++)
                    {
                        var c = _roomComputers[i];
                        if (c != null && (pPos - c.position).sqrMagnitude <= 12.25f)
                        {
                            nearComputer = true;
                            break;
                        }
                    }
                }
                _adapter.IsPlayerAtHomeComputer = nearComputer;
            }
            catch { }
        }
    }
}
