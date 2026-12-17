#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Biosecurity;
using AgricultureExpansion.Core;
using AgricultureExpansion.Farming;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;
using AgricultureExpansion.Production;
using AgricultureExpansion.UI.RloClone;
using AgricultureExpansion.Utilities;
using Localizor;
using UI.Smartphone;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AgricultureExpansion.UI
{
    public enum FarmDashboardTab
    {
        Overview = 0,
        Crops = 1,
        Livestock = 2,
        Processing = 3,
        Biosecurity = 4,
        Staff = 5,
        Storage = 6,
        MarketAndRivals = 7
    }

    /// <summary>
    /// Farm Manager App built directly on Real Life Overhaul's exact Company (บริษัท) UI architecture:
    /// clones Big Ambitions' native MyEmployees via RloAppShell + RloInfoBox + RloDataTable + RloPhoneApp.
    /// Appears natively on both the HUD BizPhone and FullMenu's Top App Bar (Topbar/AppButtons).
    /// </summary>
    public sealed class FarmDashboardUI : MonoBehaviour
    {
        public const string AppId = "AgriFarmApp";

        private static readonly string[] TabLabels =
        {
            "ภาพรวม", "พืชและสวน", "ปศุสัตว์", "แปรรูป", "ชีวภาพ", "พนักงาน", "คลัง", "ตลาด/คู่แข่ง"
        };

        private static readonly RloTableSpec OverviewSpec = new RloTableSpec("Farm", "Overview")
            .Column("ธุรกิจฟาร์ม", 500f, RloTableSort.Text, flexible: true)
            .Column("ประเภท", 320f, RloTableSort.Text)
            .Column("ย่าน", 280f, RloTableSort.Text)
            .Column("อุปกรณ์/พนักงาน", 260f, RloTableSort.Number)
            .Column("ผลผลิตวันนี้", 260f, RloTableSort.Money, sums: true, right: true)
            .Column("สถานะ", 240f, RloTableSort.Text, right: true)
            .Empty("คุณยังไม่มีธุรกิจฟาร์มที่เปิดดำเนินการ — เช่าโกดังแล้วเปิดกิจการฟาร์มเพื่อเริ่มต้น");

        private static readonly RloTableSpec CropsSpec = new RloTableSpec("Farm", "Crops")
            .Column("สถานีปลูก", 420f, RloTableSort.Text)
            .Column("ชนิดพืช", 300f, RloTableSort.Text)
            .Column("คุณภาพ", 200f, RloTableSort.Text)
            .Column("สภาพ", 180f, RloTableSort.Number, right: true)
            .Column("สถานะการทำงาน", 480f, RloTableSort.Text, flexible: true)
            .Empty("ยังไม่มีชั้นปลูกไฮโดรโปนิกส์หรือกระบะสวนผลไม้วางในฟาร์มนี้");

        private static readonly RloTableSpec LivestockSpec = new RloTableSpec("Farm", "Livestock")
            .Column("คอกสัตว์", 400f, RloTableSort.Text)
            .Column("สัตว์ในคอก", 320f, RloTableSort.Text)
            .Column("สุขภาพ", 200f, RloTableSort.Number, right: true)
            .Column("ความสะอาด", 220f, RloTableSort.Number, right: true)
            .Column("สถานะ", 460f, RloTableSort.Text, flexible: true)
            .Empty("ยังไม่มีคอกสัตว์วางในฟาร์มนี้");

        private static readonly RloTableSpec ProcessingSpec = new RloTableSpec("Farm", "Processing")
            .Column("สายการผลิต", 210f, RloTableSort.Custom)
            .Column("เครื่องจักรแปรรูป", 400f, RloTableSort.Text)
            .Column("สูตรผลิต", 320f, RloTableSort.Text)
            .Column("สภาพ", 150f, RloTableSort.Number, right: true)
            .Column("สถานะการผลิต", 480f, RloTableSort.Text, flexible: true)
            .Filter("ทุกสายการผลิต")
            .Order(0, true)
            .Empty("ยังไม่มีเครื่องจักรแปรรูปหรือถังหมักปุ๋ยวางในฟาร์มนี้");

        private static readonly RloTableSpec BiosecuritySpec = new RloTableSpec("Farm", "Biosecurity")
            .Column("สถานีที่พบปัญหา", 440f, RloTableSort.Text)
            .Column("ชนิดศัตรูพืช / โรค", 360f, RloTableSort.Text)
            .Column("ความรุนแรง", 220f, RloTableSort.Number, right: true)
            .Column("การแก้ไข", 500f, RloTableSort.None, flexible: true)
            .Empty("ไม่พบปัญหาโรคพืช แมลงศัตรูพืช หรือโรคสัตว์ในขณะนี้");

        private static readonly RloTableSpec StaffSpec = new RloTableSpec("Farm", "Staff")
            .Column("รายการ (รถขนส่ง / โกดังปลายทาง / พนักงาน)", 760f, RloTableSort.Text, flexible: true)
            .Column("รายละเอียด", 640f, RloTableSort.None, right: true)
            .Empty("ยังไม่มีธุรกิจฟาร์ม");

        private static readonly RloTableSpec StorageSpec = new RloTableSpec("Farm", "Storage")
            .Column("รายการสินค้าในคลัง", 400f, RloTableSort.Text, flexible: true)
            .Column("หมวดหมู่", 160f, RloTableSort.Text)
            .Column("ในคลัง", 170f, RloTableSort.Number, right: true)
            .Column("การส่งออก", 290f, RloTableSort.Text)
            .Column("เก็บไม่เกิน", 190f, RloTableSort.Number, right: true)
            .Column("จำนวน/รอบ", 190f, RloTableSort.Number, right: true)
            .Filter("ทุกหมวดหมู่", new[] { "แปรรูป", "ผลผลิต", "วัตถุดิบ", "เมล็ดพันธุ์" })
            .Order(2, false)
            .Empty("ยังไม่มีรายการสินค้าในคลังของฟาร์มนี้");

        private static readonly RloTableSpec MarketSpec = new RloTableSpec("Farm", "Market")
            .Column("บริษัทคู่แข่ง [Simulated]", 580f, RloTableSort.Text, flexible: true)
            .Column("ราคาตลาด", 240f, RloTableSort.Money, right: true)
            .Column("ส่วนแบ่งตลาด", 240f, RloTableSort.Number, right: true)
            .Column("สถานะ / ข้อมูลตลาด", 500f, RloTableSort.Text, right: true)
            .Empty("ยังไม่มีข้อมูลคู่แข่งในตลาด");

        private FarmSimulationCoordinator? _coordinator;
        private FarmSaveManager? _saveManager;

        private RloPhoneApp? _phoneApp;
        private RloAppShell? _shell;
        private RloDataTable? _table;
        private readonly List<RloTableRow> _rows = new(64);
        private readonly List<RloTableRow> _pool = new(64);

        private FarmDashboardTab _activeTab = FarmDashboardTab.Overview;
        private int _selectedFarmIndex;
        private string? _selectedStationId;
        private string? _selectedStockItemId;
        private string _statusMessage = string.Empty;
        private bool _statusIsError;
        private float _nextInstallCheck;
        private bool _writing;

        public bool IsOpen => _phoneApp != null && _phoneApp.Showing;

        public static FarmDashboardUI Create(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            var go = new GameObject("AgricultureExpansion_FarmAppRoot");
            DontDestroyOnLoad(go);
            var ui = go.AddComponent<FarmDashboardUI>();
            ui.Initialize(coordinator, saveManager);
            return ui;
        }

        private void Initialize(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            _coordinator = coordinator;
            _saveManager = saveManager;
            LocalizorManager.OnLanguageChanged += HandleLanguageChanged;

            string lbl = ModLoc.Get("agrifarm.ui.button");
            var icon = FarmIconGenerator.GetOrCreateFarmSprite();
            _phoneApp = new RloPhoneApp(AppId, lbl, icon, BuildPanel, OnOpened, OnClosed);
        }

        private void OnDestroy()
        {
            LocalizorManager.OnLanguageChanged -= HandleLanguageChanged;
            _phoneApp?.Remove();
            _phoneApp = null;
        }

        private void HandleLanguageChanged()
        {
            _phoneApp?.SetTitle(ModLoc.Get("agrifarm.ui.button"));
            if (IsOpen) RefreshView();
        }

        private void Update()
        {
            try
            {
                if (_phoneApp != null && !_phoneApp.Installed && Time.unscaledTime >= _nextInstallCheck)
                {
                    _nextInstallCheck = Time.unscaledTime + 1.5f;
                    if (_phoneApp.TryInstall())
                        UpdatePhoneBadge();
                }

                var kb = Keyboard.current;
                if (kb != null && kb.f9Key.wasPressedThisFrame)
                {
                    if (!GameManager.ShouldBlockKeyboardShortcuts() && !GameManager.HasInputSelected())
                        ToggleWindow();
                }
            }
            catch { }
        }

        private GameObject? BuildPanel(FullMenu menu, Transform dormant)
        {
            _shell = RloAppShell.Make(menu, dormant, AppId, RloLookRules.CompanyAccent);
            _table = RloDataTable.On(_shell, "Farm");
            if (_shell == null || _table == null || !_shell.SetTabCount(TabLabels.Length) || !_shell.SetColumns(OverviewSpec))
                return null;

            _table.Money = amount => $"${amount:N0}";
            _table.SelectionLost = () =>
            {
                _selectedStationId = null;
                _selectedStockItemId = null;
                RefreshView();
            };
            _table.onRowSelected.AddListener(row => RloUiClone.Safe(() => OnRowClicked(row)));

            for (int i = 0; i < TabLabels.Length; i++)
            {
                int tabIdx = i;
                RloUiClone.Words(_shell.TabLabels[i], TabLabels[i]);
                RloUiClone.Rewire(_shell.Tabs[i], () =>
                {
                    _activeTab = (FarmDashboardTab)tabIdx;
                    _selectedStationId = null;
                    _selectedStockItemId = null;
                    _statusMessage = string.Empty;
                    RefreshView();
                });
            }
            return _shell.Root;
        }

        private void OnOpened()
        {
            if (_coordinator != null && _saveManager != null)
                _coordinator.SyncWithNativeWorld(_saveManager.CurrentData, TimeHelper.CurrentDay, Plugin.AgriModSettings.RequireConnectedProductionLines);
            RefreshView();
        }

        private void OnClosed()
        {
            _statusMessage = string.Empty;
        }

        private void UpdatePhoneBadge()
        {
            if (_phoneApp == null || _saveManager == null) return;
            int alerts = _saveManager.CurrentData.Farms.Sum(f => f.Alerts.Count);
            _phoneApp.SetBadge(alerts);
        }

        public void ToggleWindow()
        {
            if (_phoneApp == null) return;
            if (IsOpen) _phoneApp.Close();
            else _phoneApp.Open();
        }

        public void OpenToTab(FarmDashboardTab tab)
        {
            _activeTab = tab;
            _selectedStationId = null;
            _selectedStockItemId = null;
            _statusMessage = string.Empty;
            _phoneApp?.Open();
            RefreshView();
        }

        public void SetWindowVisible(bool visible)
        {
            if (_phoneApp == null) return;
            if (visible) _phoneApp.Open();
            else _phoneApp.Close();
        }

        private void OnRowClicked(RloTableRow? row)
        {
            if (row == null || !row.Pick)
            {
                _table?.ClearSelection();
                return;
            }
            if (row.Id.StartsWith("farm:", StringComparison.Ordinal))
            {
                _selectedFarmIndex = row.Index;
                _selectedStationId = null;
                _selectedStockItemId = null;
                RefreshView();
            }
            else if (row.Id.StartsWith("st:", StringComparison.Ordinal))
            {
                _selectedStationId = row.Id.Substring(3);
                _selectedStockItemId = null;
                RefreshView();
            }
            else if (row.Id.StartsWith("inv:", StringComparison.Ordinal))
            {
                _selectedStockItemId = row.Id.Substring(4);
                _selectedStationId = null;
                RefreshView();
            }
            else if (row.Id.StartsWith("wh:", StringComparison.Ordinal))
            {
                var save = _saveManager?.CurrentData;
                if (save != null && _selectedFarmIndex < save.Farms.Count && _coordinator != null)
                {
                    var farm = save.Farms[_selectedFarmIndex];
                    string whAddr = row.Id.Substring(3);
                    if (FarmWarehouseDispatchService.IsImporterExportDestination(whAddr))
                    {
                        farm.DestinationWarehouseAddressKey = FarmWarehouseDispatchService.ImporterExportAddressKey;
                        farm.DestinationWarehouseName = FarmWarehouseDispatchService.ImporterExportDisplayName;
                        farm.AutoDispatchToWarehouse = true;
                        _coordinator.Dispatch.SyncLogisticsSnapshot(farm, _coordinator.World, Plugin.AgriModSettings.RequireStaffForFarmWork);
                        SetBanner($"ตั้งค่าส่งขายอัตโนมัติจาก {farm.BusinessName} -> {FarmWarehouseDispatchService.ImporterExportDisplayName}");
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    }
                    else
                    {
                        var wh = _coordinator.World.GetPlayerDestinationWarehouses()
                            .FirstOrDefault(w => string.Equals(w.AddressKey, whAddr, StringComparison.OrdinalIgnoreCase));
                        if (wh != null)
                        {
                            farm.DestinationWarehouseAddressKey = wh.AddressKey;
                            farm.DestinationWarehouseName = wh.BusinessName;
                            farm.AutoDispatchToWarehouse = true;
                            _coordinator.Dispatch.SyncLogisticsSnapshot(farm, _coordinator.World, Plugin.AgriModSettings.RequireStaffForFarmWork);
                            SetBanner($"ตั้งค่าส่งผลผลิตอัตโนมัติจาก {farm.BusinessName} -> โกดัง {wh.BusinessName}");
                            _saveManager!.SaveToCurrentGame();
                            RefreshView();
                        }
                    }
                }
            }
        }

        private void SetBanner(string message, bool isError = false)
        {
            _statusMessage = message;
            _statusIsError = isError;
        }

        private RloTableRow NewRow(string id, bool pick = true)
        {
            RloTableRow row;
            if (_pool.Count > 0)
            {
                row = _pool[_pool.Count - 1];
                _pool.RemoveAt(_pool.Count - 1);
            }
            else
            {
                row = new RloTableRow();
            }
            row.Reset(id);
            row.Pick = pick;
            row.Index = _rows.Count;
            _rows.Add(row);
            return row;
        }

        public void RefreshView()
        {
            UpdatePhoneBadge();
            if (!IsOpen || _shell == null || _table == null || _writing || _coordinator == null || _saveManager == null)
                return;

            _writing = true;
            try
            {
                for (int i = 0; i < _rows.Count; i++) _pool.Add(_rows[i]);
                _rows.Clear();

                var save = _saveManager.CurrentData;
                var farms = save.Farms;
                int totalAlerts = farms.Sum(f => f.Alerts.Count);
                if (_selectedFarmIndex >= farms.Count) _selectedFarmIndex = 0;
                var selectedFarm = farms.Count > 0 ? farms[_selectedFarmIndex] : null;
                if (selectedFarm != null)
                {
                    _coordinator.Dispatch.SyncLogisticsSnapshot(
                        selectedFarm,
                        _coordinator.World,
                        Plugin.AgriModSettings.RequireStaffForFarmWork);
                }

                _shell.ShowTab((int)_activeTab);
                RloUiClone.Words(_shell.Header, $"ฟาร์ม: {farms.Count}  •  แจ้งเตือน: {totalAlerts}");

                RloInfoBox box = _shell.Box;
                box.Clear();

                if (!string.IsNullOrEmpty(_statusMessage))
                {
                    box.Line(_statusMessage, _statusIsError ? RloCellTone.Red : RloCellTone.Green);
                }

                WriteLeftCard(box, save, selectedFarm);
                box.Done();

                string? selectedRowId = null;
                RloTableSpec spec;
                switch (_activeTab)
                {
                    case FarmDashboardTab.Crops:
                        spec = CropsSpec;
                        BuildCropsRows(selectedFarm, ref selectedRowId);
                        break;
                    case FarmDashboardTab.Livestock:
                        spec = LivestockSpec;
                        BuildLivestockRows(selectedFarm, ref selectedRowId);
                        break;
                    case FarmDashboardTab.Processing:
                        spec = ProcessingSpec;
                        BuildProcessingRows(selectedFarm, ref selectedRowId);
                        break;
                    case FarmDashboardTab.Biosecurity:
                        spec = BiosecuritySpec;
                        BuildBiosecurityRows(selectedFarm, ref selectedRowId);
                        break;
                    case FarmDashboardTab.Staff:
                        spec = StaffSpec;
                        BuildStaffRows(selectedFarm);
                        break;
                    case FarmDashboardTab.Storage:
                        spec = StorageSpec;
                        BuildStorageRows(selectedFarm, ref selectedRowId);
                        break;
                    case FarmDashboardTab.MarketAndRivals:
                        spec = MarketSpec;
                        BuildMarketRows(save);
                        break;
                    default:
                        spec = OverviewSpec;
                        BuildOverviewRows(farms, ref selectedRowId);
                        break;
                }

                _table.Show(spec, _rows, selectedRowId);
            }
            finally
            {
                _writing = false;
            }
        }

        // ---------------- LEFT WHITE INSPECTOR CARD (EXACT RLO COMPANY INFOBOX) ----------------

        private void WriteLeftCard(RloInfoBox box, FarmSaveData save, FarmFacilityData? farm)
        {
            if (farm != null && !string.IsNullOrEmpty(_selectedStockItemId))
            {
                WriteStockItemInspector(box, farm, _selectedStockItemId!);
                return;
            }

            if (farm != null && !string.IsNullOrEmpty(_selectedStationId))
            {
                var st = farm.Stations.FirstOrDefault(s => s.InstanceId == _selectedStationId);
                if (st != null)
                {
                    WriteStationInspector(box, farm, st);
                    return;
                }
            }

            var compat = _coordinator!.World.GetCompatibilityInfo();
            box.Header(farm != null ? farm.BusinessName : "ธุรกิจฟาร์มเกษตร");
            if (farm != null)
            {
                box.Chip(farm.IsTemporarilyClosed ? "ปิดชั่วคราว" : "เปิดดำเนินการ",
                    farm.IsTemporarilyClosed ? RloCellTone.Red : RloCellTone.Green);
                box.Subtitle($"{GameBusinessTypeRegistrar.GetLocalizedDisplayName()} • {(string.IsNullOrEmpty(farm.Neighborhood) ? "ในเมือง" : FormatNeighborhood(farm.Neighborhood))}");
            }

            // Section 1: สิ่งที่ต้องจัดการ
            box.SectionWords("สิ่งที่ต้องจัดการ");
            if (farm == null || farm.Alerts.Count == 0)
            {
                box.Note("วันนี้ไม่มีเรื่องต้องจัดการ");
            }
            else
            {
                foreach (var a in farm.Alerts.Take(4))
                {
                    var tone = a.Severity == FarmAlertSeverity.Critical ? RloCellTone.Red : RloCellTone.Yellow;
                    foreach (var line in FormatAlertLines(farm, a))
                    {
                        box.Line(line, tone);
                    }
                }
            }

            // Section 2: ภาพรวม
            box.SectionWords("ภาพรวม");
            int totalStaff = save.Farms.Sum(f => f.AssignedStaffCount);
            int totalStations = save.Farms.Sum(f => f.Stations.Count);
            float estOutput = farm?.TodayKpi.EstimatedOutputValue ?? 0f;
            float estCosts = farm != null
                ? (farm.TodayKpi.DailyUtilityCost + farm.TodayKpi.DailyMaintenanceCost +
                   farm.TodayKpi.DailyAnimalUpkeepCost + farm.TodayKpi.DailyEmployeeWageEstimate)
                : 0f;

            box.RowWords("ธุรกิจฟาร์ม", save.Farms.Count.ToString());
            box.RowWords("พนักงานทั้งหมด", totalStaff.ToString());
            box.RowWords("อุปกรณ์ที่วางจริง", totalStations.ToString());
            if (farm != null)
            {
                int maxCap = Mathf.FloorToInt(farm.AssignedStaffStationCapacity);
                int activeCap = Mathf.FloorToInt(farm.ActiveStaffStationCapacity);
                box.RowWords("กำลังดูแลเครื่อง (3-9/คน)", $"{farm.Stations.Count} / {maxCap} เครื่อง (เข้ากะ {activeCap})",
                    maxCap >= farm.Stations.Count ? RloCellTone.Green : RloCellTone.Yellow);
                if (farm.ActiveOperatorAvgSkillPct >= 0f)
                {
                    var b = FarmConfigLoader.GetCached()?.Balance ?? new BalanceConfig();
                    float t = Mathf.Clamp01(farm.ActiveOperatorAvgSkillPct / 100f);
                    float spd = b.OperatorSkillSpeedAtZero + (b.OperatorSkillSpeedAtMax - b.OperatorSkillSpeedAtZero) * t;
                    float outp = b.OperatorSkillOutputAtZero + (b.OperatorSkillOutputAtMax - b.OperatorSkillOutputAtZero) * t;
                    box.RowWords("ทักษะช่างคุมเครื่อง (เข้ากะ)",
                        $"{farm.ActiveOperatorAvgSkillPct:F0}% → เร็ว x{spd * b.ProcessingSpeedMultiplier:F2} / ผลผลิต x{outp * b.ProcessingOutputMultiplier:F2}",
                        farm.ActiveOperatorAvgSkillPct >= 70f ? RloCellTone.Green : (farm.ActiveOperatorAvgSkillPct >= 40f ? RloCellTone.Plain : RloCellTone.Yellow));
                }
                else
                {
                    box.RowWords("ทักษะช่างคุมเครื่อง (เข้ากะ)", "ไม่มีพนักงานเข้ากะ", RloCellTone.Yellow);
                }
                box.RowWords("มูลค่าผลผลิตวันนี้", $"${estOutput:N0}", RloCellTone.Green);
                float net = estOutput - estCosts;
                box.RowWords("กำไรสุทธิคาดการณ์/วัน", $"${net:N0}", net >= 0f ? RloCellTone.Green : RloCellTone.Red);
            }

            // Section 3: สิ่งแวดล้อมและระบบสนับสนุน
            box.SectionWords("สิ่งแวดล้อมและระบบสนับสนุน");
            if (farm == null)
            {
                box.Note("1. เช่าอาคารโกดัง (Warehouse) ในเมือง\n2. เปิดกิจการฟาร์ม (ไฮโดรโปนิกส์ / สวนผลไม้ / ปศุสัตว์ / แปรรูป)\n3. โทรสั่งอุปกรณ์จาก 'บริษัท AgriFarm Supply' ในรายชื่อผู้ติดต่อ");
            }
            else
            {
                box.RowWords("อุณหภูมิ / ความชื้น", $"{farm.TemperatureC:F1}°C / {farm.HumidityPct:F0}%");
                box.RowWords("ความสะอาด", $"{farm.CleanlinessScore:F0}%", farm.CleanlinessScore >= 70f ? RloCellTone.Green : RloCellTone.Yellow);
                box.RowWords("ความเสี่ยงศัตรูพืช", $"{farm.PestRiskScore:F0}%", farm.PestRiskScore >= 50f ? RloCellTone.Red : RloCellTone.Plain);
                box.RowWords("ชั้นวาง Native / ตู้แช่เย็น", $"{farm.StorageRackCount} / {farm.ColdStorageCount}");
                box.RowWords("สายการผลิตที่เชื่อมต่อ", $"{farm.ActiveProductionLineCount} สาย (สายพาน {farm.ConveyorCount})",
                    farm.ActiveProductionLineCount > 0 ? RloCellTone.Green : RloCellTone.Plain);
                box.RowWords("ความเข้ากันได้", compat.IsRLODetected ? $"RLO v{compat.RLOVersion}" : "Vanilla Rules");

                // Section 4: ขนส่งผลผลิตไปโกดังปลายทาง (Vehicle + Driver Auto-Dispatch)
                box.SectionWords("ขนส่งผลผลิตไปโกดัง");
                string destLabel = string.IsNullOrWhiteSpace(farm.DestinationWarehouseName)
                    ? "ยังไม่ได้เลือก"
                    : farm.DestinationWarehouseName;
                box.RowWords("โกดังปลายทาง", destLabel,
                    string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey) ? RloCellTone.Plain : RloCellTone.Green);
                box.RowWords("ส่งอัตโนมัติ", farm.AutoDispatchToWarehouse ? "เปิดอยู่" : "ปิดอยู่",
                    farm.AutoDispatchToWarehouse ? RloCellTone.Green : RloCellTone.Plain);
                box.RowWords("โหมดการส่ง", FormatDispatchMode(farm.DispatchMode), RloCellTone.Green);
                int displayBoxes = farm.ActiveVehicleCargoBoxesPerTrip > 0
                    ? farm.ActiveVehicleCargoBoxesPerTrip
                    : farm.TotalVehicleCargoBoxes;
                string fleetText = farm.AssignedDriverCount > 0
                    ? $"รถ {farm.AssignedVehicleCount} คัน (จุ {displayBoxes} กล่อง/รอบ) • คนขับ {farm.AssignedDriverCount} คน (เข้ากะ {farm.ActiveDriverCount})"
                    : $"รถ {farm.AssignedVehicleCount} คัน (จุ {displayBoxes} กล่อง/รอบ) • ยังไม่มีคนขับ";
                RloCellTone fleetTone = farm.AssignedVehicleCount > 0 && farm.ActiveDriverCount > 0
                    ? RloCellTone.Green
                    : (farm.AssignedVehicleCount > 0 && farm.AssignedDriverCount > 0 ? RloCellTone.Yellow : RloCellTone.Red);
                box.RowWords("รถขนส่ง / คนขับ", fleetText, fleetTone);
                box.RowWords("ส่งออกวันนี้", $"{farm.TodayUnitsDispatched} ชิ้น",
                    farm.TodayUnitsDispatched > 0 ? RloCellTone.Green : RloCellTone.Plain);
                if (farm.TodayExportRevenue > 0f)
                    box.RowWords("รายได้ขายส่ง Import วันนี้", $"+${farm.TodayExportRevenue:N0}", RloCellTone.Green);
                if (!string.IsNullOrWhiteSpace(farm.LastDispatchSummary))
                    box.Note($"สถานะล่าสุด: {farm.LastDispatchSummary}");
            }

            // Footer buttons (moved automatically to Foot by RloInfoBox)
            if (farm != null)
            {
                Transform logisticsRow = box.ButtonRow();
                RloInfoBox.Button(logisticsRow, RloInfoBox.Additional, "เลือกปลายทางส่ง", () =>
                {
                    var destinations = new List<(string Key, string Name)>();
                    foreach (var w in _coordinator.World.GetPlayerDestinationWarehouses())
                        destinations.Add((w.AddressKey, w.BusinessName));
                    destinations.Add((FarmWarehouseDispatchService.ImporterExportAddressKey, FarmWarehouseDispatchService.ImporterExportDisplayName));

                    int idx = destinations.FindIndex(d =>
                        string.Equals(d.Key, farm.DestinationWarehouseAddressKey, StringComparison.OrdinalIgnoreCase));
                    if (idx < 0)
                    {
                        var pick = destinations[0];
                        farm.DestinationWarehouseAddressKey = pick.Key;
                        farm.DestinationWarehouseName = pick.Name;
                        SetBanner($"เลือกปลายทางส่ง: {pick.Name}");
                    }
                    else if (idx + 1 < destinations.Count)
                    {
                        var pick = destinations[idx + 1];
                        farm.DestinationWarehouseAddressKey = pick.Key;
                        farm.DestinationWarehouseName = pick.Name;
                        SetBanner($"เปลี่ยนปลายทางส่งเป็น: {pick.Name}");
                    }
                    else
                    {
                        farm.DestinationWarehouseAddressKey = string.Empty;
                        farm.DestinationWarehouseName = string.Empty;
                        farm.AutoDispatchToWarehouse = false;
                        SetBanner("ยกเลิกการเลือกปลายทางส่งแล้ว");
                    }

                    _coordinator.Dispatch.SyncLogisticsSnapshot(farm, _coordinator.World, Plugin.AgriModSettings.RequireStaffForFarmWork);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

                RloInfoBox.Button(logisticsRow, farm.AutoDispatchToWarehouse ? RloInfoBox.Negative : RloInfoBox.Positive,
                    farm.AutoDispatchToWarehouse ? "ปิดส่งอัตโนมัติ" : "เปิดส่งอัตโนมัติ", () =>
                    {
                        if (!farm.AutoDispatchToWarehouse && string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey))
                        {
                            var warehouses = _coordinator.World.GetPlayerDestinationWarehouses();
                            if (warehouses.Count > 0)
                            {
                                farm.DestinationWarehouseAddressKey = warehouses[0].AddressKey;
                                farm.DestinationWarehouseName = warehouses[0].BusinessName;
                            }
                            else
                            {
                                farm.DestinationWarehouseAddressKey = FarmWarehouseDispatchService.ImporterExportAddressKey;
                                farm.DestinationWarehouseName = FarmWarehouseDispatchService.ImporterExportDisplayName;
                            }
                        }

                        farm.AutoDispatchToWarehouse = !farm.AutoDispatchToWarehouse;
                        _coordinator.Dispatch.SyncLogisticsSnapshot(farm, _coordinator.World, Plugin.AgriModSettings.RequireStaffForFarmWork);
                        if (farm.AutoDispatchToWarehouse && farm.ActiveDriverCount > 0 &&
                            string.Equals(farm.LastDispatchSummary, "Waiting for on-shift driver", StringComparison.OrdinalIgnoreCase))
                        {
                            farm.LastDispatchSummary = "พร้อมส่งของในชั่วโมงถัดไป";
                        }
                        SetBanner(farm.AutoDispatchToWarehouse
                            ? $"เปิดส่งผลผลิตอัตโนมัติ -> {farm.DestinationWarehouseName} (ทำงานเมื่อมีรถ + คนขับเข้ากะ)"
                            : "ปิดการส่งผลผลิตอัตโนมัติแล้ว");
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    });

                RloInfoBox.Button(logisticsRow, RloInfoBox.Additional, "สลับโหมดส่ง", () =>
                {
                    farm.DispatchMode = farm.DispatchMode switch
                    {
                        FarmDispatchMode.AllOutputs => FarmDispatchMode.KeepProcessingInputs,
                        FarmDispatchMode.KeepProcessingInputs => FarmDispatchMode.ProcessedOnly,
                        _ => FarmDispatchMode.AllOutputs
                    };
                    string desc = farm.DispatchMode switch
                    {
                        FarmDispatchMode.KeepProcessingInputs => "เก็บวัตถุดิบที่เครื่องแปรรูปใช้อยู่ไว้ 100% (ส่งของแปรรูป + ผลผลิตอื่นที่ไม่ได้แปรรูป)",
                        FarmDispatchMode.ProcessedOnly => "ส่งเฉพาะสินค้าแปรรูปเสร็จแล้ว (ไม่ส่งพืชผล/ของสด)",
                        _ => "ส่งทั้งหมด (สินค้าแปรรูป + ผลผลิตสดส่วนเกิน)"
                    };
                    SetBanner($"เปลี่ยนโหมดการส่งของ {farm.BusinessName} เป็น: {FormatDispatchMode(farm.DispatchMode)} — {desc}");
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });
            }

            Transform row = box.ButtonRow();
            RloInfoBox.Button(row, RloInfoBox.Positive, "ทำความสะอาดคอก", () =>
            {
                if (farm == null) return;
                _coordinator.Biosecurity.CleanFacilityAndPens(farm);
                SetBanner("ทำความสะอาดฟาร์มและคอกสัตว์เรียบร้อยแล้ว ความเสี่ยงโรค/แมลงลดลง");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, interactable: farm != null);

            RloInfoBox.Button(row, RloInfoBox.Additional, "รีเฟรชข้อมูล", () =>
            {
                _coordinator.SyncWithNativeWorld(_saveManager!.CurrentData, TimeHelper.CurrentDay, Plugin.AgriModSettings.RequireConnectedProductionLines, Plugin.AgriModSettings.RequireStaffForFarmWork);
                SetBanner("ซิงค์ข้อมูลอุปกรณ์และพนักงานในอาคารฟาร์มเรียบร้อยแล้ว");
                RefreshView();
            });

            if (Integration.RLOHiringBridge.IsAvailable)
            {
                RloInfoBox.Button(row, RloInfoBox.Positive, "เปิดตำแหน่งงาน (RLO)", () =>
                {
                    Integration.RLOHiringBridge.TryOpenRLORolesApp(tab: 1, pick: null);
                });
            }

            box.GuideLink(_activeTab == FarmDashboardTab.Storage
                ? "คลิกที่สินค้าทางขวาเพื่อตั้งค่าส่งโกดัง / ขาย Importer และจำนวนต่อรอบ [F9]"
                : "คลิกที่แถวฟาร์มหรืออุปกรณ์เพื่อจัดการรายละเอียด [F9]");
        }

        private void WriteStockItemInspector(RloInfoBox box, FarmFacilityData farm, string itemId)
        {
            int qty = _coordinator!.World.GetPhysicalItemStock(farm.AddressKey, itemId);
            int boxSize = Math.Max(1, _coordinator.World.GetItemBoxSize(itemId));
            float wholesalePrice = _coordinator.World.GetItemWholesalePrice(itemId);
            var rule = FarmWarehouseDispatchService.GetItemRule(farm, itemId);
            ItemDispatchAction effectiveAction = _coordinator.Dispatch.ResolveEffectiveAction(farm, itemId);
            int maxPerTrip = rule != null ? Math.Max(0, rule.MaxUnitsPerTrip) : 0;
            int keepLimit = rule != null ? Math.Max(0, rule.KeepInFarmLimit) : 0;

            box.Header(FormatItemName(itemId));
            box.Chip(FormatItemDispatchAction(effectiveAction), ToneForItemDispatchAction(effectiveAction));
            box.Subtitle($"คลังฟาร์ม: {farm.BusinessName}");

            box.SectionWords("ข้อมูลในคลัง");
            box.RowWords("จำนวนในคลังปัจจุบัน", $"{qty:N0} ชิ้น", qty > 0 ? RloCellTone.Green : RloCellTone.Plain);
            box.RowWords("ขนาดบรรจุ", $"{boxSize} ชิ้น / กล่อง");
            box.RowWords("ราคาขายส่ง Importer", $"${wholesalePrice:N2} / ชิ้น", RloCellTone.Green);
            string whName = !string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey) &&
                            !FarmWarehouseDispatchService.IsImporterExportDestination(farm.DestinationWarehouseAddressKey) &&
                            !string.IsNullOrWhiteSpace(farm.DestinationWarehouseName)
                ? farm.DestinationWarehouseName
                : "ยังไม่ได้เลือก (ตั้งค่าในแท็บพนักงาน)";
            box.RowWords("โกดังปลายทาง", whName,
                !string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey) &&
                !FarmWarehouseDispatchService.IsImporterExportDestination(farm.DestinationWarehouseAddressKey)
                    ? RloCellTone.Green
                    : RloCellTone.Yellow);
            box.RowWords("ส่งอัตโนมัติของฟาร์ม", farm.AutoDispatchToWarehouse ? "เปิดอยู่" : "ปิดอยู่",
                farm.AutoDispatchToWarehouse ? RloCellTone.Green : RloCellTone.Yellow);

            box.SectionWords("ตั้งค่าการส่งออกรายสินค้า");
            bool isCustom = rule != null && rule.Action != ItemDispatchAction.Default;
            string routeLabel = isCustom
                ? FormatItemDispatchAction(rule!.Action)
                : $"ค่าเริ่มต้น ({FormatItemDispatchAction(effectiveAction)})";
            box.RowWords("ปลายทางที่ตั้งไว้", routeLabel, ToneForItemDispatchAction(effectiveAction));
            box.RowWords("เก็บไว้ในฟาร์มสูงสุด",
                effectiveAction == ItemDispatchAction.KeepInFarm
                    ? "เก็บทั้งหมด (ไม่ส่งออก)"
                    : (keepLimit > 0
                        ? $"ไม่เกิน {keepLimit:N0} ชิ้น (เกินนี้{FormatItemDispatchAction(effectiveAction)})"
                        : "ไม่เก็บสำรอง (ส่งออกทั้งหมด)"),
                keepLimit > 0 && effectiveAction != ItemDispatchAction.KeepInFarm ? RloCellTone.Green : RloCellTone.Plain);
            box.RowWords("จำนวนส่งต่อรอบ",
                effectiveAction == ItemDispatchAction.KeepInFarm
                    ? "ไม่ส่งออก"
                    : (maxPerTrip > 0 ? $"{maxPerTrip:N0} ชิ้น / รอบ" : "ส่งทั้งหมด (ตามความจุรถ)"),
                maxPerTrip > 0 && effectiveAction != ItemDispatchAction.KeepInFarm ? RloCellTone.Green : RloCellTone.Plain);

            box.NumberInput("เก็บไว้ไม่เกิน (ชิ้น)", keepLimit, "0 = ส่งหมด", newKeep =>
            {
                int clampedKeep = Math.Max(0, newKeep);
                if (clampedKeep > 0 && effectiveAction == ItemDispatchAction.KeepInFarm)
                {
                    FarmWarehouseDispatchService.SetItemRule(farm, itemId, ItemDispatchAction.SellToImporter, maxPerTrip, clampedKeep);
                    farm.AutoDispatchToWarehouse = true;
                    _coordinator.Dispatch.SyncLogisticsSnapshot(farm, _coordinator.World, Plugin.AgriModSettings.RequireStaffForFarmWork);
                    SetBanner($"ตั้งค่า {FormatItemName(itemId)}: เก็บไว้ในฟาร์มไม่เกิน {clampedKeep:N0} ชิ้น ที่เหลือส่งขาย Importer");
                }
                else
                {
                    ItemDispatchAction actionToSave = rule != null ? rule.Action : ItemDispatchAction.Default;
                    FarmWarehouseDispatchService.SetItemRule(farm, itemId, actionToSave, maxPerTrip, clampedKeep);
                    SetBanner(clampedKeep > 0
                        ? $"ตั้งค่า {FormatItemName(itemId)}: เก็บไว้ในฟาร์มไม่เกิน {clampedKeep:N0} ชิ้น ที่เหลือ{FormatItemDispatchAction(effectiveAction)}"
                        : $"ยกเลิกจำกัดการเก็บ {FormatItemName(itemId)} (ส่งออกทั้งหมดตามปลายทางที่ตั้งไว้)");
                }
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });
            box.Note("พิมพ์จำนวนสูงสุดที่ต้องการเก็บไว้ในฟาร์มแล้วกด Enter — ส่วนที่เกินจะถูกส่งขาย/ส่งออกอัตโนมัติ (ใส่ 0 = ส่งออกทั้งหมด)");

            box.NumberInput("จำนวนส่ง/รอบ (ชิ้น)", maxPerTrip, "0 = ทั้งหมด", newMax =>
            {
                ItemDispatchAction actionToSave = rule != null ? rule.Action : ItemDispatchAction.Default;
                FarmWarehouseDispatchService.SetItemRule(farm, itemId, actionToSave, newMax, keepLimit);
                SetBanner(newMax > 0
                    ? $"ตั้งค่าส่ง {FormatItemName(itemId)} สูงสุด {newMax:N0} ชิ้น/รอบ"
                    : $"ตั้งค่าส่ง {FormatItemName(itemId)} แบบส่งทั้งหมด (ตามความจุรถ)");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });
            box.Note("พิมพ์จำนวนชิ้นต่อรอบแล้วกด Enter (ใส่ 0 = ส่งทั้งหมดที่มีในคลังตามความจุรถขนส่ง)");

            // Footer Row 1: Route selection
            Transform routeRow = box.ButtonRow();
            RloInfoBox.Button(routeRow,
                effectiveAction == ItemDispatchAction.KeepInFarm ? RloInfoBox.Negative : RloInfoBox.Additional,
                "เก็บไว้ในฟาร์ม", () =>
                {
                    FarmWarehouseDispatchService.SetItemRule(farm, itemId, ItemDispatchAction.KeepInFarm, maxPerTrip, 0);
                    SetBanner($"ตั้งค่า {FormatItemName(itemId)}: เก็บไว้ในฟาร์ม (ไม่ส่งออก)");
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

            RloInfoBox.Button(routeRow,
                effectiveAction == ItemDispatchAction.SendToWarehouse ? RloInfoBox.Positive : RloInfoBox.Additional,
                "ส่งไปเก็บโกดัง", () =>
                {
                    if (string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey) ||
                        FarmWarehouseDispatchService.IsImporterExportDestination(farm.DestinationWarehouseAddressKey))
                    {
                        var wh = _coordinator.World.GetPlayerDestinationWarehouses().FirstOrDefault();
                        if (wh != null)
                        {
                            farm.DestinationWarehouseAddressKey = wh.AddressKey;
                            farm.DestinationWarehouseName = wh.BusinessName;
                        }
                    }

                    FarmWarehouseDispatchService.SetItemRule(farm, itemId, ItemDispatchAction.SendToWarehouse, maxPerTrip, keepLimit);
                    farm.AutoDispatchToWarehouse = true;
                    _coordinator.Dispatch.SyncLogisticsSnapshot(farm, _coordinator.World, Plugin.AgriModSettings.RequireStaffForFarmWork);

                    bool hasRealWarehouse = !string.IsNullOrWhiteSpace(farm.DestinationWarehouseAddressKey) &&
                                            !FarmWarehouseDispatchService.IsImporterExportDestination(farm.DestinationWarehouseAddressKey);
                    SetBanner(hasRealWarehouse
                        ? (keepLimit > 0
                            ? $"ตั้งค่า {FormatItemName(itemId)}: เก็บไว้ไม่เกิน {keepLimit:N0} ชิ้น ที่เหลือส่งโกดัง {farm.DestinationWarehouseName}"
                            : $"ตั้งค่า {FormatItemName(itemId)}: ส่งไปเก็บที่โกดัง {farm.DestinationWarehouseName}")
                        : $"ตั้งค่า {FormatItemName(itemId)}: ส่งไปเก็บโกดัง (กรุณาเปิด/เลือกโกดังปลายทางในแท็บพนักงาน)", !hasRealWarehouse);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

            RloInfoBox.Button(routeRow,
                effectiveAction == ItemDispatchAction.SellToImporter ? RloInfoBox.Positive : RloInfoBox.Additional,
                "ขาย Importer", () =>
                {
                    FarmWarehouseDispatchService.SetItemRule(farm, itemId, ItemDispatchAction.SellToImporter, maxPerTrip, keepLimit);
                    farm.AutoDispatchToWarehouse = true;
                    _coordinator.Dispatch.SyncLogisticsSnapshot(farm, _coordinator.World, Plugin.AgriModSettings.RequireStaffForFarmWork);
                    SetBanner(keepLimit > 0
                        ? $"ตั้งค่า {FormatItemName(itemId)}: เก็บไว้ไม่เกิน {keepLimit:N0} ชิ้น ที่เหลือส่งขาย Importer"
                        : $"ตั้งค่า {FormatItemName(itemId)}: ส่งไปขายที่ Import/Export (รับเงินราคาส่งทันที)");
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

            // Footer Row 2: Quick per-trip box adjustments & Close
            Transform qtyRow = box.ButtonRow();
            RloInfoBox.Button(qtyRow, RloInfoBox.Additional, $"-1 กล่อง (-{boxSize})", () =>
            {
                int updated = Math.Max(0, maxPerTrip - boxSize);
                ItemDispatchAction actionToSave = rule != null ? rule.Action : ItemDispatchAction.Default;
                FarmWarehouseDispatchService.SetItemRule(farm, itemId, actionToSave, updated, keepLimit);
                SetBanner(updated > 0
                    ? $"ปรับจำนวนส่ง {FormatItemName(itemId)} เป็น {updated:N0} ชิ้น/รอบ"
                    : $"ปรับ {FormatItemName(itemId)} เป็นส่งทั้งหมด (ไม่จำกัด)");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, interactable: maxPerTrip > 0);

            RloInfoBox.Button(qtyRow, RloInfoBox.Positive, $"+1 กล่อง (+{boxSize})", () =>
            {
                int updated = maxPerTrip + boxSize;
                ItemDispatchAction actionToSave = rule != null ? rule.Action : ItemDispatchAction.Default;
                FarmWarehouseDispatchService.SetItemRule(farm, itemId, actionToSave, updated, keepLimit);
                SetBanner($"ปรับจำนวนส่ง {FormatItemName(itemId)} เป็น {updated:N0} ชิ้น/รอบ");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });

            RloInfoBox.Button(qtyRow, RloInfoBox.Additional, "ส่งทั้งหมด (0)", () =>
            {
                ItemDispatchAction actionToSave = rule != null ? rule.Action : ItemDispatchAction.Default;
                FarmWarehouseDispatchService.SetItemRule(farm, itemId, actionToSave, 0, keepLimit);
                SetBanner($"ตั้งค่า {FormatItemName(itemId)} เป็นส่งทั้งหมดที่มีในคลังตามความจุรถ");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, interactable: maxPerTrip > 0);

            RloInfoBox.Button(qtyRow, RloInfoBox.Negative, "ปิด", () =>
            {
                _selectedStockItemId = null;
                _table?.ClearSelection();
                RefreshView();
            });

            box.GuideLink("ตั้งค่าการส่งออกรายสินค้าในคลัง [F9]");
        }

        private void WriteStationInspector(RloInfoBox box, FarmFacilityData farm, FarmStationState st)
        {
            box.Header(FormatEquipmentName(st.EquipmentId));
            box.Chip(st.IsEnabled ? "เปิดอยู่" : "ปิดชั่วคราว", st.IsEnabled ? RloCellTone.Green : RloCellTone.Yellow);
            box.Subtitle($"ประเภท: {FormatStationKind(st.Kind)} • สถานะ: {FormatWorkState(st.WorkState)}");

            box.SectionWords("สถานะอุปกรณ์");
            box.MeterWords("สภาพอุปกรณ์", st.Condition / 100f, $"{st.Condition:F0}%",
                st.Condition > 40f ? RloCellTone.Green : RloCellTone.Red);
            box.RowWords("เปิดใช้งาน", st.IsEnabled ? "เปิดอยู่" : "ปิดชั่วคราว", st.IsEnabled ? RloCellTone.Green : RloCellTone.Plain);
            if (!string.IsNullOrEmpty(st.StatusNote))
                box.Note(FormatStatusNote(st.StatusNote));

            box.SectionWords("การเชื่อมต่อสายการผลิต");
            if (!string.IsNullOrEmpty(st.MissingConnectionsSummary))
            {
                box.Line($"ขาดการเชื่อมต่อ: {st.MissingConnectionsSummary}", RloCellTone.Red);
            }

            if (st.SpatialTopologyEvaluated)
            {
                var linked = new List<string>();
                if (st.HasConnectedWaterSupply) linked.Add("น้ำ");
                if (st.HasConnectedNutrientSupply) linked.Add("ปุ๋ย/สารอาหาร");
                if (st.HasConnectedFeedTrough) linked.Add("รางอาหาร");
                if (st.HasConnectedWaterTrough) linked.Add("รางน้ำ");
                if (st.HasConnectedMilkingStation) linked.Add("เครื่องรีดนม");
                if (st.HasConnectedButcheryStation) linked.Add("ชำแหละ");
                if (st.HasAdjacentOutputStorage) linked.Add("คลังสินค้า");
                box.RowWords("ระบบที่ต่ออยู่", linked.Count > 0 ? string.Join(", ", linked) : "ยังไม่มีการเชื่อมต่อ",
                    linked.Count > 0 ? RloCellTone.Green : RloCellTone.Red);
            }

            if (!string.IsNullOrEmpty(st.LineId))
            {
                float spdPct = (ProductionLineService.GetLineSpeedMultiplier(st) - 1f) * 100f;
                box.RowWords("สายการผลิต", $"{st.LineId} (ขั้นที่ {st.LineStageIndex}/{st.LineTotalStages})", RloCellTone.Green);
                box.RowWords("โบนัสสายพานต่อเนื่อง", $"+{spdPct:F0}% ความเร็ว", RloCellTone.Green);

                var upstream = !string.IsNullOrEmpty(st.UpstreamStationId)
                    ? farm.Stations.FirstOrDefault(s => string.Equals(s.InstanceId, st.UpstreamStationId, StringComparison.OrdinalIgnoreCase))
                    : null;
                var downstream = !string.IsNullOrEmpty(st.DownstreamStationId)
                    ? farm.Stations.FirstOrDefault(s => string.Equals(s.InstanceId, st.DownstreamStationId, StringComparison.OrdinalIgnoreCase))
                    : null;

                box.RowWords("รับต่อจาก", upstream != null ? FormatEquipmentName(upstream.EquipmentId) : "ต้นสาย",
                    upstream != null ? RloCellTone.Green : RloCellTone.Plain);
                box.RowWords("ส่งต่อไปยัง", downstream != null
                        ? FormatEquipmentName(downstream.EquipmentId)
                        : (st.HasAdjacentOutputStorage ? "คลังสินค้า (ปลายสาย)" : "ปลายสาย"),
                    downstream != null || st.HasAdjacentOutputStorage ? RloCellTone.Green : RloCellTone.Plain);

                var chainNodes = farm.Stations
                    .Where(s => string.Equals(s.LineId, st.LineId, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(s => s.LineStageIndex)
                    .ToList();
                if (chainNodes.Count >= 2)
                {
                    var chainParts = chainNodes.Select(n =>
                    {
                        string label = $"{n.LineStageIndex}. {FormatEquipmentName(n.EquipmentId)}";
                        return string.Equals(n.InstanceId, st.InstanceId, StringComparison.OrdinalIgnoreCase)
                            ? $"<b>[{label}]</b>"
                            : label;
                    });
                    box.Note("ลำดับสาย: " + string.Join(" → ", chainParts));
                }
            }
            else if (st.ConnectedPipeSupportCount > 0 || st.HasAdjacentOutputStorage)
            {
                float spdPct = (ProductionLineService.GetLineSpeedMultiplier(st) - 1f) * 100f;
                box.RowWords("ท่อน้ำ-ปุ๋ย / จุดจ่ายคลัง", $"เชื่อม {st.ConnectedPipeSupportCount} จุด (+{spdPct:F0}%)", RloCellTone.Green);
            }
            else if (string.IsNullOrEmpty(st.MissingConnectionsSummary))
            {
                box.Note("วางเครื่องจักร/แท้งก์น้ำ/รางอาหาร-น้ำ ชิดติดกันหรือเชื่อมด้วยสายพานลำเลียงเพื่อสร้างสายการผลิต");
            }

            if (st.InlineBufferCount > 0)
            {
                box.RowWords("บัฟเฟอร์รับต่อบนสายพาน", $"{st.InlineBufferCount}x {FormatGameKey(st.InlineBufferItemId)}", RloCellTone.Green);
            }

            if (st.Kind == StationKind.CropStation || st.Kind == StationKind.OrchardStation)
            {
                box.SectionWords("พืชที่ปลูก");
                box.RowWords("ชนิดพืช", string.IsNullOrEmpty(st.SelectedCropId) ? "ยังไม่เลือก" : FormatCropName(st.SelectedCropId));
                box.RowWords("ระดับคุณภาพ", FormatQuality(st.CurrentQuality), RloCellTone.Green);
            }
            else if (st.Kind == StationKind.LivestockPen)
            {
                box.SectionWords("สัตว์ในคอก");
                var penEq = _coordinator!.Config.GetEquipment(st.EquipmentId);
                int penCap = Math.Max(1, penEq?.Capacity ?? 12);
                var curAnimal = !string.IsNullOrEmpty(st.AnimalTypeId) ? _coordinator.Config.GetAnimal(st.AnimalTypeId) : null;
                int maxCount = curAnimal != null ? Math.Max(1, penCap / Math.Max(1, curAnimal.SpaceRequired)) : penCap;
                box.RowWords("จำนวน", string.IsNullOrEmpty(st.AnimalTypeId)
                    ? $"0 / {maxCount} (ว่าง)"
                    : $"{st.AnimalCount} / {maxCount} ตัว • {FormatAnimalName(st.AnimalTypeId)}");
                box.MeterWords("สุขภาพสัตว์", st.AnimalHealth / 100f, $"{st.AnimalHealth:F0}%", RloCellTone.Green);
                box.MeterWords("ความสะอาดคอก", st.PenCleanliness / 100f, $"{st.PenCleanliness:F0}%",
                    st.PenCleanliness >= 60f ? RloCellTone.Green : RloCellTone.Yellow);
            }
            else if (st.Kind == StationKind.ProcessingMachine)
            {
                box.SectionWords("สูตรการแปรรูป");
                box.RowWords("สูตรปัจจุบัน", string.IsNullOrEmpty(st.SelectedRecipeId) ? "ยังไม่เลือก" : FormatRecipeName(st.SelectedRecipeId));
            }

            if (st.ActiveIssue != BiosecurityIssueType.None)
            {
                box.SectionWords("ปัญหาชีวภาพ");
                box.RowWords("ชนิดปัญหา", FormatBiosecurityIssue(st.ActiveIssue), RloCellTone.Red);
                box.MeterWords("ความรุนแรง", st.IssueSeverity / 100f, $"{st.IssueSeverity:F0}%", RloCellTone.Red);
            }

            // Action Buttons (Footer)
            Transform row1 = box.ButtonRow();
            if (st.Kind == StationKind.CropStation || st.Kind == StationKind.OrchardStation)
            {
                var validCrops = _coordinator!.Config.Crops.Where(c => st.Kind == StationKind.OrchardStation ? c.IsPerennial : !c.IsPerennial).ToList();
                RloInfoBox.Button(row1, RloInfoBox.Additional, "เปลี่ยนชนิดพืช", () =>
                {
                    if (validCrops.Count == 0) return;
                    int idx = validCrops.FindIndex(c => string.Equals(c.Id, st.SelectedCropId, StringComparison.OrdinalIgnoreCase));
                    var next = validCrops[(idx + 1) % validCrops.Count];
                    _coordinator.Crops.ConfigureStationCrop(st, next.Id, out var err);
                    SetBanner(string.IsNullOrEmpty(err) ? $"ตั้งค่าปลูก {FormatCropName(next.Id)} เรียบร้อย" : err, !string.IsNullOrEmpty(err));
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

                var sameEqStations = farm.Stations
                    .Where(s => s.Kind == st.Kind && string.Equals(s.EquipmentId, st.EquipmentId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var sameKindStations = farm.Stations
                    .Where(s => s.Kind == st.Kind)
                    .ToList();

                if (!string.IsNullOrWhiteSpace(st.SelectedCropId) && sameKindStations.Count > 1)
                {
                    if (sameEqStations.Count > 1 && sameEqStations.Count < sameKindStations.Count)
                    {
                        RloInfoBox.Button(row1, RloInfoBox.Positive, $"ใช้กับรุ่นนี้ทั้งหมด ({sameEqStations.Count})", () =>
                        {
                            int updated = 0;
                            foreach (var target in sameEqStations)
                            {
                                if (_coordinator.Crops.ConfigureStationCrop(target, st.SelectedCropId, out _))
                                    updated++;
                            }
                            SetBanner($"ตั้งค่าปลูก {FormatCropName(st.SelectedCropId)} ให้กับ {FormatEquipmentName(st.EquipmentId)} จำนวน {updated} เครื่องแล้ว");
                            _saveManager!.SaveToCurrentGame();
                            RefreshView();
                        });
                    }

                    RloInfoBox.Button(row1, RloInfoBox.Positive, $"ใช้กับทุกสถานีปลูก ({sameKindStations.Count})", () =>
                    {
                        int updated = 0;
                        foreach (var target in sameKindStations)
                        {
                            if (_coordinator.Crops.ConfigureStationCrop(target, st.SelectedCropId, out _))
                                updated++;
                        }
                        SetBanner($"ตั้งค่าปลูก {FormatCropName(st.SelectedCropId)} ให้กับทุกสถานีในฟาร์ม ({updated} เครื่อง) แล้ว");
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    });
                }
            }
            else if (st.Kind == StationKind.LivestockPen)
            {
                var penEq = _coordinator!.Config.GetEquipment(st.EquipmentId);
                int maxSpace = Math.Max(1, penEq?.Capacity ?? 12);
                var compatAnimals = _coordinator.Config.Animals
                    .Where(a => a.SupportedPenIds.Contains(st.EquipmentId, StringComparer.OrdinalIgnoreCase))
                    .Take(2)
                    .ToList();

                foreach (var animal in compatAnimals)
                {
                    var captured = animal;
                    RloInfoBox.Button(row1, RloInfoBox.Positive, $"+1 {FormatAnimalName(captured.Id)} (${captured.PurchaseCost:N0})", () =>
                    {
                        bool ok = _coordinator.Livestock.TryPurchaseAnimals(farm, st, captured.Id, 1, _coordinator.Economy, TimeHelper.CurrentDay, out var err);
                        SetBanner(ok ? $"ซื้อ {FormatAnimalName(captured.Id)} 1 ตัวเข้าคอกแล้ว" : err, !ok);
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    });
                }

                // Buy-Full-Pen row (one click fills remaining capacity of this pen)
                Transform fillRow = box.ButtonRow();
                foreach (var animal in compatAnimals)
                {
                    var captured = animal;
                    int spaceReq = Math.Max(1, captured.SpaceRequired);
                    bool compatibleWithCurrent = string.IsNullOrWhiteSpace(st.AnimalTypeId) ||
                                                 st.AnimalCount <= 0 ||
                                                 string.Equals(st.AnimalTypeId, captured.Id, StringComparison.OrdinalIgnoreCase);
                    int remaining = compatibleWithCurrent
                        ? Math.Max(0, (maxSpace - (st.AnimalCount * spaceReq)) / spaceReq)
                        : 0;
                    float fillCost = remaining * captured.PurchaseCost;
                    string fillLabel = remaining > 0
                        ? $"เต็มคอก +{remaining} {FormatAnimalName(captured.Id)} (${fillCost:N0})"
                        : $"{FormatAnimalName(captured.Id)} (เต็มแล้ว)";

                    RloInfoBox.Button(fillRow, RloInfoBox.Positive, fillLabel, () =>
                    {
                        if (remaining <= 0) return;
                        bool ok = _coordinator.Livestock.TryPurchaseAnimals(farm, st, captured.Id, remaining, _coordinator.Economy, TimeHelper.CurrentDay, out var err);
                        SetBanner(ok ? $"ซื้อ {FormatAnimalName(captured.Id)} เต็มคอก +{remaining} ตัว (${fillCost:N0}) เรียบร้อย" : err, !ok);
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    }, interactable: remaining > 0);
                }
            }
            else if (st.Kind == StationKind.ProcessingMachine)
            {
                var validRecipes = _coordinator!.Config.Recipes
                    .Where(r => ProductionLineService.IsRecipeCompatibleWithMachine(r, st.EquipmentId))
                    .ToList();
                RloInfoBox.Button(row1, RloInfoBox.Additional, "เปลี่ยนสูตรผลิต", () =>
                {
                    if (validRecipes.Count == 0) return;
                    int idx = validRecipes.FindIndex(r => string.Equals(r.Id, st.SelectedRecipeId, StringComparison.OrdinalIgnoreCase));
                    var next = validRecipes[(idx + 1) % validRecipes.Count];
                    _coordinator.Processing.ConfigureMachineRecipe(st, next.Id, out var err);
                    SetBanner(string.IsNullOrEmpty(err) ? $"ตั้งค่าสูตร {FormatRecipeName(next.Id)} เรียบร้อย" : err, !string.IsNullOrEmpty(err));
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });

                var sameMachines = farm.Stations
                    .Where(s => s.Kind == StationKind.ProcessingMachine &&
                                string.Equals(s.EquipmentId, st.EquipmentId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (!string.IsNullOrWhiteSpace(st.SelectedRecipeId) && sameMachines.Count > 1)
                {
                    RloInfoBox.Button(row1, RloInfoBox.Positive, $"ใช้สูตรนี้กับรุ่นนี้ทั้งหมด ({sameMachines.Count})", () =>
                    {
                        int updated = 0;
                        foreach (var target in sameMachines)
                        {
                            if (_coordinator.Processing.ConfigureMachineRecipe(target, st.SelectedRecipeId, out _))
                                updated++;
                        }
                        SetBanner($"ตั้งค่าสูตร {FormatRecipeName(st.SelectedRecipeId)} ให้กับ {FormatEquipmentName(st.EquipmentId)} จำนวน {updated} เครื่องแล้ว");
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    });
                }
            }

            if (st.ActiveIssue != BiosecurityIssueType.None)
            {
                RloInfoBox.Button(row1, RloInfoBox.Negative, "พ่นยากำจัดศัตรูพืช", () =>
                {
                    bool ok = _coordinator!.Biosecurity.TryTreatStationIssue(farm, st, _coordinator.World, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });
            }

            Transform row2 = box.ButtonRow();
            RloInfoBox.Button(row2, RloInfoBox.Positive, st.IsEnabled ? "ปิดเครื่อง" : "เปิดเครื่อง", () =>
            {
                st.IsEnabled = !st.IsEnabled;
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });
            RloInfoBox.Button(row2, RloInfoBox.Additional, "ซ่อมบำรุง", () =>
            {
                bool ok = _coordinator!.TryRepairStation(farm, st, TimeHelper.CurrentDay, out var msg);
                SetBanner(msg, !ok);
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });
            RloInfoBox.Button(row2, RloInfoBox.Negative, "ปิด", () =>
            {
                _selectedStationId = null;
                _table?.ClearSelection();
                RefreshView();
            });

            box.GuideLink("จัดการอุปกรณ์ฟาร์ม [F9]");
        }

        // ---------------- TABLE ROWS ----------------

        private void BuildOverviewRows(List<FarmFacilityData> farms, ref string? selectedId)
        {
            for (int i = 0; i < farms.Count; i++)
            {
                var f = farms[i];
                string id = "farm:" + i;
                if (i == _selectedFarmIndex) selectedId = id;
                var row = NewRow(id, pick: true);
                row.Index = i;
                row.Set(0, f.BusinessName);
                row.Set(1, GameBusinessTypeRegistrar.GetLocalizedDisplayName());
                row.Set(2, string.IsNullOrEmpty(f.Neighborhood) ? "-" : FormatNeighborhood(f.Neighborhood));
                row.Set(3, $"{f.Stations.Count} / {f.AssignedStaffCount}", f.Stations.Count);
                row.Set(4, $"${f.TodayKpi.EstimatedOutputValue:N0}", f.TodayKpi.EstimatedOutputValue, RloCellTone.Green);
                row.Set(5, f.IsTemporarilyClosed ? "ปิดชั่วคราว" : "เปิดดำเนินการ",
                    f.IsTemporarilyClosed ? RloCellTone.Red : RloCellTone.Green);
            }
        }

        private void BuildCropsRows(FarmFacilityData? farm, ref string? selectedId)
        {
            if (farm == null) return;
            foreach (var st in farm.Stations.Where(s => s.Kind == StationKind.CropStation || s.Kind == StationKind.OrchardStation))
            {
                string id = "st:" + st.InstanceId;
                if (_selectedStationId == st.InstanceId) selectedId = id;
                var row = NewRow(id, pick: true);
                row.Set(0, FormatEquipmentName(st.EquipmentId));
                row.Set(1, string.IsNullOrEmpty(st.SelectedCropId) ? "-" : FormatCropName(st.SelectedCropId));
                row.Set(2, FormatQuality(st.CurrentQuality), RloCellTone.Green);
                row.Set(3, $"{st.Condition:F0}%", st.Condition, st.Condition < 40f ? RloCellTone.Red : RloCellTone.Plain);
                row.Set(4, FormatStatusNote(st.StatusNote));
            }
        }

        private void BuildLivestockRows(FarmFacilityData? farm, ref string? selectedId)
        {
            if (farm == null) return;
            foreach (var st in farm.Stations.Where(s => s.Kind == StationKind.LivestockPen))
            {
                string id = "st:" + st.InstanceId;
                if (_selectedStationId == st.InstanceId) selectedId = id;
                var row = NewRow(id, pick: true);
                row.Set(0, FormatEquipmentName(st.EquipmentId));
                row.Set(1, $"{st.AnimalCount}x {(string.IsNullOrEmpty(st.AnimalTypeId) ? "ว่าง" : FormatAnimalName(st.AnimalTypeId))}");
                row.Set(2, $"{st.AnimalHealth:F0}%", st.AnimalHealth, st.AnimalHealth >= 70f ? RloCellTone.Green : RloCellTone.Yellow);
                row.Set(3, $"{st.PenCleanliness:F0}%", st.PenCleanliness, st.PenCleanliness < 50f ? RloCellTone.Red : RloCellTone.Plain);
                row.Set(4, FormatStatusNote(st.StatusNote));
            }
        }

        private static int ParseLineNumber(string? lineId)
        {
            if (string.IsNullOrEmpty(lineId))
                return int.MaxValue;
            int start = 0;
            while (start < lineId!.Length && !char.IsDigit(lineId[start]))
                start++;
            if (start < lineId.Length && int.TryParse(lineId.Substring(start), out int num))
                return num;
            return int.MaxValue - 1;
        }

        private void BuildProcessingRows(FarmFacilityData? farm, ref string? selectedId)
        {
            if (farm == null) return;

            var machines = farm.Stations
                .Where(s => s.Kind == StationKind.ProcessingMachine)
                .ToList();

            var lineFilter = ProcessingSpec.Filters[0];
            lineFilter.Names.Clear();
            foreach (var lineId in machines
                .Where(m => !string.IsNullOrEmpty(m.LineId))
                .Select(m => m.LineId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(ParseLineNumber)
                .ThenBy(id => id, StringComparer.OrdinalIgnoreCase))
            {
                lineFilter.Names.Add($"สาย {lineId}");
            }
            const string StandaloneFilterLabel = "อิสระ / ยังไม่ต่อ";
            if (machines.Any(m => string.IsNullOrEmpty(m.LineId)))
                lineFilter.Names.Add(StandaloneFilterLabel);

            foreach (var st in machines)
            {
                string id = "st:" + st.InstanceId;
                if (_selectedStationId == st.InstanceId) selectedId = id;
                var row = NewRow(id, pick: true);

                bool hasLine = !string.IsNullOrEmpty(st.LineId);
                bool missingConn = !string.IsNullOrEmpty(st.MissingConnectionsSummary);

                string lineText;
                double lineSortKey;
                RloCellTone lineTone;
                if (hasLine)
                {
                    lineText = $"{st.LineId} ({st.LineStageIndex}/{st.LineTotalStages})";
                    lineSortKey = ParseLineNumber(st.LineId) * 1000.0 + st.LineStageIndex;
                    lineTone = missingConn ? RloCellTone.Red : RloCellTone.Green;
                }
                else if (missingConn)
                {
                    lineText = "ยังไม่ต่อ";
                    lineSortKey = 999_000_000.0;
                    lineTone = RloCellTone.Red;
                }
                else
                {
                    lineText = "อิสระ";
                    lineSortKey = 998_000_000.0;
                    lineTone = RloCellTone.Plain;
                }

                string filterLabel = hasLine ? $"สาย {st.LineId}" : StandaloneFilterLabel;
                row.Kind = lineFilter.Names.IndexOf(filterLabel);

                string machineName = FormatEquipmentName(st.EquipmentId);
                if (hasLine && st.LineStageIndex > 1)
                    machineName = "→ " + machineName;

                row.Set(0, lineText, lineSortKey, lineTone);
                row.Set(1, machineName);
                row.Set(2, string.IsNullOrEmpty(st.SelectedRecipeId) ? "-" : FormatRecipeName(st.SelectedRecipeId));
                row.Set(3, $"{st.Condition:F0}%", st.Condition, st.Condition < 40f ? RloCellTone.Red : RloCellTone.Plain);
                row.Set(4, FormatStatusNote(st.StatusNote));
            }
        }

        private void BuildBiosecurityRows(FarmFacilityData? farm, ref string? selectedId)
        {
            if (farm == null) return;
            foreach (var st in farm.Stations.Where(s => s.ActiveIssue != BiosecurityIssueType.None))
            {
                string id = "st:" + st.InstanceId;
                if (_selectedStationId == st.InstanceId) selectedId = id;
                var row = NewRow(id, pick: true);
                row.Set(0, FormatEquipmentName(st.EquipmentId));
                row.Set(1, FormatBiosecurityIssue(st.ActiveIssue), RloCellTone.Red);
                row.Set(2, $"{st.IssueSeverity:F0}%", st.IssueSeverity, RloCellTone.Red);
                row.Set(3, "คลิกแถวแล้วกดพ่นยากำจัดศัตรูพืชทางซ้าย");
            }
        }

        private void BuildStaffRows(FarmFacilityData? farm)
        {
            if (farm == null) return;

            // 0. Farm Delivery Vehicles & Clickable Destination Warehouses
            var vehicles = _coordinator!.World.GetFarmVehicles(farm.AddressKey);
            foreach (var v in vehicles)
            {
                var vRow = NewRow("veh:" + v.VehicleId, pick: false);
                string srcTag = v.IsFromSlot ? "ช่องรถโกดัง" : "จอดที่ฟาร์ม";
                string drvText = !string.IsNullOrWhiteSpace(v.AssignedDriverName)
                    ? $"คนขับ: {v.AssignedDriverName} ({(v.IsDriverWorkingNow ? "เข้ากะอยู่" : "นอกกะ")})"
                    : "รอคนขับประจำฟาร์มเข้ากะ";
                vRow.Set(0, $"[รถขนส่ง: {srcTag}] {(string.IsNullOrWhiteSpace(v.VehicleTypeName) ? v.VehicleId : FormatGameKey(v.VehicleTypeName))}");
                vRow.Set(1, $"จุ {v.MaxCargoBoxes} กล่อง/รอบ • {drvText}",
                    v.IsDriverWorkingNow ? RloCellTone.Green : RloCellTone.Yellow);
            }

            var warehouses = _coordinator.World.GetPlayerDestinationWarehouses();
            foreach (var wh in warehouses)
            {
                bool isSelected = string.Equals(wh.AddressKey, farm.DestinationWarehouseAddressKey, StringComparison.OrdinalIgnoreCase);
                var wRow = NewRow("wh:" + wh.AddressKey, pick: true);
                wRow.Set(0, $"[โกดังปลายทาง] {wh.BusinessName} ({FormatNeighborhood(wh.Neighborhood)})");
                wRow.Set(1, isSelected
                        ? $"ปลายทางปัจจุบัน • ชั้นวาง {wh.StorageShelfCount}"
                        : $"คลิกเพื่อเลือกส่งไปโกดังนี้ • ชั้นวาง {wh.StorageShelfCount}",
                    isSelected ? RloCellTone.Green : RloCellTone.Plain);
            }

            bool isExportSelected = FarmWarehouseDispatchService.IsImporterExportDestination(farm.DestinationWarehouseAddressKey);
            var expRow = NewRow("wh:" + FarmWarehouseDispatchService.ImporterExportAddressKey, pick: true);
            expRow.Set(0, $"[ปลายทางขายส่ง] {FarmWarehouseDispatchService.ImporterExportDisplayName}");
            expRow.Set(1, isExportSelected
                    ? "ปลายทางปัจจุบัน • ขายส่งอัตโนมัติรับเงินสด"
                    : "คลิกเพื่อส่งไปขายที่ Import/Export (รับเงินราคาส่งทันที)",
                isExportSelected ? RloCellTone.Green : RloCellTone.Plain);

            var staff = _coordinator.World.GetEmployeesAtAddress(farm.AddressKey);
            foreach (var e in staff)
            {
                var row = NewRow("emp:" + e.EmployeeId, pick: false);
                float cap = FarmSimulationCoordinator.ComputeWorkerStationCapacity(e.PrimarySkillPct);
                row.Set(0, $"[พนักงาน] {e.FullName} ({FormatSkillName(e.PrimarySkillName)})");
                row.Set(1, $"ดูแลได้ {cap:F1} เครื่อง • ${e.HourlyWage:F0}/ชม. • {e.AssignedWeeklyHours} ชม./สัปดาห์ • {(e.IsWorkingNow ? "เข้ากะอยู่" : "นอกกะ")}",
                    e.IsWorkingNow ? RloCellTone.Green : RloCellTone.Plain);
            }
        }

        private void BuildStorageRows(FarmFacilityData? farm, ref string? selectedId)
        {
            if (farm == null) return;

            string? matchedSelectedId = selectedId;
            var seenItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddStorageItem(int categoryKind, string categoryTag, string? itemId)
            {
                if (string.IsNullOrWhiteSpace(itemId) || !seenItemIds.Add(itemId!))
                    return;

                string id = "inv:" + itemId!;
                if (string.Equals(_selectedStockItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    matchedSelectedId = id;

                int qty = _coordinator!.World.GetPhysicalItemStock(farm.AddressKey, itemId!);
                var rule = FarmWarehouseDispatchService.GetItemRule(farm, itemId!);
                ItemDispatchAction effectiveAction = _coordinator.Dispatch.ResolveEffectiveAction(farm, itemId!);
                bool isCustom = rule != null && rule.Action != ItemDispatchAction.Default;
                int maxPerTrip = rule != null ? Math.Max(0, rule.MaxUnitsPerTrip) : 0;
                int keepLimit = rule != null ? Math.Max(0, rule.KeepInFarmLimit) : 0;

                string routeText = FormatItemDispatchAction(effectiveAction);
                if (!isCustom)
                    routeText += " (ค่าเริ่มต้น)";

                string keepLimitText;
                double keepLimitSort;
                RloCellTone keepLimitTone;
                if (effectiveAction == ItemDispatchAction.KeepInFarm)
                {
                    keepLimitText = "-";
                    keepLimitSort = 0;
                    keepLimitTone = RloCellTone.Plain;
                }
                else if (keepLimit > 0)
                {
                    keepLimitText = $"{keepLimit:N0} ชิ้น";
                    keepLimitSort = keepLimit;
                    keepLimitTone = RloCellTone.Green;
                }
                else
                {
                    keepLimitText = "0 (ส่งหมด)";
                    keepLimitSort = 0;
                    keepLimitTone = RloCellTone.Plain;
                }

                string qtyPerTripText;
                double qtyPerTripSort;
                RloCellTone qtyPerTripTone;
                if (effectiveAction == ItemDispatchAction.KeepInFarm)
                {
                    qtyPerTripText = "-";
                    qtyPerTripSort = 0;
                    qtyPerTripTone = RloCellTone.Plain;
                }
                else if (maxPerTrip > 0)
                {
                    qtyPerTripText = $"{maxPerTrip:N0} ชิ้น/รอบ";
                    qtyPerTripSort = maxPerTrip;
                    qtyPerTripTone = RloCellTone.Green;
                }
                else
                {
                    qtyPerTripText = "ทั้งหมด";
                    qtyPerTripSort = 999_999_999;
                    qtyPerTripTone = RloCellTone.Plain;
                }

                var row = NewRow(id, pick: true);
                row.Kind = categoryKind;
                row.Set(0, FormatItemName(itemId!));
                row.Set(1, categoryTag);
                row.Set(2, $"{qty:N0} ชิ้น", qty, qty > 0 ? RloCellTone.Green : RloCellTone.Plain);
                row.Set(3, routeText, ToneForItemDispatchAction(effectiveAction));
                row.Set(4, keepLimitText, keepLimitSort, keepLimitTone);
                row.Set(5, qtyPerTripText, qtyPerTripSort, qtyPerTripTone);
            }

            // 0 = แปรรูป (Processed finished goods & byproducts)
            foreach (var recipe in _coordinator!.Config.Recipes)
            {
                AddStorageItem(0, "แปรรูป", recipe.OutputItemId);
                AddStorageItem(0, "แปรรูป", recipe.ByproductItemId);
            }

            // 1 = ผลผลิต (Fresh produce & livestock outputs)
            foreach (var crop in _coordinator.Config.Crops)
            {
                AddStorageItem(1, "ผลผลิต", crop.OutputItemId);
            }
            foreach (var animal in _coordinator.Config.Animals)
            {
                AddStorageItem(1, "ผลผลิต", animal.OutputItemId);
                AddStorageItem(1, "ผลผลิต", animal.ByproductItemId);
            }

            // 2 = วัตถุดิบ (Core farm supplies, feeds, packaging, recipe inputs)
            var coreSupplies = new[]
            {
                CropSimulationService.WaterItemId,
                CropSimulationService.NutrientItemId,
                CropSimulationService.FertilizerItemId,
                PestAndDiseaseService.PestControlItemId,
                "agrifarm:itemname_poultryfeed",
                "ba:itemname_cornkernels",
                "agrifarm:itemname_livestockfeed",
                "agrifarm:itemname_pigfeed",
                "agrifarm:itemname_emptybottle",
                "agrifarm:itemname_eggcartonempty"
            };
            foreach (var supplyId in coreSupplies)
            {
                AddStorageItem(2, "วัตถุดิบ", supplyId);
            }
            foreach (var animal in _coordinator.Config.Animals)
            {
                if (animal.FeedItemIds == null) continue;
                foreach (var feedId in animal.FeedItemIds)
                    AddStorageItem(2, "วัตถุดิบ", feedId);
            }
            foreach (var recipe in _coordinator.Config.Recipes)
            {
                if (recipe.Inputs == null) continue;
                foreach (var inp in recipe.Inputs)
                    AddStorageItem(2, "วัตถุดิบ", inp.ItemId);
            }

            // 3 = เมล็ดพันธุ์ (Seeds, saplings & spores)
            foreach (var crop in _coordinator.Config.Crops)
            {
                AddStorageItem(3, "เมล็ดพันธุ์", crop.SeedItemId);
            }

            // Any custom-routed items not already listed above
            if (farm.ItemDispatchRules != null)
            {
                foreach (var r in farm.ItemDispatchRules)
                {
                    AddStorageItem(1, "ผลผลิต", r.ItemId);
                }
            }

            selectedId = matchedSelectedId;
        }

        private void BuildMarketRows(FarmSaveData save)
        {
            _coordinator!.Competitors.EnsureInitialized(save, TimeHelper.CurrentDay);
            if (save.Competitors.Count == 0)
            {
                var empty = NewRow("comp:none", pick: false);
                empty.Set(0, "ยังไม่มีคู่แข่งเกษตรเปิดกิจการในเมือง");
                empty.Set(1, "—");
                empty.Set(2, "—");
                empty.Set(3, "คู่แข่งจะเริ่มทยอยเปิดฟาร์มและฟาร์มเลี้ยงสัตว์เมื่อคุณเล่นต่อไป", RloCellTone.Plain);
                return;
            }

            foreach (var c in save.Competitors)
            {
                var row = NewRow("comp:" + c.CompanyId, pick: false);
                string locTag = c.IsVisiblySimulated && !string.IsNullOrWhiteSpace(c.AddressDisplay)
                    ? $"[เปิดจริง: {c.AddressDisplay}]"
                    : "[จำลอง]";
                row.Set(0, $"{locTag} {c.CompanyName} ({c.PrimaryProductName})");
                row.Set(1, $"${c.SellingPrice:F2}", c.SellingPrice);
                row.Set(2, $"{c.MarketSharePct:F1}%", c.MarketSharePct);
                string ownerPart = !string.IsNullOrWhiteSpace(c.OwnerRivalName) ? $" • {c.OwnerRivalName}" : string.Empty;
                row.Set(3, $"{c.BusinessType}{ownerPart} • {FormatLifecycleStatus(c.LifecycleStatus)} (กำลังผลิต {c.DailyProductionCapacity}/วัน)",
                    c.LifecycleStatus == CompetitorLifecycleStatus.Closed ? RloCellTone.Red : (c.IsVisiblySimulated ? RloCellTone.Green : RloCellTone.Plain));
            }
        }

        // ---------------- THAI LOCALIZATION HELPERS ----------------

        private static string FormatGameKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "-";
            var resolved = ModLoc.Get(key!);
            return string.IsNullOrWhiteSpace(resolved) ? key! : resolved;
        }

        private static string FormatItemName(string? itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return "-";
            var loc = ModLoc.Get(itemId!);
            if (!string.IsNullOrWhiteSpace(loc) && !string.Equals(loc, itemId, StringComparison.OrdinalIgnoreCase))
                return loc;

            return itemId!.ToLowerInvariant() switch
            {
                "ba:itemname_water" => "น้ำ (Water)",
                "ba:itemname_lettuceseeds" => "เมล็ดผักสลัด",
                "ba:itemname_tomatoseeds" => "เมล็ดมะเขือเทศ",
                "ba:itemname_appleseeds" => "เมล็ด / ต้นกล้าแอปเปิล",
                "ba:itemname_bananaseeds" => "เมล็ด / ต้นกล้ากล้วย",
                "ba:itemname_cornkernels" => "เมล็ดข้าวโพด",
                "ba:itemname_lettuce" => "ผักสลัดสด",
                "ba:itemname_tomato" => "มะเขือเทศสด",
                "ba:itemname_pepper" => "พริกหวานสด",
                "ba:itemname_apple" => "แอปเปิลสด",
                "ba:itemname_banana" => "กล้วยสด",
                "ba:itemname_grapes" => "องุ่นสด",
                "ba:itemname_milk" => "นมสด",
                "ba:itemname_groundbeef" => "เนื้อวัวบด",
                "ba:itemname_cheese" => "ชีส",
                "ba:itemname_tomatopaste" => "ซอสมะเขือเทศ",
                _ => itemId!
            };
        }

        private static string FormatNeighborhood(string? neighborhoodKey)
        {
            if (string.IsNullOrWhiteSpace(neighborhoodKey)) return "-";
            var loc = FormatGameKey(neighborhoodKey);
            if (!string.Equals(loc, neighborhoodKey, StringComparison.OrdinalIgnoreCase))
                return loc;

            return neighborhoodKey!.ToLowerInvariant() switch
            {
                "ba:neighborhood_lowermanhattan" => "แมนฮัตตันตอนล่าง",
                "ba:neighborhood_garmentdistrict" => "ย่านการ์เมนต์",
                "ba:neighborhood_hellskitchen" => "เฮลส์คิทเชน",
                "ba:neighborhood_midtown" => "มิดทาวน์",
                "ba:neighborhood_murrayhill" => "เมอร์เรย์ฮิลล์",
                "ba:neighborhood_industrycity" => "อินดัสทรีซิตี้",
                _ => neighborhoodKey!
            };
        }

        private static string FormatSkillName(string? skillKey)
        {
            if (string.IsNullOrWhiteSpace(skillKey)) return "ไม่ระบุทักษะ";
            var loc = FormatGameKey(skillKey);
            if (!string.Equals(loc, skillKey, StringComparison.OrdinalIgnoreCase))
                return loc;

            return skillKey!.ToLowerInvariant() switch
            {
                "ba:skill_factoryworker" => "พนักงานโรงงาน",
                "ba:skill_warehouseworker" => "พนักงานคลังสินค้า",
                _ => skillKey!
            };
        }

        private static string FormatEquipmentName(string? equipmentId)
        {
            if (string.IsNullOrWhiteSpace(equipmentId)) return "-";
            string itemKey = GameEquipmentRegistrar.GetEquipmentItemName(equipmentId!);
            var loc = ModLoc.Get(itemKey);
            if (!string.IsNullOrWhiteSpace(loc) && !string.Equals(loc, itemKey, StringComparison.OrdinalIgnoreCase))
                return loc;

            return equipmentId!;
        }

        private static string FormatCropName(string? cropId)
        {
            if (string.IsNullOrWhiteSpace(cropId)) return "-";
            return cropId!.ToLowerInvariant() switch
            {
                "lettuce" => "ผักสลัด",
                "spinach" => "ผักโขม",
                "tomato" => "มะเขือเทศ",
                "cucumber" => "แตงกวา",
                "strawberry" => "สตรอว์เบอร์รี",
                "bell_pepper" => "พริกหวาน",
                "basil" => "โหระพา",
                "mushroom" => "เห็ด",
                "apple_tree" => "ต้นแอปเปิล",
                "orange_tree" => "ต้นส้ม",
                "banana_tree" => "ต้นกล้วย",
                "grape_vine" => "องุ่น",
                "lemon_tree" => "ต้นมะนาว",
                "mango_tree" => "ต้นมะม่วง",
                _ => cropId!
            };
        }

        private static string FormatAnimalName(string? animalId)
        {
            if (string.IsNullOrWhiteSpace(animalId)) return "-";
            return animalId!.ToLowerInvariant() switch
            {
                "chicken" => "ไก่ไข่",
                "dairy_cow" => "โคนม",
                "meat_cow" => "โคเนื้อ",
                "pig" => "หมู",
                "goat" => "แพะนม",
                "sheep" => "แกะ",
                _ => animalId!
            };
        }

        private static string FormatRecipeName(string? recipeId)
        {
            if (string.IsNullOrWhiteSpace(recipeId)) return "-";
            return recipeId!.ToLowerInvariant() switch
            {
                "bottled_milk" => "นมพาสเจอร์ไรซ์บรรจุขวด",
                "artisan_cheese" => "ชีสฟาร์มเฮาส์",
                "farm_yogurt" => "โยเกิร์ตฟาร์มสด",
                "apple_juice" => "น้ำแอปเปิลสกัดเย็น",
                "orange_juice" => "น้ำส้มสกัดเย็น",
                "grape_juice" => "น้ำองุ่นคั้นสด",
                "tomato_sauce" => "ซอสมะเขือเทศโฮมเมด",
                "packed_vegetables" => "ผักสดแพ็กกล่อง",
                "packed_fruit" => "ผลไม้สดแพ็กกล่อง",
                "egg_carton_pack" => "ไข่ไก่แพ็กแผง",
                "packed_beef" => "เนื้อวัวชำแหละแพ็กสุญญากาศ",
                "packed_pork" => "เนื้อหมูชำแหละแพ็กสุญญากาศ",
                "wool_yarn" => "เส้นด้ายขนแกะ",
                "organic_compost" => "ปุ๋ยอินทรีย์จากมูลสัตว์",
                "wash_grade_vegetables" => "ขั้นที่ 1: ล้างและคัดเกรดผักสด",
                "line_pack_washed_veg" => "ขั้นที่ 2: บรรจุกล่องผักล้างแล้ว",
                "wash_grade_fruit" => "ขั้นที่ 1: ล้างและคัดเกรดผลไม้สด",
                "line_pack_washed_fruit" => "ขั้นที่ 2: บรรจุกล่องผลไม้ล้างแล้ว",
                "bulk_pasteurize_milk" => "ขั้นที่ 1: พาสเจอร์ไรซ์น้ำนมดิบ",
                "line_fill_bottled_milk" => "ขั้นที่ 2: บรรจุขวดนมพาสเจอร์ไรซ์",
                "line_aged_cheese" => "ขั้นที่ 2: บ่มชีสในถังสแตนเลส",
                "goat_cheese" => "ชีสนมแพะโฮมเมด",
                "line_probiotic_yogurt" => "ขั้นที่ 2: หมักโยเกิร์ตโพรไบโอติก",
                "bulk_press_juice" => "ขั้นที่ 1: คั้นน้ำผลไม้สกัดเย็น",
                "line_fill_fruit_juice" => "ขั้นที่ 2: บรรจุขวดน้ำผลไม้สด",
                "grade_clean_eggs" => "ขั้นที่ 1: ล้างและคัดเกรดไข่สด",
                "line_pack_graded_eggs" => "ขั้นที่ 2: บรรจุแผงไข่อัตโนมัติ",
                _ => recipeId!
            };
        }

        private static string FormatDispatchMode(FarmDispatchMode mode) => mode switch
        {
            FarmDispatchMode.KeepProcessingInputs => "เก็บวัตถุดิบแปรรูปไว้ 100%",
            FarmDispatchMode.ProcessedOnly => "ส่งเฉพาะสินค้าแปรรูป",
            _ => "ส่งทั้งหมด (สด + แปรรูป)"
        };

        private static string FormatItemDispatchAction(ItemDispatchAction action) => action switch
        {
            ItemDispatchAction.SendToWarehouse => "ส่งไปเก็บโกดัง",
            ItemDispatchAction.SellToImporter => "ส่งไปขาย Importer",
            _ => "เก็บไว้ในฟาร์ม"
        };

        private static RloCellTone ToneForItemDispatchAction(ItemDispatchAction action) => action switch
        {
            ItemDispatchAction.SendToWarehouse => RloCellTone.Green,
            ItemDispatchAction.SellToImporter => RloCellTone.Yellow,
            _ => RloCellTone.Plain
        };

        private static string FormatQuality(ProduceQuality quality) => quality switch
        {
            ProduceQuality.Poor => "ต่ำ",
            ProduceQuality.Normal => "ปกติ",
            ProduceQuality.Good => "ดี",
            ProduceQuality.Premium => "พรีเมียม",
            _ => quality.ToString()
        };

        private static string FormatStationKind(StationKind kind) => kind switch
        {
            StationKind.CropStation => "สถานีปลูกพืช",
            StationKind.OrchardStation => "สถานีสวนผลไม้",
            StationKind.LivestockPen => "คอกปศุสัตว์",
            StationKind.ProcessingMachine => "เครื่องจักรแปรรูป",
            StationKind.Storage => "คลังเก็บผลผลิต",
            StationKind.Support => "ระบบสนับสนุน",
            _ => kind.ToString()
        };

        private static string FormatWorkState(StationWorkState state) => state switch
        {
            StationWorkState.Idle => "ว่าง / รอทำงาน",
            StationWorkState.WaitingForInputs => "ขาดวัตถุดิบ",
            StationWorkState.WaitingForStaff => "รอพนักงานเข้ากะ",
            StationWorkState.Running => "กำลังทำงาน",
            StationWorkState.ReadyToHarvest => "พร้อมเก็บเกี่ยว",
            StationWorkState.StorageFull => "ชั้นวางเต็ม",
            StationWorkState.Broken => "เครื่องเสีย (ต้องซ่อม)",
            StationWorkState.Disabled => "ปิดใช้งานชั่วคราว",
            StationWorkState.Infested => "พบโรค/ศัตรูพืช",
            StationWorkState.MissingConnection => "ขาดการเชื่อมต่อสายการผลิต",
            _ => state.ToString()
        };

        private static string FormatBiosecurityIssue(BiosecurityIssueType issue) => issue switch
        {
            BiosecurityIssueType.None => "ไม่มีปัญหา",
            BiosecurityIssueType.Aphids => "เพลี้ยอ่อนระบาด",
            BiosecurityIssueType.Whiteflies => "แมลงหวี่ขาวระบาด",
            BiosecurityIssueType.SpiderMites => "ไรแดงระบาด",
            BiosecurityIssueType.FungalDisease => "โรคเชื้อราในพืช",
            BiosecurityIssueType.DirtyPen => "คอกสัตว์สกปรก",
            BiosecurityIssueType.AnimalIllness => "สัตว์ป่วย",
            BiosecurityIssueType.VentilationFailure => "ระบบระบายอากาศขัดข้อง",
            BiosecurityIssueType.WaterFailure => "ระบบน้ำขัดข้อง",
            _ => issue.ToString()
        };

        private static string FormatLifecycleStatus(CompetitorLifecycleStatus status) => status switch
        {
            CompetitorLifecycleStatus.Startup => "เพิ่งเปิดตัว",
            CompetitorLifecycleStatus.Operating => "เปิดดำเนินการ",
            CompetitorLifecycleStatus.Growing => "กำลังเติบโต",
            CompetitorLifecycleStatus.Expanding => "กำลังขยายกิจการ",
            CompetitorLifecycleStatus.Maturity => "ทรงตัว",
            CompetitorLifecycleStatus.Downsizing => "ลดขนาดกิจการ",
            CompetitorLifecycleStatus.Transitioning => "กำลังปรับเปลี่ยน",
            CompetitorLifecycleStatus.Closed => "ปิดกิจการ",
            _ => status.ToString()
        };

        private static string FormatStatusNote(string? note)
        {
            if (string.IsNullOrWhiteSpace(note)) return "-";
            string n = note!.Trim();

            return n switch
            {
                "Disabled" => "ปิดใช้งานชั่วคราว",
                "Broken - Repair required" => "เครื่องเสีย — ต้องซ่อมบำรุง",
                "No crop selected" => "ยังไม่เลือกชนิดพืช",
                "Invalid crop config" => "ข้อมูลพืชไม่ถูกต้อง",
                "Waiting for on-shift staff to plant" => "รอพนักงานเข้ากะมาปลูก",
                "Insufficient seeds in storage" => "เมล็ดพันธุ์ในคลังไม่พอ",
                "Water shortage in storage" => "น้ำในคลังไม่พอ",
                "Water shortage in storage!" => "น้ำในคลังไม่พอ!",
                "Feed shortage in storage!" => "อาหารสัตว์ในคลังไม่พอ!",
                "Low Fertilizer" => "ปุ๋ยอินทรีย์ไม่พอ",
                "Low Nutrients" => "สารละลายธาตุอาหารไม่พอ",
                "Native storage shelves full - cannot harvest" => "ชั้นวางเต็ม — เก็บเกี่ยวไม่ได้",
                "Native storage shelves full - cannot collect output" => "ชั้นวางเต็ม — เก็บผลผลิตไม่ได้",
                "Native storage shelves full - output blocked" => "ชั้นวางเต็ม — จ่ายผลผลิตไม่ได้",
                "Empty pen - purchase livestock" => "คอกว่าง — กรุณาซื้อสัตว์เข้าคอก",
                "Requires active Butchery Station for meat output" => "ต้องมีสถานีชำแหละที่ใช้งานได้",
                "No recipe assigned" => "ยังไม่ได้กำหนดสูตรผลิต",
                "Waiting for operator to load inputs" => "รอพนักงานเข้ากะเติมวัตถุดิบ",
                "Paused - awaiting shift operator" => "หยุดชั่วคราว — รอพนักงานเข้ากะ",
                "Repaired (100%)" => "ซ่อมบำรุงแล้ว (100%)",
                _ when n.StartsWith("Need ", StringComparison.Ordinal) => n.Replace("Need ", "ต้องการ ").Replace(" in storage", " ในคลัง"),
                _ when n.StartsWith("Planted ", StringComparison.Ordinal) => "ปลูกแล้ว: " + n.Substring("Planted ".Length),
                _ when n.StartsWith("Growing ", StringComparison.Ordinal) => "กำลังโต: " + n.Substring("Growing ".Length)
                    .Replace("[Poor]", "[ต่ำ]").Replace("[Normal]", "[ปกติ]").Replace("[Good]", "[ดี]").Replace("[Premium]", "[พรีเมียม]"),
                _ when n.StartsWith("Ready to harvest ", StringComparison.Ordinal) => "พร้อมเก็บเกี่ยว: " + n.Substring("Ready to harvest ".Length).Replace("(awaiting staff)", "(รอพนักงาน)"),
                _ when n.StartsWith("Harvested ", StringComparison.Ordinal) => "เก็บเกี่ยวแล้ว: " + n.Substring("Harvested ".Length)
                    .Replace("[Poor]", "[ต่ำ]").Replace("[Normal]", "[ปกติ]").Replace("[Good]", "[ดี]").Replace("[Premium]", "[พรีเมียม]"),
                _ when n.StartsWith("Processing ", StringComparison.Ordinal) => "กำลังแปรรูป: " + n.Substring("Processing ".Length),
                _ when n.StartsWith("Completed ", StringComparison.Ordinal) => "ผลิตเสร็จแล้ว: " + n.Substring("Completed ".Length),
                _ when n.StartsWith("Missing ingredients for ", StringComparison.Ordinal) => "ขาดวัตถุดิบสำหรับ: " + n.Substring("Missing ingredients for ".Length),
                _ when n.StartsWith("Housing ", StringComparison.Ordinal) => "เลี้ยงอยู่: " + n.Substring("Housing ".Length),
                _ when n.StartsWith("Maturing ", StringComparison.Ordinal) => "กำลังโตเต็มวัย: " + n.Substring("Maturing ".Length),
                _ when n.StartsWith("Ready to collect from ", StringComparison.Ordinal) => "พร้อมเก็บผลผลิตจาก " + n.Substring("Ready to collect from ".Length).Replace("(awaiting staff)", "(รอพนักงาน)"),
                _ when n.StartsWith("Collected ", StringComparison.Ordinal) => "เก็บผลผลิตแล้ว: " + n.Substring("Collected ".Length),
                _ when n.StartsWith("Biosecurity issue: ", StringComparison.Ordinal) => "พบปัญหาชีวภาพ: " + n.Substring("Biosecurity issue: ".Length),
                _ when n.StartsWith("Treated ", StringComparison.Ordinal) => "กำจัดปัญหาแล้ว: " + n.Substring("Treated ".Length),
                _ => n
            };
        }

        private static string FormatAlertSeverity(FarmAlertSeverity severity) => severity switch
        {
            FarmAlertSeverity.Critical => "ด่วน",
            FarmAlertSeverity.Warning => "คำเตือน",
            FarmAlertSeverity.Info => "ข้อมูล",
            _ => severity.ToString()
        };

        private List<string> FormatAlertLines(FarmFacilityData farm, FarmAlert alert)
        {
            var lines = new List<string>();
            string sev = FormatAlertSeverity(alert.Severity);
            string id = alert.AlertId ?? string.Empty;

            if (string.Equals(id, "no_storage", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add($"• [{sev}] ยังไม่มีชั้นวางสินค้าหรือตู้แช่เย็น — วาง Pallet / Storage Shelf หรือตู้แช่เย็นในฟาร์มเพื่อเก็บผลผลิต");
                return lines;
            }

            if (string.Equals(id, "no_staff", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add($"• [{sev}] ยังไม่มีพนักงานประจำฟาร์มนี้ — กรุณาจ้างพนักงานหรือกด 'เปิดตำแหน่งงาน (RLO)'");
                return lines;
            }

            if (string.Equals(id, "dispatch_no_vehicle", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add($"• [{sev}] เปิดส่งผลผลิตไปโกดังไว้ แต่ยังไม่มีรถขนส่งประจำ/จอดที่ฟาร์มนี้");
                return lines;
            }

            if (string.Equals(id, "dispatch_no_driver", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add($"• [{sev}] เปิดส่งผลผลิตไปโกดังไว้ แต่ยังไม่มีพนักงานขับรถ (Driver) หรือพนักงานคลังสินค้าเกษตรประจำฟาร์ม");
                return lines;
            }

            if (string.Equals(id, "dispatch_dest_full", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add($"• [{sev}] โกดังปลายทาง '{farm.DestinationWarehouseName}' ชั้นวางเต็มแล้ว ไม่สามารถส่งผลผลิตเพิ่มได้");
                return lines;
            }

            if (string.Equals(id, "broken_eq", StringComparison.OrdinalIgnoreCase))
            {
                float threshold = _coordinator?.Config.Balance.BreakdownConditionThreshold ?? 0f;
                var broken = farm.Stations.Where(s => s.Condition <= threshold).ToList();
                if (broken.Count > 0)
                {
                    var grouped = broken
                        .GroupBy(s => FormatEquipmentName(s.EquipmentId))
                        .Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key)
                        .Take(3);
                    lines.Add($"• [{sev}] อุปกรณ์เสีย ({broken.Count} เครื่อง) ต้องซ่อม: {string.Join(", ", grouped)}");
                }
                else
                {
                    lines.Add($"• [{sev}] มีอุปกรณ์เสียที่ต้องซ่อมบำรุง");
                }
                return lines;
            }

            if (string.Equals(id, "missing_connections", StringComparison.OrdinalIgnoreCase))
            {
                var disconnected = farm.Stations
                    .Where(s => s.IsEnabled &&
                                (s.WorkState == StationWorkState.MissingConnection ||
                                 !string.IsNullOrEmpty(s.MissingConnectionsSummary)))
                    .ToList();

                if (disconnected.Count == 0)
                {
                    lines.Add($"• [{sev}] มีอุปกรณ์ขาดการเชื่อมต่อสายการผลิต");
                    return lines;
                }

                var groups = disconnected
                    .GroupBy(s => new
                    {
                        Name = FormatEquipmentName(s.EquipmentId),
                        Missing = string.IsNullOrWhiteSpace(s.MissingConnectionsSummary)
                            ? "อุปกรณ์สนับสนุนรอบข้าง"
                            : s.MissingConnectionsSummary.Trim()
                    })
                    .ToList();

                int shownCount = 0;
                foreach (var g in groups.Take(3))
                {
                    int c = g.Count();
                    shownCount += c;
                    string countSuffix = c > 1 ? $" x{c}" : string.Empty;
                    lines.Add($"• [{sev}] {g.Key.Name}{countSuffix} ขาด: {g.Key.Missing}");
                }

                int remaining = disconnected.Count - shownCount;
                if (remaining > 0)
                {
                    lines.Add($"• [{sev}] และอีก {remaining} เครื่องที่ยังต่อสายการผลิตไม่ครบ");
                }
                return lines;
            }

            if (id.StartsWith("pest_", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace(alert.StationInstanceId))
            {
                var st = !string.IsNullOrWhiteSpace(alert.StationInstanceId)
                    ? farm.Stations.FirstOrDefault(s => string.Equals(s.InstanceId, alert.StationInstanceId, StringComparison.OrdinalIgnoreCase))
                    : null;
                if (st != null && st.ActiveIssue != BiosecurityIssueType.None)
                {
                    lines.Add($"• [{sev}] พบ{FormatBiosecurityIssue(st.ActiveIssue)}ที่ {FormatEquipmentName(st.EquipmentId)} — ไปแท็บ 'ชีวภาพ' เพื่อพ่นยาหรือทำความสะอาด");
                    return lines;
                }
            }

            lines.Add($"• [{sev}] {alert.Message}");
            return lines;
        }
    }
}
