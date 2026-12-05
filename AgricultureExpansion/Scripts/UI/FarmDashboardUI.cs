#nullable enable
using System;
using System.Linq;
using AgricultureExpansion.Biosecurity;
using AgricultureExpansion.Core;
using AgricultureExpansion.Farming;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using Localizor;
using TMPro;
using UI.Smartphone;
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
        MarketAndRivals = 6
    }

    /// <summary>
    /// Farm Manager App styled identically to Real Life Overhaul's Company (บริษัท) app inside
    /// Big Ambitions' native FullMenu.appsContainer: transparent glass backdrop, white scrollable
    /// left inspector card with top accent bar & orange/blue action buttons, right folder tabs,
    /// crisp white table header, and spaced rounded dark-slate rows.
    /// Strictly enforces Physical Factory Farming: zero instant-produce or free-money buttons.
    /// </summary>
    public sealed class FarmDashboardUI : MonoBehaviour
    {
        // RLO Company Exact Color Palette
        private static readonly Color BgFallbackFull = new(0.243f, 0.290f, 0.341f, 0.96f);
        private static readonly Color BgTopFallback = new(0.275f, 0.365f, 0.455f, 1f);
        private static readonly Color BgLeftCard = new(0.985f, 0.988f, 0.992f, 1f);
        private static readonly Color BgLeftSection = new(0.945f, 0.955f, 0.965f, 1f);
        private static readonly Color AccentNavy = new(0.145f, 0.265f, 0.445f, 1f);
        private static readonly Color BtnOrange = new(0.965f, 0.625f, 0.320f, 1f);
        private static readonly Color BtnBlue = new(0.145f, 0.485f, 0.905f, 1f);
        private static readonly Color BtnGreen = new(0.115f, 0.565f, 0.325f, 1f);
        private static readonly Color BtnRed = new(0.885f, 0.285f, 0.305f, 1f);
        private static readonly Color BgTabActive = new(0.970f, 0.976f, 0.982f, 1f);
        private static readonly Color BgTabInactive = new(0.680f, 0.715f, 0.750f, 0.88f);
        private static readonly Color BgTableHeader = new(0.970f, 0.976f, 0.982f, 1f);
        private static readonly Color BgRowEven = new(0.275f, 0.318f, 0.362f, 0.95f);
        private static readonly Color BgRowOdd = new(0.305f, 0.349f, 0.394f, 0.95f);
        private static readonly Color BgRowSelected = new(0.765f, 0.796f, 0.824f, 0.98f);
        private static readonly Color TextDark = new(0.135f, 0.165f, 0.205f, 1f);
        private static readonly Color TextDarkMuted = new(0.365f, 0.415f, 0.470f, 1f);
        private static readonly Color DividerLight = new(0.850f, 0.875f, 0.900f, 1f);

        private FarmSimulationCoordinator? _coordinator;
        private FarmSaveManager? _saveManager;

        private Canvas? _fallbackCanvas;
        private FullMenu? _hostFullMenu;
        private bool _mountedInFullMenu;
        private GameObject? _rootPanel;
        private GameObject? _fallbackTopBar;
        private TMP_Text? _subHeaderText;
        private RectTransform? _leftScrollContent;
        private RectTransform? _leftFooterButtons;
        private RectTransform? _tabStripContainer;
        private RectTransform? _tableHeaderContainer;
        private RectTransform? _tableContentContainer;
        private GameObject? _bannerGo;
        private Image? _bannerBg;
        private TMP_Text? _bannerText;

        private SmartphoneAppButton? _phoneAppButton;
        private GameObject? _phoneAppButtonGo;
        private TMP_Text? _phoneAppButtonLabel;
        private FullMenuAppButton? _fullMenuAppButton;
        private GameObject? _fullMenuButtonGo;
        private TMP_Text? _fullMenuButtonLabel;
        private float _nextPhoneAttachAttemptTime;
        private int _phoneAttachAttempts;

        private FarmDashboardTab _activeTab = FarmDashboardTab.Overview;
        private int _selectedFarmIndex;
        private string? _selectedStationId;
        private bool _isOpen;
        private string _bannerMessage = string.Empty;
        private bool _bannerIsError;

        public bool IsOpen => _isOpen;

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

            BuildRLOCompanyShell();
            SetWindowVisible(false);
        }

        private void OnDestroy()
        {
            LocalizorManager.OnLanguageChanged -= HandleLanguageChanged;
            if (_phoneAppButtonGo != null) { Destroy(_phoneAppButtonGo); _phoneAppButtonGo = null; _phoneAppButton = null; }
            if (_fullMenuButtonGo != null) { Destroy(_fullMenuButtonGo); _fullMenuButtonGo = null; _fullMenuAppButton = null; }
            if (_mountedInFullMenu && _rootPanel != null) { Destroy(_rootPanel); _rootPanel = null; }
        }

        private void HandleLanguageChanged()
        {
            string lbl = ModLoc.Get("agrifarm.ui.button");
            if (_phoneAppButtonLabel != null) _phoneAppButtonLabel.text = lbl;
            if (_fullMenuButtonLabel != null) _fullMenuButtonLabel.text = lbl;
            RefreshView();
        }

        private void Update()
        {
            try
            {
                if ((_phoneAppButtonGo == null || _fullMenuButtonGo == null || !_mountedInFullMenu) && _phoneAttachAttempts < 20 && Time.unscaledTime >= _nextPhoneAttachAttemptTime)
                {
                    _phoneAttachAttempts++;
                    float delay = Mathf.Min(8.0f, 1.0f * (1 << Math.Min(_phoneAttachAttempts - 1, 3)));
                    _nextPhoneAttachAttemptTime = Time.unscaledTime + delay;
                    TryAttachButtonsAndMount();
                }

                if (_mountedInFullMenu && _isOpen && _hostFullMenu != null && _hostFullMenu.appsContainer != null)
                {
                    if (!FullMenu.IsOpen || (_rootPanel != null && !_rootPanel.activeSelf))
                    {
                        _isOpen = false;
                        try { _fullMenuAppButton?.HideSelectedIcon(); } catch { }
                    }
                    else
                    {
                        for (int i = 0; i < _hostFullMenu.appsContainer.childCount; i++)
                        {
                            var ch = _hostFullMenu.appsContainer.GetChild(i).gameObject;
                            if (ch != _rootPanel && ch.activeSelf)
                            {
                                _rootPanel?.SetActive(false);
                                _isOpen = false;
                                try { _fullMenuAppButton?.HideSelectedIcon(); } catch { }
                                break;
                            }
                        }
                    }
                }

                var kb = Keyboard.current;
                if (kb == null) return;

                if (kb.f9Key.wasPressedThisFrame)
                {
                    if (!GameManager.ShouldBlockKeyboardShortcuts() && !GameManager.HasInputSelected())
                        ToggleWindow();
                }
                else if (_isOpen && !_mountedInFullMenu && kb.escapeKey.wasPressedThisFrame && !GameManager.HasInputSelected())
                {
                    SetWindowVisible(false);
                }
            }
            catch { }
        }

        private void TryAttachButtonsAndMount()
        {
            string lbl = ModLoc.Get("agrifarm.ui.button");
            var sprite = FarmIconGenerator.GetOrCreateFarmSprite();

            if (_phoneAppButtonGo == null &&
                BizPhoneButtonHelper.TryAttachHudPhoneButton("AGRI_SmartphoneAppButton", lbl, sprite, ToggleWindow,
                    out _phoneAppButtonGo, out _phoneAppButton, out _phoneAppButtonLabel))
            {
                UpdatePhoneBadge();
            }

            if (_fullMenuButtonGo == null)
            {
                BizPhoneButtonHelper.TryAttachFullMenuTopBarButton("AGRI_FullMenuAppButton", lbl, sprite,
                    () => SetWindowVisible(true), out _fullMenuButtonGo, out _fullMenuAppButton, out _fullMenuButtonLabel,
                    closeFullMenuOnClick: false);
            }

            if (!_mountedInFullMenu && _rootPanel != null)
            {
                try
                {
                    var fullMenu = UnityEngine.Object.FindObjectOfType<FullMenu>(true);
                    if (fullMenu == null || fullMenu.appsContainer == null) return;

                    _hostFullMenu = fullMenu;
                    _rootPanel.transform.SetParent(fullMenu.appsContainer, false);
                    BizPhoneButtonHelper.FitPanelToFullMenuContainer(_rootPanel.GetComponent<RectTransform>(), fullMenu.appsContainer);

                    var bg = _rootPanel.GetComponent<Image>();
                    if (bg != null) bg.color = new Color(0f, 0f, 0f, 0f);
                    if (_fallbackTopBar != null) _fallbackTopBar.SetActive(false);
                    if (_fallbackCanvas != null) _fallbackCanvas.enabled = false;

                    _rootPanel.SetActive(false);
                    _mountedInFullMenu = true;
                    ModLogger.Info("Mounted FarmDashboardUI (RLO Company style) inside FullMenu.appsContainer!");
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"Could not mount FarmDashboardUI inside FullMenu: {ex.Message}");
                }
            }
        }

        private void UpdatePhoneBadge()
        {
            if (_phoneAppButton == null || _saveManager == null) return;
            try
            {
                int alerts = _saveManager.CurrentData.Farms.Sum(f => f.Alerts.Count);
                _phoneAppButton.UpdateBadgeCount(alerts);
            }
            catch { }
        }

        public void ToggleWindow() => SetWindowVisible(!_isOpen);

        public void OpenToTab(FarmDashboardTab tab)
        {
            _activeTab = tab;
            _selectedStationId = null;
            _bannerMessage = string.Empty;
            SetWindowVisible(true);
            RefreshView();
        }

        public void SetWindowVisible(bool visible)
        {
            _isOpen = visible;

            if (_mountedInFullMenu && _hostFullMenu != null && _hostFullMenu.appsContainer != null && _rootPanel != null)
            {
                if (visible)
                {
                    try
                    {
                        if (!FullMenu.IsOpen) _hostFullMenu.Toggle(true);
                        for (int i = 0; i < _hostFullMenu.appsContainer.childCount; i++)
                        {
                            var ch = _hostFullMenu.appsContainer.GetChild(i).gameObject;
                            if (ch != _rootPanel && ch.activeSelf) ch.SetActive(false);
                        }
                        _rootPanel.SetActive(true);
                        BizPhoneButtonHelper.FitPanelToFullMenuContainer(_rootPanel.GetComponent<RectTransform>(), _hostFullMenu.appsContainer);
                        if (_hostFullMenu.appNameLabel != null)
                        {
                            var tmp = _hostFullMenu.appNameLabel.GetComponent<TMP_Text>();
                            if (tmp != null) tmp.text = ModLoc.Get("agrifarm.ui.title");
                        }
                        var allFmBtns = _hostFullMenu.GetComponentsInChildren<FullMenuAppButton>(false);
                        for (int i = 0; i < allFmBtns.Length; i++) allFmBtns[i]?.HideSelectedIcon();
                        _fullMenuAppButton?.ShowSelectedIcon();
                    }
                    catch { }
                }
                else
                {
                    _rootPanel.SetActive(false);
                    try { _fullMenuAppButton?.HideSelectedIcon(); } catch { }
                }
            }
            else
            {
                if (_fallbackCanvas != null && _fallbackCanvas.enabled != visible) _fallbackCanvas.enabled = visible;
                if (_rootPanel != null) _rootPanel.SetActive(visible);
            }

            if (visible && _coordinator != null && _saveManager != null)
            {
                _coordinator.SyncWithNativeWorld(_saveManager.CurrentData, TimeHelper.CurrentDay);
                RefreshView();
            }
        }

        private void ShowBanner(string message, bool isError = false)
        {
            _bannerMessage = message;
            _bannerIsError = isError;
            UpdateBannerVisual();
        }

        private void UpdateBannerVisual()
        {
            if (_bannerGo == null || _bannerText == null || _bannerBg == null) return;
            bool show = !string.IsNullOrWhiteSpace(_bannerMessage);
            _bannerGo.SetActive(show);
            if (!show) return;
            _bannerText.text = _bannerMessage;
            _bannerBg.color = _bannerIsError ? BtnRed : BtnGreen;
        }

        // ---------------- BUILD RLO COMPANY EXACT SHELL ----------------
        private void BuildRLOCompanyShell()
        {
            _fallbackCanvas = gameObject.AddComponent<Canvas>();
            _fallbackCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fallbackCanvas.sortingOrder = 505;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            _rootPanel = FarmUiFactory.CreatePanel("AgriFarm_FullScreen", transform, BgFallbackFull);
            FarmUiFactory.StretchFull(_rootPanel.GetComponent<RectTransform>());

            var rootVlg = _rootPanel.AddComponent<VerticalLayoutGroup>();
            rootVlg.spacing = 0f;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            // Fallback top bar (hidden automatically when mounted inside FullMenu!)
            _fallbackTopBar = FarmUiFactory.CreatePanel("FallbackTopBar", _rootPanel.transform, BgTopFallback);
            var topLe = _fallbackTopBar.AddComponent<LayoutElement>();
            topLe.preferredHeight = 72f; topLe.minHeight = 72f; topLe.flexibleHeight = 0f;
            var topHlg = _fallbackTopBar.AddComponent<HorizontalLayoutGroup>();
            topHlg.padding = new RectOffset(36, 36, 0, 0); topHlg.spacing = 14f;
            topHlg.childControlWidth = true; topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false; topHlg.childForceExpandHeight = false;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            FarmUiFactory.CreateIcon(_fallbackTopBar.transform, FarmIconGenerator.GetOrCreateFarmSprite(), Color.white, 38f);
            FarmUiFactory.CreateText(_fallbackTopBar.transform, ModLoc.Get("agrifarm.ui.title"), 26, FontStyle.Bold, Color.white, flexibleWidth: 1f, preferredHeight: 40f);
            FarmUiFactory.CreateButton(_fallbackTopBar.transform, "✕ ปิด [ESC]", BtnRed, () => SetWindowVisible(false), preferredWidth: 118f, preferredHeight: 36f, fontSize: 13);

            // Body Wrapper
            var bodyWrap = new GameObject("BodyWrap");
            bodyWrap.transform.SetParent(_rootPanel.transform, false);
            var bwLe = bodyWrap.AddComponent<LayoutElement>();
            bwLe.flexibleWidth = 1f; bwLe.flexibleHeight = 1f;
            var bwVlg = bodyWrap.AddComponent<VerticalLayoutGroup>();
            bwVlg.padding = new RectOffset(36, 36, 18, 18);
            bwVlg.spacing = 14f;
            bwVlg.childControlWidth = true; bwVlg.childControlHeight = true;
            bwVlg.childForceExpandWidth = true; bwVlg.childForceExpandHeight = false;

            // Sub-header line ("ฟาร์ม: 0 | แจ้งเตือน: 0") — exact match to RLO Company!
            var subRow = FarmUiFactory.CreateHorizontalRow(bodyWrap.transform, "SubHeaderRow", 12f, 38f);
            _subHeaderText = FarmUiFactory.CreateText(subRow.transform, "", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 34f);

            // 2-Column Split (Left White Company Card 430px + Right Folder Tabs & Table)
            var split = new GameObject("TwoColumnSplit");
            split.transform.SetParent(bodyWrap.transform, false);
            var spLe = split.AddComponent<LayoutElement>();
            spLe.flexibleWidth = 1f; spLe.flexibleHeight = 1f;
            var spHlg = split.AddComponent<HorizontalLayoutGroup>();
            spHlg.spacing = 24f;
            spHlg.childControlWidth = true; spHlg.childControlHeight = true;
            spHlg.childForceExpandWidth = false; spHlg.childForceExpandHeight = true;

            // LEFT WHITE COMPANY CARD (Exact RLO Company style!)
            var leftCard = FarmUiFactory.CreateRoundedPanel("LeftCompanyCard", split.transform, BgLeftCard, new Color(0.84f, 0.87f, 0.90f), radius: 10);
            var lcLe = leftCard.AddComponent<LayoutElement>();
            lcLe.preferredWidth = 430f; lcLe.minWidth = 430f; lcLe.flexibleWidth = 0f; lcLe.flexibleHeight = 1f;
            var lcVlg = leftCard.AddComponent<VerticalLayoutGroup>();
            lcVlg.padding = new RectOffset(20, 20, 18, 16); lcVlg.spacing = 10f;
            lcVlg.childControlWidth = true; lcVlg.childControlHeight = true;
            lcVlg.childForceExpandWidth = true; lcVlg.childForceExpandHeight = false;

            var (_, leftScrollContent) = FarmUiFactory.CreateScrollView(leftCard.transform, padding: 2);
            var lsvlg = leftScrollContent.GetComponent<VerticalLayoutGroup>();
            if (lsvlg != null) lsvlg.spacing = 10f;
            _leftScrollContent = leftScrollContent;

            var footerWrap = new GameObject("LeftFooterActions");
            footerWrap.transform.SetParent(leftCard.transform, false);
            var fwLe = footerWrap.AddComponent<LayoutElement>();
            fwLe.flexibleWidth = 1f; fwLe.flexibleHeight = 0f;
            var fwVlg = footerWrap.AddComponent<VerticalLayoutGroup>();
            fwVlg.spacing = 8f;
            fwVlg.childControlWidth = true; fwVlg.childControlHeight = true;
            fwVlg.childForceExpandWidth = true; fwVlg.childForceExpandHeight = false;
            _leftFooterButtons = footerWrap.GetComponent<RectTransform>();

            // RIGHT TABLE WORKSPACE
            var rightCol = new GameObject("RightTableColumn");
            rightCol.transform.SetParent(split.transform, false);
            var rcLe = rightCol.AddComponent<LayoutElement>();
            rcLe.flexibleWidth = 1f; rcLe.flexibleHeight = 1f;
            var rcVlg = rightCol.AddComponent<VerticalLayoutGroup>();
            rcVlg.spacing = 0f;
            rcVlg.childControlWidth = true; rcVlg.childControlHeight = true;
            rcVlg.childForceExpandWidth = true; rcVlg.childForceExpandHeight = false;

            var tabStrip = FarmUiFactory.CreateHorizontalRow(rightCol.transform, "FolderTabStrip", 4f, 40f);
            _tabStripContainer = tabStrip.GetComponent<RectTransform>();

            _bannerGo = FarmUiFactory.CreatePanel("FeedbackBanner", rightCol.transform, BtnGreen);
            var banLe = _bannerGo.AddComponent<LayoutElement>();
            banLe.preferredHeight = 32f; banLe.minHeight = 32f; banLe.flexibleHeight = 0f;
            _bannerBg = _bannerGo.GetComponent<Image>();
            _bannerText = FarmUiFactory.CreateText(_bannerGo.transform, "", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            FarmUiFactory.StretchFull(_bannerText.rectTransform);
            _bannerGo.SetActive(false);

            var headerBar = FarmUiFactory.CreatePanel("TableHeaderBar", rightCol.transform, BgTableHeader);
            var hbLe = headerBar.AddComponent<LayoutElement>();
            hbLe.preferredHeight = 44f; hbLe.minHeight = 44f; hbLe.flexibleHeight = 0f;
            var hbHlg = headerBar.AddComponent<HorizontalLayoutGroup>();
            hbHlg.padding = new RectOffset(14, 14, 0, 0); hbHlg.spacing = 8f;
            hbHlg.childControlWidth = true; hbHlg.childControlHeight = true;
            hbHlg.childForceExpandWidth = false; hbHlg.childForceExpandHeight = false;
            hbHlg.childAlignment = TextAnchor.MiddleLeft;
            _tableHeaderContainer = headerBar.GetComponent<RectTransform>();

            var (_, tableContent) = FarmUiFactory.CreateScrollView(rightCol.transform, padding: 0);
            var tvlg = tableContent.GetComponent<VerticalLayoutGroup>();
            if (tvlg != null)
            {
                tvlg.padding = new RectOffset(0, 0, 10, 10);
                tvlg.spacing = 7f;
            }
            _tableContentContainer = tableContent;
        }

        private static void ClearChildren(Transform? parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }

        public void RefreshView()
        {
            UpdatePhoneBadge();
            if (!_isOpen || _coordinator == null || _saveManager == null) return;

            var save = _saveManager.CurrentData;
            var farms = save.Farms;
            int totalAlerts = farms.Sum(f => f.Alerts.Count);

            if (_subHeaderText != null)
                _subHeaderText.text = $"ฟาร์ม: {farms.Count}  |  แจ้งเตือน: {totalAlerts}";

            if (_selectedFarmIndex >= farms.Count) _selectedFarmIndex = 0;
            var selectedFarm = farms.Count > 0 ? farms[_selectedFarmIndex] : null;

            RenderFolderTabs();
            RenderLeftCompanyCard(save, selectedFarm);
            UpdateBannerVisual();

            ClearChildren(_tableHeaderContainer);
            ClearChildren(_tableContentContainer);

            switch (_activeTab)
            {
                case FarmDashboardTab.Overview: RenderOverviewTable(farms); break;
                case FarmDashboardTab.Crops: RenderCropsTable(selectedFarm); break;
                case FarmDashboardTab.Livestock: RenderLivestockTable(selectedFarm); break;
                case FarmDashboardTab.Processing: RenderProcessingTable(selectedFarm); break;
                case FarmDashboardTab.Biosecurity: RenderBiosecurityTable(selectedFarm); break;
                case FarmDashboardTab.StaffAndStock: RenderStaffAndStockTable(selectedFarm); break;
                case FarmDashboardTab.MarketAndRivals: RenderMarketAndRivalsTable(save); break;
            }
        }

        // ---------------- LEFT WHITE COMPANY INSPECTOR CARD ----------------
        private void RenderLeftCompanyCard(FarmSaveData save, FarmFacilityData? farm)
        {
            ClearChildren(_leftScrollContent);
            ClearChildren(_leftFooterButtons);
            if (_leftScrollContent == null || _leftFooterButtons == null) return;

            // Navy top accent bar (exact match to RLO Company screenshot!)
            var bar = FarmUiFactory.CreatePanel("NavyAccent", _leftScrollContent, AccentNavy);
            var barLe = bar.AddComponent<LayoutElement>();
            barLe.preferredWidth = 36f; barLe.preferredHeight = 4f; barLe.minHeight = 4f; barLe.flexibleWidth = 0f; barLe.flexibleHeight = 0f;

            // If a specific physical station is selected, show its inspector controls on the left!
            if (farm != null && !string.IsNullOrEmpty(_selectedStationId))
            {
                var st = farm.Stations.FirstOrDefault(s => s.InstanceId == _selectedStationId);
                if (st != null)
                {
                    RenderSelectedStationInspector(farm, st);
                    return;
                }
            }

            // Default Company Overview Card (exact RLO Company structure!)
            var compat = _coordinator!.World.GetCompatibilityInfo();
            FarmUiFactory.CreateText(_leftScrollContent, farm != null ? farm.BusinessName : "ธุรกิจฟาร์มเกษตร", 21, FontStyle.Bold, TextDark);

            // Section 1: สิ่งที่ต้องจัดการ
            var s1 = CreateWhiteSection(_leftScrollContent, "สิ่งที่ต้องจัดการ");
            if (farm == null || farm.Alerts.Count == 0)
            {
                FarmUiFactory.CreateText(s1.transform, "วันนี้ไม่มีเรื่องต้องจัดการ", 12, FontStyle.Normal, TextDarkMuted);
            }
            else
            {
                foreach (var a in farm.Alerts.Take(4))
                    FarmUiFactory.CreateText(s1.transform, $"• [{a.Severity}] {a.Message}", 12, FontStyle.Normal, a.Severity == FarmAlertSeverity.Critical ? BtnRed : TextDark);
            }

            // Section 2: ภาพรวม
            var s2 = CreateWhiteSection(_leftScrollContent, "ภาพรวม");
            int totalStaff = save.Farms.Sum(f => f.AssignedStaffCount);
            int totalStations = save.Farms.Sum(f => f.Stations.Count);
            float estOutput = farm?.TodayKpi.EstimatedOutputValue ?? 0f;
            float estCosts = farm != null ? (farm.TodayKpi.DailyUtilityCost + farm.TodayKpi.DailyMaintenanceCost + farm.TodayKpi.DailyAnimalUpkeepCost + farm.TodayKpi.DailyEmployeeWageEstimate) : 0f;

            AddLightKvRow(s2.transform, "ธุรกิจฟาร์ม", save.Farms.Count.ToString(), TextDark);
            AddLightKvRow(s2.transform, "พนักงานทั้งหมด", totalStaff.ToString(), TextDark);
            AddLightKvRow(s2.transform, "อุปกรณ์ที่วางจริง", totalStations.ToString(), TextDark);
            if (farm != null)
            {
                AddLightKvRow(s2.transform, "มูลค่าผลผลิตวันนี้", $"${estOutput:N0}", BtnGreen);
                AddLightKvRow(s2.transform, "กำไรสุทธิคาดการณ์/วัน", $"${(estOutput - estCosts):N0}", (estOutput - estCosts) >= 0f ? BtnGreen : BtnRed);
            }

            // Section 3: สิ่งแวดล้อม & ระบบสนับสนุน
            var s3 = CreateWhiteSection(_leftScrollContent, "สิ่งแวดล้อมและระบบสนับสนุน");
            if (farm == null)
            {
                FarmUiFactory.CreateText(s3.transform,
                    "1. เช่าอาคารโกดัง (Warehouse) ในเมือง\n" +
                    "2. เปิดกิจการฟาร์ม (ไฮโดรโปนิกส์ / สวนผลไม้ / ปศุสัตว์ / แปรรูป)\n" +
                    "3. โทรสั่งอุปกรณ์จาก 'บริษัท AgriFarm Supply' ในรายชื่อผู้ติดต่อ",
                    12, FontStyle.Normal, TextDarkMuted);
            }
            else
            {
                AddLightKvRow(s3.transform, "อุณหภูมิ / ความชื้น", $"{farm.TemperatureC:F1}°C / {farm.HumidityPct:F0}%", TextDark);
                AddLightKvRow(s3.transform, "ความสะอาด / ความเสี่ยงศัตรูพืช", $"{farm.CleanlinessScore:F0}% / {farm.PestRiskScore:F0}%", farm.PestRiskScore >= 50f ? BtnRed : TextDark);
                AddLightKvRow(s3.transform, "ชั้นเก็บของ / ห้องเย็น", $"{farm.StorageRackCount} / {farm.ColdStorageCount}", TextDark);
                AddLightKvRow(s3.transform, "ความเข้ากันได้", compat.IsRLODetected ? $"RLO v{compat.RLOVersion}" : "Vanilla Rules", TextDarkMuted);
            }

            // Orange + Blue Action Buttons (exact match to RLO Company!)
            var btnRow = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons, "CompanyBtns", 8f, 38f);
            FarmUiFactory.CreateButton(btnRow.transform, "ทำความสะอาดคอก", BtnOrange, () =>
            {
                if (farm == null) return;
                _coordinator.Biosecurity.CleanFacilityAndPens(farm);
                ShowBanner("ทำความสะอาดฟาร์มและคอกสัตว์เรียบร้อยแล้ว ความเสี่ยงโรค/แมลงลดลง");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, preferredWidth: -1f, preferredHeight: 38f, fontSize: 13, interactable: farm != null, radius: 7);

            FarmUiFactory.CreateButton(btnRow.transform, "รีเฟรชข้อมูล", BtnBlue, () =>
            {
                _coordinator.SyncWithNativeWorld(_saveManager!.CurrentData, TimeHelper.CurrentDay);
                ShowBanner("ซิงค์ข้อมูลอุปกรณ์และพนักงานในอาคารฟาร์มเรียบร้อยแล้ว");
                RefreshView();
            }, preferredWidth: -1f, preferredHeight: 38f, fontSize: 13, radius: 7);

            FarmUiFactory.CreateText(_leftFooterButtons, "คู่มือ: คลิกที่แถวฟาร์มหรืออุปกรณ์เพื่อจัดการรายละเอียด [F9]", 11, FontStyle.Normal, TextDarkMuted);
        }

        private void RenderSelectedStationInspector(FarmFacilityData farm, FarmStationState st)
        {
            FarmUiFactory.CreateText(_leftScrollContent!, st.EquipmentId, 19, FontStyle.Bold, TextDark);
            FarmUiFactory.CreateText(_leftScrollContent!, $"ประเภท: {st.Kind} • สถานะ: {st.WorkState}", 12, FontStyle.Bold, TextDarkMuted);

            var s1 = CreateWhiteSection(_leftScrollContent!, "สถานะอุปกรณ์");
            AddLightKvRow(s1.transform, "สภาพอุปกรณ์", $"{st.Condition:F0}%", st.Condition > 40f ? BtnGreen : BtnRed);
            FarmUiFactory.CreateProgressBar(s1.transform, st.Condition / 100f, st.Condition > 40f ? FarmUiFactory.AccentGreen : BtnRed, 6f);
            AddLightKvRow(s1.transform, "เปิดใช้งาน", st.IsEnabled ? "เปิดอยู่" : "ปิดชั่วคราว", st.IsEnabled ? BtnGreen : TextDarkMuted);
            FarmUiFactory.CreateText(s1.transform, st.StatusNote, 12, FontStyle.Normal, TextDarkMuted);

            var r1 = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons!, "StAct1", 8f, 36f);
            if (st.Kind == StationKind.CropStation || st.Kind == StationKind.OrchardStation)
            {
                var validCrops = _coordinator!.Config.Crops.Where(c => st.Kind == StationKind.OrchardStation ? c.IsPerennial : !c.IsPerennial).ToList();
                var s2 = CreateWhiteSection(_leftScrollContent!, "พืชที่ปลูก");
                AddLightKvRow(s2.transform, "ชนิดพืช", string.IsNullOrEmpty(st.SelectedCropId) ? "ยังไม่เลือก" : st.SelectedCropId, TextDark);
                AddLightKvRow(s2.transform, "ระดับคุณภาพ", st.CurrentQuality.ToString(), BtnGreen);

                FarmUiFactory.CreateButton(r1.transform, "เปลี่ยนชนิดพืช", BtnBlue, () =>
                {
                    if (validCrops.Count == 0) return;
                    int idx = validCrops.FindIndex(c => string.Equals(c.Id, st.SelectedCropId, StringComparison.OrdinalIgnoreCase));
                    var next = validCrops[(idx + 1) % validCrops.Count];
                    _coordinator.Crops.ConfigureStationCrop(st, next.Id, out var err);
                    ShowBanner(string.IsNullOrEmpty(err) ? $"ตั้งค่าปลูก {next.DisplayName} เรียบร้อย" : err, !string.IsNullOrEmpty(err));
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 12, radius: 7);
            }
            else if (st.Kind == StationKind.LivestockPen)
            {
                var s2 = CreateWhiteSection(_leftScrollContent!, "สัตว์ในคอก");
                AddLightKvRow(s2.transform, "จำนวน", $"{st.AnimalCount}x {(string.IsNullOrEmpty(st.AnimalTypeId) ? "ว่าง" : st.AnimalTypeId)}", TextDark);
                AddLightKvRow(s2.transform, "สุขภาพ / ความสะอาด", $"{st.AnimalHealth:F0}% / {st.PenCleanliness:F0}%", BtnGreen);

                var compatAnimals = _coordinator!.Config.Animals.Where(a => a.SupportedPenIds.Contains(st.EquipmentId, StringComparer.OrdinalIgnoreCase)).Take(2).ToList();
                foreach (var animal in compatAnimals)
                {
                    FarmUiFactory.CreateButton(r1.transform, $"+1 {animal.DisplayName} (${animal.PurchaseCost:N0})", BtnGreen, () =>
                    {
                        bool ok = _coordinator.Livestock.TryPurchaseAnimals(farm, st, animal.Id, 1, _coordinator.Economy, TimeHelper.CurrentDay, out var err);
                        ShowBanner(ok ? $"ซื้อ {animal.DisplayName} 1 ตัวเข้าคอกแล้ว" : err, !ok);
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 11, radius: 7);
                }
            }
            else if (st.Kind == StationKind.ProcessingMachine)
            {
                var validRecipes = _coordinator!.Config.Recipes.Where(r => string.Equals(r.MachineId, st.EquipmentId, StringComparison.OrdinalIgnoreCase)).ToList();
                var s2 = CreateWhiteSection(_leftScrollContent!, "สูตรการแปรรูป");
                AddLightKvRow(s2.transform, "สูตรปัจจุบัน", string.IsNullOrEmpty(st.SelectedRecipeId) ? "ยังไม่เลือก" : st.SelectedRecipeId, TextDark);

                FarmUiFactory.CreateButton(r1.transform, "เปลี่ยนสูตรผลิต", BtnBlue, () =>
                {
                    if (validRecipes.Count == 0) return;
                    int idx = validRecipes.FindIndex(r => string.Equals(r.Id, st.SelectedRecipeId, StringComparison.OrdinalIgnoreCase));
                    var next = validRecipes[(idx + 1) % validRecipes.Count];
                    _coordinator.Processing.ConfigureMachineRecipe(st, next.Id, out var err);
                    ShowBanner(string.IsNullOrEmpty(err) ? $"ตั้งค่าสูตร {next.DisplayName} เรียบร้อย" : err, !string.IsNullOrEmpty(err));
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 12, radius: 7);
            }

            if (st.ActiveIssue != BiosecurityIssueType.None)
            {
                FarmUiFactory.CreateButton(r1.transform, "พ่นยากำจัดศัตรูพืช", BtnRed, () =>
                {
                    bool ok = _coordinator!.Biosecurity.TryTreatStationIssue(farm, st, _coordinator.World, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 12, radius: 7);
            }

            var r2 = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons!, "StAct2", 8f, 36f);
            FarmUiFactory.CreateButton(r2.transform, st.IsEnabled ? "ปิดเครื่อง" : "เปิดเครื่อง", BtnOrange, () =>
            {
                st.IsEnabled = !st.IsEnabled;
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 12, radius: 7);

            FarmUiFactory.CreateButton(r2.transform, "ซ่อมบำรุง", BtnBlue, () =>
            {
                bool ok = _coordinator!.TryRepairStation(farm, st, TimeHelper.CurrentDay, out var msg);
                ShowBanner(msg, !ok);
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 12, radius: 7);

            FarmUiFactory.CreateButton(r2.transform, "ปิด", BtnOrange, () =>
            {
                _selectedStationId = null;
                RefreshView();
            }, preferredWidth: 74f, preferredHeight: 36f, fontSize: 12, radius: 7);
        }

        private static GameObject CreateWhiteSection(Transform parent, string title)
        {
            var box = FarmUiFactory.CreateRoundedPanel("Sec_" + title, parent, BgLeftSection, null, radius: 8);
            var le = box.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f; le.flexibleHeight = 0f;
            var vlg = box.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 10, 10); vlg.spacing = 6f;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            FarmUiFactory.CreateText(box.transform, title, 12, FontStyle.Bold, TextDarkMuted);
            var div = FarmUiFactory.CreatePanel("Div", box.transform, DividerLight);
            var dle = div.AddComponent<LayoutElement>();
            dle.preferredHeight = 1f; dle.minHeight = 1f; dle.flexibleHeight = 0f;
            return box;
        }

        private static void AddLightKvRow(Transform parent, string label, string value, Color valueColor)
        {
            var row = FarmUiFactory.CreateHorizontalRow(parent, "LKV_" + label, 6f, 20f);
            FarmUiFactory.CreateText(row.transform, label, 12, FontStyle.Normal, TextDarkMuted, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 20f);
            var vt = FarmUiFactory.CreateText(row.transform, value, 12, FontStyle.Bold, valueColor, TextAnchor.MiddleRight, preferredHeight: 20f);
            vt.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // ---------------- RIGHT FOLDER TABS & TABLES ----------------
        private void RenderFolderTabs()
        {
            ClearChildren(_tabStripContainer);
            if (_tabStripContainer == null) return;

            AddFolderTab("ภาพรวม", FarmDashboardTab.Overview, 100f);
            AddFolderTab("พืชและสวน", FarmDashboardTab.Crops, 112f);
            AddFolderTab("ปศุสัตว์", FarmDashboardTab.Livestock, 96f);
            AddFolderTab("แปรรูป", FarmDashboardTab.Processing, 96f);
            AddFolderTab("ชีวภาพ", FarmDashboardTab.Biosecurity, 96f);
            AddFolderTab("พนักงาน/คลัง", FarmDashboardTab.StaffAndStock, 122f);
            AddFolderTab("ตลาด/คู่แข่ง", FarmDashboardTab.MarketAndRivals, 122f);
        }

        private void AddFolderTab(string label, FarmDashboardTab tab, float width)
        {
            bool active = _activeTab == tab;
            FarmUiFactory.CreateButton(
                _tabStripContainer!,
                label,
                active ? BgTabActive : BgTabInactive,
                () => { _activeTab = tab; _selectedStationId = null; _bannerMessage = string.Empty; RefreshView(); },
                preferredWidth: width,
                preferredHeight: 40f,
                fontSize: 13,
                textColor: active ? TextDark : new Color(0.28f, 0.32f, 0.36f),
                radius: 4);
        }

        private void AddHeaderCol(string title, float width, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = FarmUiFactory.CreateText(_tableHeaderContainer!, title, 13, FontStyle.Bold, TextDark, align, preferredHeight: 36f);
            var le = t.GetComponent<LayoutElement>();
            if (width > 0f) { le.preferredWidth = width; le.minWidth = width; le.flexibleWidth = 0f; }
            else { le.flexibleWidth = 1f; }
        }

        private GameObject CreateTableRow(string name, bool selected, int idx, Action? onClick = null)
        {
            Color bg = selected ? BgRowSelected : ((idx % 2 == 0) ? BgRowEven : BgRowOdd);
            var row = FarmUiFactory.CreateRoundedPanel(name, _tableContentContainer!, bg, null, radius: 6);
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 46f; le.minHeight = 46f; le.flexibleHeight = 0f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 0, 0); hlg.spacing = 8f;
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            if (onClick != null)
            {
                var btn = row.AddComponent<Button>();
                btn.targetGraphic = row.GetComponent<Image>();
                btn.onClick.AddListener(() => onClick());
            }
            return row;
        }

        private static void AddRowCell(Transform row, string text, float width, Color color, FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = FarmUiFactory.CreateText(row, text, 13, style, color, align, preferredHeight: 36f);
            var le = t.GetComponent<LayoutElement>();
            if (width > 0f) { le.preferredWidth = width; le.minWidth = width; le.flexibleWidth = 0f; }
            else { le.flexibleWidth = 1f; }
        }

        private void RenderEmptyMessage(string msg)
        {
            var row = FarmUiFactory.CreatePanel("EmptyMsg", _tableContentContainer!, new Color(0f, 0f, 0f, 0f));
            row.AddComponent<LayoutElement>().preferredHeight = 48f;
            FarmUiFactory.CreateText(row.transform, msg, 14, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
        }

        private void RenderOverviewTable(System.Collections.Generic.List<FarmFacilityData> farms)
        {
            AddHeaderCol("ธุรกิจฟาร์ม", 260f);
            AddHeaderCol("ประเภท", 170f);
            AddHeaderCol("ย่าน", 140f);
            AddHeaderCol("อุปกรณ์ / พนักงาน", 140f, TextAnchor.MiddleCenter);
            AddHeaderCol("ผลผลิตวันนี้", 130f, TextAnchor.MiddleRight);
            AddHeaderCol("สถานะ", -1f, TextAnchor.MiddleRight);

            if (farms.Count == 0)
            {
                RenderEmptyMessage("คุณยังไม่มีธุรกิจฟาร์มที่เปิดดำเนินการ — เช่าโกดังแล้วเปิดกิจการฟาร์มเพื่อเริ่มต้น");
                return;
            }

            for (int i = 0; i < farms.Count; i++)
            {
                int idx = i;
                var f = farms[i];
                bool sel = idx == _selectedFarmIndex;
                Color txt = sel ? TextDark : Color.white;
                var row = CreateTableRow("Farm_" + i, sel, i, () => { _selectedFarmIndex = idx; _selectedStationId = null; RefreshView(); });
                AddRowCell(row.transform, f.BusinessName, 260f, txt, FontStyle.Bold);
                AddRowCell(row.transform, f.Kind.ToString(), 170f, sel ? TextDarkMuted : new Color(0.84f, 0.88f, 0.92f));
                AddRowCell(row.transform, string.IsNullOrEmpty(f.Neighborhood) ? "-" : f.Neighborhood, 140f, txt);
                AddRowCell(row.transform, $"{f.Stations.Count} / {f.AssignedStaffCount}", 140f, txt, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"${f.TodayKpi.EstimatedOutputValue:N0}", 130f, sel ? BtnGreen : FarmUiFactory.TextSuccess, FontStyle.Bold, TextAnchor.MiddleRight);
                AddRowCell(row.transform, f.IsTemporarilyClosed ? "ปิดชั่วคราว" : "เปิดดำเนินการ", -1f, sel ? TextDark : FarmUiFactory.TextSuccess, FontStyle.Bold, TextAnchor.MiddleRight);
            }
        }

        private void RenderCropsTable(FarmFacilityData? farm)
        {
            AddHeaderCol("สถานีปลูก", 210f);
            AddHeaderCol("ชนิดพืช", 140f);
            AddHeaderCol("คุณภาพ", 100f, TextAnchor.MiddleCenter);
            AddHeaderCol("สภาพ", 85f, TextAnchor.MiddleCenter);
            AddHeaderCol("สถานะการทำงาน", -1f);

            var list = farm?.Stations.Where(s => s.Kind == StationKind.CropStation || s.Kind == StationKind.OrchardStation).ToList();
            if (list == null || list.Count == 0) { RenderEmptyMessage("ยังไม่มีชั้นปลูกไฮโดรโปนิกส์หรือกระบะสวนผลไม้วางในฟาร์มนี้"); return; }

            for (int i = 0; i < list.Count; i++)
            {
                var st = list[i];
                bool sel = _selectedStationId == st.InstanceId;
                Color txt = sel ? TextDark : Color.white;
                string id = st.InstanceId;
                var row = CreateTableRow("Crop_" + id, sel, i, () => { _selectedStationId = id; RefreshView(); });
                AddRowCell(row.transform, st.EquipmentId, 210f, txt, FontStyle.Bold);
                AddRowCell(row.transform, string.IsNullOrEmpty(st.SelectedCropId) ? "-" : st.SelectedCropId, 140f, txt);
                AddRowCell(row.transform, st.CurrentQuality.ToString(), 100f, sel ? BtnGreen : FarmUiFactory.TextSuccess, FontStyle.Bold, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"{st.Condition:F0}%", 85f, txt, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, st.StatusNote, -1f, sel ? TextDarkMuted : new Color(0.84f, 0.88f, 0.92f));
            }
        }

        private void RenderLivestockTable(FarmFacilityData? farm)
        {
            AddHeaderCol("คอกสัตว์", 200f);
            AddHeaderCol("สัตว์ในคอก", 160f);
            AddHeaderCol("สุขภาพ", 95f, TextAnchor.MiddleCenter);
            AddHeaderCol("ความสะอาด", 95f, TextAnchor.MiddleCenter);
            AddHeaderCol("สถานะ", -1f);

            var list = farm?.Stations.Where(s => s.Kind == StationKind.LivestockPen).ToList();
            if (list == null || list.Count == 0) { RenderEmptyMessage("ยังไม่มีคอกสัตว์วางในฟาร์มนี้"); return; }

            for (int i = 0; i < list.Count; i++)
            {
                var st = list[i];
                bool sel = _selectedStationId == st.InstanceId;
                Color txt = sel ? TextDark : Color.white;
                string id = st.InstanceId;
                var row = CreateTableRow("Pen_" + id, sel, i, () => { _selectedStationId = id; RefreshView(); });
                AddRowCell(row.transform, st.EquipmentId, 200f, txt, FontStyle.Bold);
                AddRowCell(row.transform, $"{st.AnimalCount}x {(string.IsNullOrEmpty(st.AnimalTypeId) ? "ว่าง" : st.AnimalTypeId)}", 160f, txt);
                AddRowCell(row.transform, $"{st.AnimalHealth:F0}%", 95f, sel ? BtnGreen : FarmUiFactory.TextSuccess, FontStyle.Bold, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"{st.PenCleanliness:F0}%", 95f, txt, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, st.StatusNote, -1f, sel ? TextDarkMuted : new Color(0.84f, 0.88f, 0.92f));
            }
        }

        private void RenderProcessingTable(FarmFacilityData? farm)
        {
            AddHeaderCol("เครื่องจักรแปรรูป", 220f);
            AddHeaderCol("สูตรผลิต", 170f);
            AddHeaderCol("สภาพ", 85f, TextAnchor.MiddleCenter);
            AddHeaderCol("สถานะการผลิต", -1f);

            var list = farm?.Stations.Where(s => s.Kind == StationKind.ProcessingMachine).ToList();
            if (list == null || list.Count == 0) { RenderEmptyMessage("ยังไม่มีเครื่องจักรแปรรูปหรือถังหมักปุ๋ยวางในฟาร์มนี้"); return; }

            for (int i = 0; i < list.Count; i++)
            {
                var st = list[i];
                bool sel = _selectedStationId == st.InstanceId;
                Color txt = sel ? TextDark : Color.white;
                string id = st.InstanceId;
                var row = CreateTableRow("Mach_" + id, sel, i, () => { _selectedStationId = id; RefreshView(); });
                AddRowCell(row.transform, st.EquipmentId, 220f, txt, FontStyle.Bold);
                AddRowCell(row.transform, string.IsNullOrEmpty(st.SelectedRecipeId) ? "-" : st.SelectedRecipeId, 170f, txt);
                AddRowCell(row.transform, $"{st.Condition:F0}%", 85f, txt, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, st.StatusNote, -1f, sel ? TextDarkMuted : new Color(0.84f, 0.88f, 0.92f));
            }
        }

        private void RenderBiosecurityTable(FarmFacilityData? farm)
        {
            AddHeaderCol("สถานีที่พบปัญหา", 220f);
            AddHeaderCol("ชนิดศัตรูพืช / โรค", 190f);
            AddHeaderCol("ความรุนแรง", 110f, TextAnchor.MiddleCenter);
            AddHeaderCol("การแก้ไข", -1f);

            var list = farm?.Stations.Where(s => s.ActiveIssue != BiosecurityIssueType.None).ToList();
            if (list == null || list.Count == 0) { RenderEmptyMessage("ไม่พบปัญหาโรคพืช แมลงศัตรูพืช หรือโรคสัตว์ในขณะนี้"); return; }

            for (int i = 0; i < list.Count; i++)
            {
                var st = list[i];
                bool sel = _selectedStationId == st.InstanceId;
                Color txt = sel ? TextDark : Color.white;
                string id = st.InstanceId;
                var row = CreateTableRow("Bio_" + id, sel, i, () => { _selectedStationId = id; RefreshView(); });
                AddRowCell(row.transform, st.EquipmentId, 220f, txt, FontStyle.Bold);
                AddRowCell(row.transform, st.ActiveIssue.ToString(), 190f, BtnRed, FontStyle.Bold);
                AddRowCell(row.transform, $"{st.IssueSeverity:F0}%", 110f, txt, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, "คลิกแถวแล้วกดพ่นยากำจัดศัตรูพืชทางซ้าย", -1f, sel ? TextDarkMuted : new Color(0.84f, 0.88f, 0.92f));
            }
        }

        private void RenderStaffAndStockTable(FarmFacilityData? farm)
        {
            AddHeaderCol("รายการ (พนักงาน / สินค้าคงคลังจริง)", 340f);
            AddHeaderCol("รายละเอียด / จำนวนคงเหลือ", -1f, TextAnchor.MiddleRight);

            if (farm == null) { RenderEmptyMessage("ยังไม่มีธุรกิจฟาร์ม"); return; }

            int idx = 0;
            var staff = _coordinator!.World.GetEmployeesAtAddress(farm.AddressKey);
            foreach (var e in staff)
            {
                var row = CreateTableRow("Emp_" + e.EmployeeId, false, idx++);
                AddRowCell(row.transform, $"[พนักงาน] {e.FullName} ({e.PrimarySkillName})", 340f, Color.white, FontStyle.Bold);
                AddRowCell(row.transform, $"${e.HourlyWage:F0}/ชม. • {e.AssignedWeeklyHours} ชม./สัปดาห์ • {(e.IsWorkingNow ? "เข้ากะอยู่" : "นอกกะ")}", -1f, e.IsWorkingNow ? FarmUiFactory.TextSuccess : new Color(0.84f, 0.88f, 0.92f), FontStyle.Normal, TextAnchor.MiddleRight);
            }

            var stockKeys = new[]
            {
                ("น้ำ (Water)", CropSimulationService.WaterItemId),
                ("สารละลายธาตุอาหาร", CropSimulationService.NutrientItemId),
                ("ปุ๋ยอินทรีย์", CropSimulationService.FertilizerItemId),
                ("อาหารไก่", "agrifarm:itemname_poultryfeed"),
                ("อาหารปศุสัตว์", "agrifarm:itemname_livestockfeed"),
                ("น้ำยากำจัดศัตรูพืช", PestAndDiseaseService.PestControlItemId),
                ("ขวดแก้วเปล่า", "agrifarm:itemname_emptybottle"),
                ("ผักสลัดสด", "ba:itemname_lettuce"),
                ("มะเขือเทศสด", "ba:itemname_tomato"),
                ("ไข่ไก่สด", "agrifarm:itemname_eggs"),
                ("นมสด / นมขวด", "ba:itemname_milk"),
                ("นมพาสเจอร์ไรซ์บรรจุขวด", "agrifarm:itemname_bottledmilk"),
                ("มูลสัตว์", "agrifarm:itemname_manure")
            };
            foreach (var (label, id) in stockKeys)
            {
                int qty = _coordinator.World.GetPhysicalItemStock(farm.AddressKey, id);
                var row = CreateTableRow("Stk_" + idx, false, idx++);
                AddRowCell(row.transform, $"[คลังจริง] {label}", 340f, Color.white);
                AddRowCell(row.transform, $"{qty} ชิ้น", -1f, qty > 0 ? FarmUiFactory.TextSuccess : new Color(0.75f, 0.80f, 0.85f), FontStyle.Bold, TextAnchor.MiddleRight);
            }
        }

        private void RenderMarketAndRivalsTable(FarmSaveData save)
        {
            _coordinator!.Competitors.EnsureInitialized(save, TimeHelper.CurrentDay);
            AddHeaderCol("บริษัทคู่แข่ง [Simulated] / สินค้าตลาด", 300f);
            AddHeaderCol("ราคาตลาด", 120f, TextAnchor.MiddleRight);
            AddHeaderCol("ส่วนแบ่งตลาด", 130f, TextAnchor.MiddleCenter);
            AddHeaderCol("สถานะ / ข้อมูลตลาด", -1f, TextAnchor.MiddleRight);

            int idx = 0;
            foreach (var c in save.Competitors)
            {
                var row = CreateTableRow("Comp_" + c.CompanyId, false, idx++);
                AddRowCell(row.transform, $"[Simulated] {c.CompanyName} ({c.PrimaryProductName})", 300f, Color.white, FontStyle.Bold);
                AddRowCell(row.transform, $"${c.SellingPrice:F2}", 120f, FarmUiFactory.TextGold, FontStyle.Bold, TextAnchor.MiddleRight);
                AddRowCell(row.transform, $"{c.MarketSharePct:F1}%", 130f, FarmUiFactory.AccentCyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"{c.ProductQuality} • {c.LifecycleStatus} (Cap {c.DailyProductionCapacity}/วัน)", -1f, c.LifecycleStatus == CompetitorLifecycleStatus.Closed ? BtnRed : new Color(0.84f, 0.88f, 0.92f), FontStyle.Normal, TextAnchor.MiddleRight);
            }
        }
    }
}
