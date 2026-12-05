#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Biosecurity;
using AgricultureExpansion.Core;
using AgricultureExpansion.Farming;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AgricultureExpansion.UI
{
    public enum FarmDashboardTab
    {
        Overview = 0,
        Crops = 1,
        Livestock = 2,
        Processing = 3,
        Biosecurity = 4,
        StaffAndStock = 5,
        MarketAndRivals = 6,
        University = 7
    }

    /// <summary>
    /// Dedicated non-intrusive Unity Canvas Farm Management Dashboard (Hotkey: F8 or FARM button).
    /// Strictly enforces Physical Factory Farming: UI is used ONLY for monitoring, layout status,
    /// station crop/recipe configuration, livestock housing, repair, and biosecurity treatment.
    /// Zero instant-produce or free-money buttons exist anywhere.
    /// </summary>
    public sealed class FarmDashboardUI : MonoBehaviour
    {
        private FarmSimulationCoordinator? _coordinator;
        private FarmSaveManager? _saveManager;
        private GameObject? _windowRoot;
        private RectTransform? _contentRoot;
        private Text? _headerSubText;
        private Text? _feedbackText;
        private FarmDashboardTab _activeTab = FarmDashboardTab.Overview;
        private int _selectedFarmIndex;
        private int _selectedDeptIndex;
        private Font? _defaultFont;
        private bool _isVisible;

        public static FarmDashboardUI Create(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            var go = new GameObject("AgricultureExpansion_DashboardCanvas");
            DontDestroyOnLoad(go);
            var ui = go.AddComponent<FarmDashboardUI>();
            ui.Initialize(coordinator, saveManager);
            return ui;
        }

        private void Initialize(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            _coordinator = coordinator;
            _saveManager = saveManager;
            _defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 94;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            gameObject.AddComponent<GraphicRaycaster>();

            BuildFloatingToggleButton();
            BuildMainWindow();
            SetWindowVisible(false);
        }

        private void Update()
        {
            try
            {
                if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
                {
                    SetWindowVisible(!_isVisible);
                }
            }
            catch { }
        }

        public void SetWindowVisible(bool visible)
        {
            _isVisible = visible;
            if (_windowRoot != null)
                _windowRoot.SetActive(visible);

            if (visible)
                RefreshView();
        }

        public void OpenToTab(FarmDashboardTab tab)
        {
            _activeTab = tab;
            SetWindowVisible(true);
        }

        public void RefreshView()
        {
            if (!_isVisible || _contentRoot == null || _coordinator == null || _saveManager == null)
                return;

            for (int i = _contentRoot.childCount - 1; i >= 0; i--)
                Destroy(_contentRoot.GetChild(i).gameObject);

            var farms = _saveManager.CurrentData.Farms;
            var compat = _coordinator.World.GetCompatibilityInfo();
            if (_headerSubText != null)
                _headerSubText.text = $"{compat.StatusSummary}  |  Farms: {farms.Count}  |  GPA: {_saveManager.CurrentData.Education.CumulativeGpa:F2}  |  Hotkey: F8";

            // Market & Rivals and Agri University are accessible even before opening a farm!
            if (_activeTab == FarmDashboardTab.MarketAndRivals)
            {
                RenderMarketAndRivalsTab();
                return;
            }

            if (_activeTab == FarmDashboardTab.University)
            {
                RenderUniversityTab();
                return;
            }

            if (farms.Count == 0)
            {
                AddInfoCard(_contentRoot,
                    "No Active Farm Businesses Yet",
                    "To start physical farming:\n" +
                    "1. Rent a Warehouse building in the city.\n" +
                    "2. Open a Farm Business (Hydroponic Farm, Greenhouse, Orchard, Poultry, Dairy, Livestock, or Processing Facility).\n" +
                    "3. Call 'AgriFarm Supply Co.' in your Phone Contacts to order Hydroponic Racks, Pens, Processing Machines, and Farm Storage Racks.\n" +
                    "4. Place equipment inside your warehouse, hire farm workers at a Recruitment Agency, and stock Seeds/Water/Feed on storage racks.");
                return;
            }

            if (_selectedFarmIndex >= farms.Count) _selectedFarmIndex = 0;
            var farm = farms[_selectedFarmIndex];

            // Farm Selector Row
            var selectorRow = CreateHorizontalRow(_contentRoot, 34f);
            AddLabel(selectorRow, $"Selected Farm: {farm.BusinessName} ({farm.Kind}) - {farm.Neighborhood}", 15, FontStyle.Bold, new Color(0.86f, 0.96f, 0.86f), 580f);
            if (farms.Count > 1)
            {
                AddButton(selectorRow, "< Prev Farm", new Color(0.22f, 0.34f, 0.28f), 110f, () =>
                {
                    _selectedFarmIndex = (_selectedFarmIndex - 1 + farms.Count) % farms.Count;
                    RefreshView();
                });
                AddButton(selectorRow, "Next Farm >", new Color(0.22f, 0.34f, 0.28f), 110f, () =>
                {
                    _selectedFarmIndex = (_selectedFarmIndex + 1) % farms.Count;
                    RefreshView();
                });
            }
            AddButton(selectorRow, "Refresh", new Color(0.20f, 0.45f, 0.35f), 90f, () =>
            {
                _coordinator.SyncWithNativeWorld(_saveManager.CurrentData, TimeHelper.CurrentDay);
                RefreshView();
            });

            switch (_activeTab)
            {
                case FarmDashboardTab.Overview:
                    RenderOverview(farm);
                    break;
                case FarmDashboardTab.Crops:
                    RenderCropsTab(farm);
                    break;
                case FarmDashboardTab.Livestock:
                    RenderLivestockTab(farm);
                    break;
                case FarmDashboardTab.Processing:
                    RenderProcessingTab(farm);
                    break;
                case FarmDashboardTab.Biosecurity:
                    RenderBiosecurityTab(farm);
                    break;
                case FarmDashboardTab.StaffAndStock:
                    RenderStaffAndStockTab(farm);
                    break;
            }
        }

        private void RenderOverview(FarmFacilityData farm)
        {
            var kpi = farm.TodayKpi;
            float dailyCosts = kpi.DailyUtilityCost + kpi.DailyMaintenanceCost + kpi.DailyAnimalUpkeepCost + kpi.DailyEmployeeWageEstimate;
            float estNet = kpi.EstimatedOutputValue - dailyCosts;

            AddInfoCard(_contentRoot!,
                "Daily Farm KPIs (In-World Physical Simulation)",
                $"Estimated Output Value: ${kpi.EstimatedOutputValue:N0}   |   Est. Daily Net: ${estNet:N0}\n" +
                $"Utilities: ${kpi.DailyUtilityCost:N0}   |   Maintenance: ${kpi.DailyMaintenanceCost:N0}   |   Animal Upkeep: ${kpi.DailyAnimalUpkeepCost:N0}   |   Staff Wages (Native): ${kpi.DailyEmployeeWageEstimate:N0}/day\n" +
                $"Harvested Today: {kpi.TotalUnitsHarvested} units   |   Processed Today: {kpi.TotalUnitsProcessed} units   |   Waste: {kpi.TotalWasteGenerated}   |   Utilization: {kpi.EquipmentUtilizationPct:F0}%");

            AddInfoCard(_contentRoot!,
                "Environment & Physical Facility Summary",
                $"Temp: {farm.TemperatureC:F1}°C   |   Humidity: {farm.HumidityPct:F0}%   |   Cleanliness: {farm.CleanlinessScore:F0}%   |   Pest Risk: {farm.PestRiskScore:F0}%\n" +
                $"Placed Stations: {farm.Stations.Count}   |   Storage Racks: {farm.StorageRackCount}   |   Cold Storage: {farm.ColdStorageCount}\n" +
                $"Support Units: Water Tanks ({farm.WaterTankCount}), Nutrient Tanks ({farm.NutrientTankCount}), LED Lights ({farm.LedGrowLightCount}), Climate HVAC ({farm.ClimateControlCount}), Ventilation ({farm.VentilationCount})\n" +
                $"Assigned Staff: {farm.AssignedStaffCount} (On-Shift Now: {farm.ActiveOnShiftStaffCount})");

            if (farm.Alerts.Count > 0)
            {
                string alertLines = string.Join("\n", farm.Alerts.Select(a => $"[{a.Severity}] {a.Message}"));
                AddInfoCard(_contentRoot!, $"Active Alerts ({farm.Alerts.Count})", alertLines);
            }
            else
            {
                AddInfoCard(_contentRoot!, "Active Alerts", "All farm systems operating normally.");
            }
        }

        private void RenderCropsTab(FarmFacilityData farm)
        {
            var cropStations = farm.Stations
                .Where(s => s.Kind == StationKind.CropStation || s.Kind == StationKind.OrchardStation)
                .ToList();

            if (cropStations.Count == 0)
            {
                AddInfoCard(_contentRoot!, "No Crop / Orchard Stations Placed",
                    "Order Hydroponic Grow Racks, Vertical Farming Towers, or Indoor Orchard Planters from AgriFarm Supply Co. and place them inside this warehouse.");
                return;
            }

            foreach (var st in cropStations)
            {
                var row = CreateHorizontalRow(_contentRoot!, 46f);
                var validCrops = _coordinator!.Config.Crops
                    .Where(c => st.Kind == StationKind.OrchardStation ? c.IsPerennial : !c.IsPerennial)
                    .ToList();

                AddLabel(row, $"{st.EquipmentId} | Crop: {(string.IsNullOrEmpty(st.SelectedCropId) ? "None" : st.SelectedCropId)} | {st.StatusNote} | Cond: {st.Condition:F0}%", 13, FontStyle.Normal, Color.white, 560f);

                AddButton(row, "Cycle Crop", new Color(0.20f, 0.50f, 0.30f), 100f, () =>
                {
                    if (validCrops.Count == 0) return;
                    int idx = validCrops.FindIndex(c => string.Equals(c.Id, st.SelectedCropId, StringComparison.OrdinalIgnoreCase));
                    var next = validCrops[(idx + 1) % validCrops.Count];
                    _coordinator.Crops.ConfigureStationCrop(st, next.Id, out var err);
                    SetFeedback(string.IsNullOrEmpty(err) ? $"Set {st.EquipmentId} to grow {next.DisplayName}." : err);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

                AddButton(row, st.IsEnabled ? "Disable" : "Enable", st.IsEnabled ? new Color(0.55f, 0.35f, 0.18f) : new Color(0.18f, 0.52f, 0.28f), 85f, () =>
                {
                    st.IsEnabled = !st.IsEnabled;
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

                AddButton(row, "Repair", new Color(0.26f, 0.42f, 0.58f), 75f, () =>
                {
                    _coordinator.TryRepairStation(farm, st, TimeHelper.CurrentDay, out var msg);
                    SetFeedback(msg);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });
            }
        }

        private void RenderLivestockTab(FarmFacilityData farm)
        {
            var pens = farm.Stations.Where(s => s.Kind == StationKind.LivestockPen).ToList();
            if (pens.Count == 0)
            {
                AddInfoCard(_contentRoot!, "No Livestock Pens Placed",
                    "Order Poultry Coops, Dairy Cow Barn Stalls, Livestock Pens, Feed Troughs, and Water Troughs from AgriFarm Supply Co. and place them inside this warehouse.");
                return;
            }

            foreach (var pen in pens)
            {
                var row = CreateHorizontalRow(_contentRoot!, 46f);
                AddLabel(row, $"{pen.EquipmentId} | {pen.AnimalCount}x {(string.IsNullOrEmpty(pen.AnimalTypeId) ? "Empty" : pen.AnimalTypeId)} | Health {pen.AnimalHealth:F0}% | Clean {pen.PenCleanliness:F0}% | {pen.StatusNote}", 13, FontStyle.Normal, Color.white, 540f);

                var compatibleAnimals = _coordinator!.Config.Animals
                    .Where(a => a.SupportedPenIds.Contains(pen.EquipmentId, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                foreach (var animal in compatibleAnimals.Take(2))
                {
                    AddButton(row, $"+1 {animal.DisplayName} (${animal.PurchaseCost:N0})", new Color(0.24f, 0.52f, 0.30f), 145f, () =>
                    {
                        bool ok = _coordinator.Livestock.TryPurchaseAnimals(farm, pen, animal.Id, 1, _coordinator.Economy, TimeHelper.CurrentDay, out var err);
                        SetFeedback(ok ? $"Purchased 1x {animal.DisplayName} into {pen.EquipmentId}." : err);
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    });
                }
            }

            var cleanRow = CreateHorizontalRow(_contentRoot!, 36f);
            AddButton(cleanRow, "Clean All Pens & Remove Manure", new Color(0.22f, 0.48f, 0.62f), 260f, () =>
            {
                _coordinator!.Biosecurity.CleanFacilityAndPens(farm);
                SetFeedback("Cleaned facility and livestock pens; pest risk reduced.");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });
        }

        private void RenderProcessingTab(FarmFacilityData farm)
        {
            var machines = farm.Stations.Where(s => s.Kind == StationKind.ProcessingMachine).ToList();
            if (machines.Count == 0)
            {
                AddInfoCard(_contentRoot!, "No Processing Machines Placed",
                    "Order Washing/Sorting Lines, Industrial Juicers, Dairy Pasteurizers, Packaging Machines, Butchery Stations, or Compost Tumblers from AgriFarm Supply Co.");
                return;
            }

            foreach (var m in machines)
            {
                var row = CreateHorizontalRow(_contentRoot!, 46f);
                var validRecipes = _coordinator!.Config.Recipes
                    .Where(r => string.Equals(r.MachineId, m.EquipmentId, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                AddLabel(row, $"{m.EquipmentId} | Recipe: {(string.IsNullOrEmpty(m.SelectedRecipeId) ? "None" : m.SelectedRecipeId)} | {m.StatusNote} | Cond: {m.Condition:F0}%", 13, FontStyle.Normal, Color.white, 560f);

                AddButton(row, "Cycle Recipe", new Color(0.22f, 0.46f, 0.62f), 105f, () =>
                {
                    if (validRecipes.Count == 0) return;
                    int idx = validRecipes.FindIndex(r => string.Equals(r.Id, m.SelectedRecipeId, StringComparison.OrdinalIgnoreCase));
                    var next = validRecipes[(idx + 1) % validRecipes.Count];
                    _coordinator.Processing.ConfigureMachineRecipe(m, next.Id, out var err);
                    SetFeedback(string.IsNullOrEmpty(err) ? $"Assigned {next.DisplayName} to {m.EquipmentId}." : err);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

                AddButton(row, m.IsEnabled ? "Disable" : "Enable", m.IsEnabled ? new Color(0.55f, 0.35f, 0.18f) : new Color(0.18f, 0.52f, 0.28f), 85f, () =>
                {
                    m.IsEnabled = !m.IsEnabled;
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

                AddButton(row, "Repair", new Color(0.26f, 0.42f, 0.58f), 75f, () =>
                {
                    _coordinator.TryRepairStation(farm, m, TimeHelper.CurrentDay, out var msg);
                    SetFeedback(msg);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });
            }
        }

        private void RenderBiosecurityTab(FarmFacilityData farm)
        {
            int sprayStock = _coordinator!.World.GetPhysicalItemStock(farm.AddressKey, PestAndDiseaseService.PestControlItemId);
            AddInfoCard(_contentRoot!,
                "Biosecurity & Pest Risk",
                $"Facility Cleanliness: {farm.CleanlinessScore:F0}%   |   Pest & Disease Risk: {farm.PestRiskScore:F0}%\n" +
                $"Pest Control Spray in Physical Storage: {sprayStock} unit(s)");

            var infested = farm.Stations.Where(s => s.ActiveIssue != BiosecurityIssueType.None).ToList();
            if (infested.Count == 0)
            {
                AddInfoCard(_contentRoot!, "No Active Outbreaks", "No pests or animal diseases detected at this farm.");
                return;
            }

            foreach (var st in infested)
            {
                var row = CreateHorizontalRow(_contentRoot!, 42f);
                AddLabel(row, $"[ALERT] {st.EquipmentId}: {st.ActiveIssue} (Severity {st.IssueSeverity:F0}%)", 14, FontStyle.Bold, new Color(1f, 0.55f, 0.45f), 580f);
                AddButton(row, "Treat (1x Spray)", new Color(0.72f, 0.26f, 0.22f), 150f, () =>
                {
                    _coordinator.Biosecurity.TryTreatStationIssue(farm, st, _coordinator.World, out var msg);
                    SetFeedback(msg);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });
            }
        }

        private void RenderStaffAndStockTab(FarmFacilityData farm)
        {
            var staff = _coordinator!.World.GetEmployeesAtAddress(farm.AddressKey);
            string staffSummary = staff.Count == 0
                ? "No native employees assigned. Hire Farm Workers at a Recruitment Agency."
                : string.Join("\n", staff.Select(e => $"{e.FullName} | Skill: {e.PrimarySkillName} | ${e.HourlyWage:F0}/hr | {e.AssignedWeeklyHours}h/wk | {(e.IsWorkingNow ? "ON SHIFT" : (e.IsAbsent ? "ABSENT" : "Off Shift"))}"));

            AddInfoCard(_contentRoot!, $"Native Farm Staff ({staff.Count})", staffSummary);

            var keyStockIds = new[]
            {
                ("Water", CropSimulationService.WaterItemId),
                ("Nutrient Solution", CropSimulationService.NutrientItemId),
                ("Organic Fertilizer", CropSimulationService.FertilizerItemId),
                ("Poultry Feed", "agrifarm:itemname_poultryfeed"),
                ("Livestock Feed", "agrifarm:itemname_livestockfeed"),
                ("Pig Feed", "agrifarm:itemname_pigfeed"),
                ("Pest Control Spray", PestAndDiseaseService.PestControlItemId),
                ("Empty Bottles", "agrifarm:itemname_emptybottle"),
                ("Lettuce Seeds", "ba:itemname_lettuceseeds"),
                ("Tomato Seeds", "ba:itemname_tomatoseeds"),
                ("Bag of Lettuce", "ba:itemname_lettuce"),
                ("Bag of Tomatoes", "ba:itemname_tomato"),
                ("Fresh Eggs", "agrifarm:itemname_eggs"),
                ("Milk", "ba:itemname_milk"),
                ("Bottled Milk", "agrifarm:itemname_bottledmilk"),
                ("Manure", "agrifarm:itemname_manure")
            };

            string stockLines = string.Join("   |   ", keyStockIds.Select(k => $"{k.Item1}: {_coordinator.World.GetPhysicalItemStock(farm.AddressKey, k.Item2)}"));
            AddInfoCard(_contentRoot!, "Live Physical Storage Inventory", stockLines);
        }

        private void RenderMarketAndRivalsTab()
        {
            var save = _saveManager!.CurrentData;
            _coordinator!.Competitors.EnsureInitialized(save, TimeHelper.CurrentDay);

            string marketLines = string.Join("\n", save.MarketSnapshots.Select(m =>
                $"{m.DisplayName}: Price ${m.CurrentMarketPrice:F2} (Base ${m.BaseMarketPrice:F2}) | Demand {m.DailyMarketDemand}/d | Supply P:{m.PlayerDailySupply} / AI:{m.CompetitorDailySupply} | Share P:{m.PlayerMarketSharePct:F1}% / AI:{m.CompetitorMarketSharePct:F1}%"));
            AddInfoCard(_contentRoot!, "Shared Agricultural Market (Supply, Demand & Sales-Based Share)", marketLines);

            string compLines = string.Join("\n", save.Competitors.Select(c =>
                $"[Simulated] {c.CompanyName} ({c.Profile}) | {c.PrimaryProductName} @ ${c.SellingPrice:F2} [{c.ProductQuality}] | Cap:{c.DailyProductionCapacity}/d | Staff:{c.EmployeeCount} | Share:{c.MarketSharePct:F1}% | {c.FinancialStatus} / {c.LifecycleStatus}"));
            AddInfoCard(_contentRoot!, $"Competitor Intelligence ({save.Competitors.Count} Companies)", string.IsNullOrEmpty(compLines) ? "No active competitors." : compLines);

            string newsLines = string.Join("\n", save.MarketNews.Take(5).Select(n => $"[Day {n.Day}] {n.Headline}"));
            AddInfoCard(_contentRoot!, "Agricultural Market News", string.IsNullOrEmpty(newsLines) ? "No recent market news." : newsLines);
        }

        private void RenderUniversityTab()
        {
            var save = _saveManager!.CurrentData;
            var edu = save.Education;
            var adapter = _coordinator!.EducationAdapter;

            AddInfoCard(_contentRoot!,
                "Agricultural University — Student Record & Status",
                $"Mode: {adapter.ProviderSummary}\n" +
                $"Location: Campus={(adapter.IsPlayerAtUniversityCampus ? "AT CAMPUS" : "Away")} | Home PC={(adapter.IsPlayerAtHomeComputer ? "AT COMPUTER" : "Away")}\n" +
                $"GPA: {edu.CumulativeGpa:F2} | Credits: {edu.TotalCreditsEarned} | Degrees: {edu.EarnedDegreeIds.Count} | Loan Balance: ${edu.OutstandingLoanBalance:N0} | Scholarships: {edu.ScholarshipsAwardedCount}");

            // Active Enrolled Courses & Timetable Actions
            var active = edu.Enrollments.Where(e => e.Status == CourseEnrollmentStatus.Enrolled).ToList();
            if (active.Count > 0)
            {
                foreach (var enr in active.Take(3))
                {
                    var c = _coordinator.Config.GetCourse(enr.CourseId);
                    if (c == null) continue;
                    var row = CreateHorizontalRow(_contentRoot!, 40f);
                    AddLabel(row, $"{c.CourseId} [{enr.LearningMethod}] Day {c.ScheduleDay} {c.StartHour:00}-{c.EndHour:00} | Att:{enr.AttendanceHistory.Count}/{c.RequiredClasses} | HW:{enr.Assignments.Count(a => a.IsSubmitted)}/{enr.Assignments.Count}", 12, FontStyle.Normal, Color.white, 430f);

                    AddButton(row, "Attend", new Color(0.18f, 0.52f, 0.28f), 72f, () =>
                    {
                        _coordinator.University.TryAttendScheduledClass(edu, c.CourseId, TimeHelper.CurrentDay, TimeHelper.CurrentHour, (int)TimeHelper.CurrentMinute, true, out var msg);
                        SetFeedback(msg);
                        _saveManager.SaveToCurrentGame();
                        RefreshView();
                    });

                    var pendingHw = enr.Assignments.FirstOrDefault(a => !a.IsSubmitted);
                    if (pendingHw != null)
                    {
                        AddButton(row, "Submit HW", new Color(0.24f, 0.46f, 0.68f), 85f, () =>
                        {
                            _coordinator.University.TrySubmitAssignment(edu, c.CourseId, pendingHw.AssignmentId, TimeHelper.CurrentDay, 88f, out var msg);
                            SetFeedback(msg);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        });
                    }

                    if (c.RequiresPractical && !enr.PracticalCompleted)
                    {
                        AddButton(row, "Practical", new Color(0.55f, 0.42f, 0.16f), 78f, () =>
                        {
                            _coordinator.University.TryCompletePracticalTraining(save, c.CourseId, out var msg);
                            SetFeedback(msg);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        });
                    }

                    if (!enr.MidtermTaken)
                    {
                        AddButton(row, "Midterm", new Color(0.42f, 0.30f, 0.64f), 74f, () =>
                        {
                            _coordinator.University.TryTakeExam(edu, c.CourseId, false, 84f, true, out var msg);
                            SetFeedback(msg);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        });
                    }
                    else
                    {
                        AddButton(row, "Final Exam", new Color(0.68f, 0.24f, 0.24f), 86f, () =>
                        {
                            _coordinator.University.TryTakeExam(edu, c.CourseId, true, 86f, true, out var msg);
                            SetFeedback(msg);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        });
                    }
                }
            }

            // Course Catalogue by Department
            var depts = _coordinator.Config.Courses.Select(c => c.Department).Distinct().ToList();
            if (depts.Count > 0)
            {
                if (_selectedDeptIndex >= depts.Count) _selectedDeptIndex = 0;
                string dept = depts[_selectedDeptIndex];

                var deptRow = CreateHorizontalRow(_contentRoot!, 32f);
                AddLabel(deptRow, $"Department Catalogue: {dept}", 14, FontStyle.Bold, new Color(0.75f, 0.95f, 0.78f), 460f);
                AddButton(deptRow, "Next Dept >", new Color(0.22f, 0.38f, 0.30f), 115f, () =>
                {
                    _selectedDeptIndex = (_selectedDeptIndex + 1) % depts.Count;
                    RefreshView();
                });

                var deptCourses = _coordinator.Config.Courses.Where(c => c.Department == dept).Take(4).ToList();
                foreach (var c in deptCourses)
                {
                    var row = CreateHorizontalRow(_contentRoot!, 36f);
                    bool passed = _coordinator.University.IsCoursePassed(edu, c.CourseId);
                    AddLabel(row, $"{c.CourseId}: {c.Name} (${c.Tuition:N0}, {c.Credits}cr, Day {c.ScheduleDay} {c.StartHour:00}-{c.EndHour:00})" + (passed ? " [PASSED]" : ""), 12, FontStyle.Normal, passed ? new Color(0.55f, 0.95f, 0.60f) : Color.white, 560f);
                    if (!passed)
                    {
                        AddButton(row, "On-Campus", new Color(0.18f, 0.48f, 0.30f), 92f, () =>
                        {
                            _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.OnCampus, false, TimeHelper.CurrentDay, out var msg);
                            SetFeedback(msg);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        });
                        AddButton(row, "Online", new Color(0.20f, 0.44f, 0.62f), 74f, () =>
                        {
                            _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, false, TimeHelper.CurrentDay, out var msg);
                            SetFeedback(msg);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        });
                        AddButton(row, "Loan", new Color(0.52f, 0.36f, 0.18f), 64f, () =>
                        {
                            _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, true, TimeHelper.CurrentDay, out var msg);
                            SetFeedback(msg);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        });
                    }
                }
            }

            // Degrees Summary Row
            var degRow = CreateHorizontalRow(_contentRoot!, 34f);
            AddLabel(degRow, $"Degrees ({edu.EarnedDegreeIds.Count}/{_coordinator.Config.Degrees.Count}):", 13, FontStyle.Bold, new Color(0.95f, 0.88f, 0.48f), 140f);
            foreach (var deg in _coordinator.Config.Degrees)
            {
                bool earned = edu.EarnedDegreeIds.Contains(deg.DegreeId);
                AddButton(degRow, earned ? $"{deg.DegreeId} [OK]" : $"Grad {deg.DegreeId}", earned ? new Color(0.18f, 0.56f, 0.28f) : new Color(0.32f, 0.36f, 0.44f), 175f, () =>
                {
                    _coordinator.University.TryGraduateDegree(edu, deg.DegreeId, TimeHelper.CurrentDay, out var msg);
                    SetFeedback(msg);
                    _saveManager.SaveToCurrentGame();
                    RefreshView();
                });
            }
        }

        private void SetFeedback(string msg)
        {
            if (_feedbackText != null)
                _feedbackText.text = msg;
        }

        private void BuildFloatingToggleButton()
        {
            var btnObj = new GameObject("FarmToggleButton");
            btnObj.transform.SetParent(transform, false);
            var rt = btnObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-110f, 18f);
            rt.sizeDelta = new Vector2(84f, 34f);

            var img = btnObj.AddComponent<Image>();
            img.color = new Color(0.14f, 0.52f, 0.28f, 0.94f);

            var btn = btnObj.AddComponent<Button>();
            btn.onClick.AddListener(() => SetWindowVisible(!_isVisible));

            var txtObj = new GameObject("Text");
            txtObj.transform.SetParent(btnObj.transform, false);
            var trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            var txt = txtObj.AddComponent<Text>();
            txt.text = ModLoc.Get("agrifarm.ui.button");
            txt.font = _defaultFont;
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
        }

        private void BuildMainWindow()
        {
            _windowRoot = new GameObject("FarmDashboardWindow");
            _windowRoot.transform.SetParent(transform, false);
            var rt = _windowRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(960f, 640f);

            var bg = _windowRoot.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.12f, 0.10f, 0.96f);

            var vlg = _windowRoot.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header
            var headerRow = CreateHorizontalRow(_windowRoot.transform, 38f);
            AddLabel(headerRow, ModLoc.Get("agrifarm.ui.title"), 20, FontStyle.Bold, new Color(0.52f, 0.94f, 0.56f), 620f);
            AddButton(headerRow, "X Close", new Color(0.62f, 0.20f, 0.20f), 90f, () => SetWindowVisible(false));

            var subRow = CreateHorizontalRow(_windowRoot.transform, 22f);
            _headerSubText = AddLabel(subRow, "", 12, FontStyle.Italic, new Color(0.74f, 0.84f, 0.76f), 900f);

            // Tab Bar
            var tabRow = CreateHorizontalRow(_windowRoot.transform, 34f);
            AddTabButton(tabRow, "Overview", FarmDashboardTab.Overview);
            AddTabButton(tabRow, "Crops", FarmDashboardTab.Crops);
            AddTabButton(tabRow, "Livestock", FarmDashboardTab.Livestock);
            AddTabButton(tabRow, "Processing", FarmDashboardTab.Processing);
            AddTabButton(tabRow, "Biosecurity", FarmDashboardTab.Biosecurity);
            AddTabButton(tabRow, "Staff/Stock", FarmDashboardTab.StaffAndStock);
            AddTabButton(tabRow, "Market/Rivals", FarmDashboardTab.MarketAndRivals);
            AddTabButton(tabRow, "University", FarmDashboardTab.University);

            // Content area
            var contentObj = new GameObject("ContentArea");
            contentObj.transform.SetParent(_windowRoot.transform, false);
            var crt = contentObj.AddComponent<RectTransform>();
            crt.sizeDelta = new Vector2(930f, 470f);
            var clayout = contentObj.AddComponent<LayoutElement>();
            clayout.preferredHeight = 470f;
            clayout.flexibleHeight = 1f;

            var cvlg = contentObj.AddComponent<VerticalLayoutGroup>();
            cvlg.spacing = 8f;
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = false;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;
            _contentRoot = crt;

            // Feedback bar
            var fbRow = CreateHorizontalRow(_windowRoot.transform, 24f);
            _feedbackText = AddLabel(fbRow, "Ready.", 13, FontStyle.Normal, new Color(0.95f, 0.88f, 0.45f), 900f);
        }

        private void AddTabButton(Transform parent, string label, FarmDashboardTab tab)
        {
            AddButton(parent, label, new Color(0.16f, 0.34f, 0.24f), 108f, () =>
            {
                _activeTab = tab;
                RefreshView();
            });
        }

        private Transform CreateHorizontalRow(Transform parent, float height)
        {
            var go = new GameObject("Row");
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            return go.transform;
        }

        private void AddInfoCard(Transform parent, string title, string body)
        {
            var card = new GameObject("Card");
            card.transform.SetParent(parent, false);
            var img = card.AddComponent<Image>();
            img.color = new Color(0.12f, 0.18f, 0.14f, 0.92f);

            var vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 8, 8);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = card.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            AddLabel(card.transform, title, 15, FontStyle.Bold, new Color(0.58f, 0.95f, 0.64f), 890f);
            AddLabel(card.transform, body, 13, FontStyle.Normal, new Color(0.90f, 0.94f, 0.90f), 890f);
        }

        private Text AddLabel(Transform parent, string text, int size, FontStyle style, Color color, float preferredWidth)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = preferredWidth;

            var txt = go.AddComponent<Text>();
            txt.text = text;
            txt.font = _defaultFont;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private void AddButton(Transform parent, string label, Color bgColor, float width, Action onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;

            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick());

            var tgo = new GameObject("Text");
            tgo.transform.SetParent(go.transform, false);
            var trt = tgo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            var txt = tgo.AddComponent<Text>();
            txt.text = label;
            txt.font = _defaultFont;
            txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
        }
    }
}
