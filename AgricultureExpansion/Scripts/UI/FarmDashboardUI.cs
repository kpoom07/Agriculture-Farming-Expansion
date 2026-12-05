#nullable enable
using System;
using System.Linq;
using AgricultureExpansion.Biosecurity;
using AgricultureExpansion.Core;
using AgricultureExpansion.Farming;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using Localizor;
using Localizor.LanguageChangeEvent;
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
        MarketAndRivals = 6,
        University = 7
    }

    /// <summary>
    /// BizMan / AdvancedRDLab-style 2-column Dark-Navy Farm Manager App integrated directly into
    /// Big Ambitions' SmartphoneUI (BizPhone) with native app icon, alert badge, and F9 hotkey.
    /// Strictly enforces Physical Factory Farming: zero instant-produce or free-money buttons.
    /// </summary>
    public sealed class FarmDashboardUI : MonoBehaviour
    {
        private FarmSimulationCoordinator? _coordinator;
        private FarmSaveManager? _saveManager;

        private Canvas? _appCanvas;
        private FullMenu? _hostFullMenu;
        private bool _mountedInFullMenu;
        private GameObject? _backdropRoot;
        private RectTransform? _windowRect;
        private RectTransform? _topPillsContainer;
        private RectTransform? _sidebarListContainer;
        private RectTransform? _sidebarFooterContainer;
        private RectTransform? _farmHeaderContainer;
        private RectTransform? _navContainer;
        private RectTransform? _contentContainer;

        private TMP_Text? _titleText;
        private TMP_Text? _bannerText;
        private Image? _bannerBg;
        private GameObject? _bannerGo;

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
        private int _selectedDeptIndex;
        private bool _isOpen;
        private string _bannerMessage = string.Empty;
        private bool _bannerIsError;

        public bool IsOpen => _isOpen;

        public static FarmDashboardUI Create(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            var go = new GameObject("AgricultureExpansion_PhoneAppRoot");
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

            BuildBizManShell();
            SetWindowVisible(false);
            RefreshView();
        }

        private void OnDestroy()
        {
            LocalizorManager.OnLanguageChanged -= HandleLanguageChanged;
            if (_phoneAppButtonGo != null)
            {
                Destroy(_phoneAppButtonGo);
                _phoneAppButtonGo = null;
                _phoneAppButton = null;
            }
            if (_fullMenuButtonGo != null)
            {
                Destroy(_fullMenuButtonGo);
                _fullMenuButtonGo = null;
                _fullMenuAppButton = null;
            }
            if (_mountedInFullMenu && _backdropRoot != null)
            {
                Destroy(_backdropRoot);
                _backdropRoot = null;
            }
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
                    TryAttachSmartphoneAppButton();
                }

                if (_mountedInFullMenu && _isOpen && _hostFullMenu != null && _hostFullMenu.appsContainer != null)
                {
                    if (!FullMenu.IsOpen || (_backdropRoot != null && !_backdropRoot.activeSelf))
                    {
                        _isOpen = false;
                        try { _fullMenuAppButton?.HideSelectedIcon(); } catch { }
                    }
                    else
                    {
                        for (int i = 0; i < _hostFullMenu.appsContainer.childCount; i++)
                        {
                            var ch = _hostFullMenu.appsContainer.GetChild(i).gameObject;
                            if (ch != _backdropRoot && ch.activeSelf)
                            {
                                _backdropRoot?.SetActive(false);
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

        private void TryAttachSmartphoneAppButton()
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

            if (!_mountedInFullMenu && _backdropRoot != null)
            {
                TryMountInsideNativeFullMenu();
            }
        }

        private void TryMountInsideNativeFullMenu()
        {
            try
            {
                var fullMenu = UnityEngine.Object.FindObjectOfType<FullMenu>(true);
                if (fullMenu == null || fullMenu.appsContainer == null || _backdropRoot == null)
                    return;

                _hostFullMenu = fullMenu;
                _backdropRoot.transform.SetParent(fullMenu.appsContainer, false);
                FarmUiFactory.StretchFull(_backdropRoot.GetComponent<RectTransform>());

                // Transparent backdrop so Big Ambitions' native glass blur & top bar show cleanly
                var bg = _backdropRoot.GetComponent<Image>();
                if (bg != null) bg.color = new Color(0f, 0f, 0f, 0f);

                if (_windowRect != null)
                {
                    _windowRect.anchorMin = Vector2.zero;
                    _windowRect.anchorMax = Vector2.one;
                    _windowRect.offsetMin = new Vector2(28f, 16f);
                    _windowRect.offsetMax = new Vector2(-28f, -12f);
                }

                if (_appCanvas != null) _appCanvas.enabled = false;
                _backdropRoot.SetActive(false);
                _mountedInFullMenu = true;
                ModLogger.Info("Mounted FarmDashboardUI natively inside FullMenu.appsContainer!");
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Could not mount FarmDashboardUI inside FullMenu: {ex.Message}");
            }
        }

        private void UpdatePhoneBadge()
        {
            if (_phoneAppButton == null || _saveManager == null)
                return;

            try
            {
                int alertCount = _saveManager.CurrentData.Farms.Sum(f => f.Alerts.Count);
                _phoneAppButton.UpdateBadgeCount(alertCount);
            }
            catch { }
        }

        public void ToggleWindow() => SetWindowVisible(!_isOpen);

        public void SetWindowVisible(bool visible)
        {
            _isOpen = visible;

            if (_mountedInFullMenu && _hostFullMenu != null && _hostFullMenu.appsContainer != null && _backdropRoot != null)
            {
                if (visible)
                {
                    try
                    {
                        if (!FullMenu.IsOpen)
                            _hostFullMenu.Toggle(true);

                        for (int i = 0; i < _hostFullMenu.appsContainer.childCount; i++)
                        {
                            var ch = _hostFullMenu.appsContainer.GetChild(i).gameObject;
                            if (ch != _backdropRoot && ch.activeSelf)
                                ch.SetActive(false);
                        }

                        _backdropRoot.SetActive(true);

                        if (_hostFullMenu.appNameLabel != null)
                        {
                            var tmp = _hostFullMenu.appNameLabel.GetComponent<TMP_Text>();
                            if (tmp != null) tmp.text = ModLoc.Get("agrifarm.ui.title");
                        }

                        var allFmBtns = _hostFullMenu.GetComponentsInChildren<FullMenuAppButton>(false);
                        for (int i = 0; i < allFmBtns.Length; i++)
                            allFmBtns[i]?.HideSelectedIcon();
                        _fullMenuAppButton?.ShowSelectedIcon();
                    }
                    catch { }
                }
                else
                {
                    _backdropRoot.SetActive(false);
                    try { _fullMenuAppButton?.HideSelectedIcon(); } catch { }
                }
            }
            else
            {
                if (_appCanvas != null && _appCanvas.enabled != visible)
                    _appCanvas.enabled = visible;
                if (_backdropRoot != null)
                    _backdropRoot.SetActive(visible);
            }

            if (visible && _coordinator != null && _saveManager != null)
            {
                _coordinator.SyncWithNativeWorld(_saveManager.CurrentData, TimeHelper.CurrentDay);
                RefreshView();
            }
        }

        public void OpenToTab(FarmDashboardTab tab)
        {
            _activeTab = tab;
            _bannerMessage = string.Empty;
            SetWindowVisible(true);
            RefreshView();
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
            _bannerBg.color = _bannerIsError ? FarmUiFactory.AccentRed : FarmUiFactory.AccentGreenDark;
        }

        // ---------------- BUILD MODERN DARK-NAVY 2-COLUMN BIZMAN SHELL ----------------
        private void BuildBizManShell()
        {
            _appCanvas = gameObject.AddComponent<Canvas>();
            _appCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _appCanvas.sortingOrder = 505;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            _backdropRoot = FarmUiFactory.CreatePanel("AgriFarm_Backdrop", transform, FarmUiFactory.BgBackdrop);
            FarmUiFactory.StretchFull(_backdropRoot.GetComponent<RectTransform>());

            // Main Rounded Dark-Navy Window (1240 x 770) — exact match to AdvancedRDLab
            var winGo = FarmUiFactory.CreateRoundedPanel("AgriFarm_BizManWindow", _backdropRoot.transform, FarmUiFactory.BgWindow, FarmUiFactory.BorderSubtle, radius: 14);
            var winRect = winGo.GetComponent<RectTransform>();
            winRect.anchorMin = new Vector2(0.5f, 0.5f);
            winRect.anchorMax = new Vector2(0.5f, 0.5f);
            winRect.pivot = new Vector2(0.5f, 0.5f);
            winRect.anchoredPosition = Vector2.zero;
            winRect.sizeDelta = new Vector2(1240f, 770f);
            _windowRect = winRect;

            var winVlg = winGo.AddComponent<VerticalLayoutGroup>();
            winVlg.padding = new RectOffset(0, 0, 0, 0);
            winVlg.spacing = 0f;
            winVlg.childControlWidth = true;
            winVlg.childControlHeight = true;
            winVlg.childForceExpandWidth = true;
            winVlg.childForceExpandHeight = false;

            // 1. Top App Bar (58px)
            var topBar = FarmUiFactory.CreatePanel("TopBar", winGo.transform, FarmUiFactory.BgTopBar);
            var topLe = topBar.AddComponent<LayoutElement>();
            topLe.preferredHeight = 58f;
            topLe.minHeight = 58f;
            topLe.flexibleHeight = 0f;
            var topHlg = topBar.AddComponent<HorizontalLayoutGroup>();
            topHlg.padding = new RectOffset(22, 18, 0, 0);
            topHlg.spacing = 10f;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = false;
            topHlg.childAlignment = TextAnchor.MiddleLeft;

            FarmUiFactory.CreateIcon(topBar.transform, FarmIconGenerator.GetOrCreateFarmSprite(), Color.white, 28f);
            _titleText = FarmUiFactory.CreateText(topBar.transform, ModLoc.Get("agrifarm.ui.title"), 20, FontStyle.Bold, FarmUiFactory.TextPrimary, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 34f);

            var pillsGo = FarmUiFactory.CreateHorizontalRow(topBar.transform, "TopPills", spacing: 8f, preferredHeight: 30f);
            pillsGo.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            pillsGo.GetComponent<LayoutElement>().flexibleWidth = 0f;
            _topPillsContainer = pillsGo.GetComponent<RectTransform>();

            FarmUiFactory.CreateButton(topBar.transform, "✕", FarmUiFactory.AccentRed, () => SetWindowVisible(false), preferredWidth: 36f, preferredHeight: 34f, fontSize: 15, radius: 9);

            FarmUiFactory.CreateDivider(winGo.transform, 1f);

            // 2. Main 2-Column Split Body
            var bodyGo = new GameObject("SplitBody");
            bodyGo.transform.SetParent(winGo.transform, false);
            var bodyLe = bodyGo.AddComponent<LayoutElement>();
            bodyLe.flexibleWidth = 1f;
            bodyLe.flexibleHeight = 1f;
            var bodyHlg = bodyGo.AddComponent<HorizontalLayoutGroup>();
            bodyHlg.spacing = 0f;
            bodyHlg.childControlWidth = true;
            bodyHlg.childControlHeight = true;
            bodyHlg.childForceExpandWidth = false;
            bodyHlg.childForceExpandHeight = true;

            // LEFT SIDEBAR (276px)
            var sidebar = FarmUiFactory.CreatePanel("LeftSidebar", bodyGo.transform, FarmUiFactory.BgSidebar);
            var sideLe = sidebar.AddComponent<LayoutElement>();
            sideLe.preferredWidth = 276f;
            sideLe.minWidth = 276f;
            sideLe.flexibleWidth = 0f;
            sideLe.flexibleHeight = 1f;
            var sideVlg = sidebar.AddComponent<VerticalLayoutGroup>();
            sideVlg.padding = new RectOffset(16, 16, 18, 16);
            sideVlg.spacing = 12f;
            sideVlg.childControlWidth = true;
            sideVlg.childControlHeight = true;
            sideVlg.childForceExpandWidth = true;
            sideVlg.childForceExpandHeight = false;

            var sideHeader = FarmUiFactory.CreateHorizontalRow(sidebar.transform, "SidebarHeader", 8f, 34f);
            FarmUiFactory.CreateText(sideHeader.transform, "My Farms", 15, FontStyle.Bold, FarmUiFactory.TextSuccess, flexibleWidth: 1f, preferredHeight: 28f);
            FarmUiFactory.CreateButton(sideHeader.transform, "↻", FarmUiFactory.BgPillDark, () =>
            {
                if (_coordinator != null && _saveManager != null)
                {
                    _coordinator.SyncWithNativeWorld(_saveManager.CurrentData, TimeHelper.CurrentDay);
                    RefreshView();
                }
            }, preferredWidth: 34f, preferredHeight: 32f, fontSize: 15, textColor: FarmUiFactory.TextMuted, borderColor: FarmUiFactory.BorderLight, radius: 8);

            var (_, sideListContent) = FarmUiFactory.CreateScrollView(sidebar.transform, padding: 0);
            _sidebarListContainer = sideListContent;

            var sideFooter = FarmUiFactory.CreateRoundedPanel("SidebarFooter", sidebar.transform, FarmUiFactory.BgNav, FarmUiFactory.BorderSubtle, radius: 11);
            var footLe = sideFooter.AddComponent<LayoutElement>();
            footLe.flexibleWidth = 1f;
            footLe.flexibleHeight = 0f;
            var footVlg = sideFooter.AddComponent<VerticalLayoutGroup>();
            footVlg.padding = new RectOffset(14, 14, 12, 12);
            footVlg.spacing = 6f;
            footVlg.childControlWidth = true;
            footVlg.childControlHeight = true;
            footVlg.childForceExpandWidth = true;
            footVlg.childForceExpandHeight = false;
            _sidebarFooterContainer = sideFooter.GetComponent<RectTransform>();

            var vDiv = FarmUiFactory.CreatePanel("VDivider", bodyGo.transform, FarmUiFactory.DividerColor);
            var vDivLe = vDiv.AddComponent<LayoutElement>();
            vDivLe.preferredWidth = 1f;
            vDivLe.minWidth = 1f;
            vDivLe.flexibleWidth = 0f;

            // RIGHT WORKSPACE
            var rightPane = new GameObject("RightWorkspace");
            rightPane.transform.SetParent(bodyGo.transform, false);
            var rightLe = rightPane.AddComponent<LayoutElement>();
            rightLe.flexibleWidth = 1f;
            rightLe.flexibleHeight = 1f;
            var rightVlg = rightPane.AddComponent<VerticalLayoutGroup>();
            rightVlg.padding = new RectOffset(24, 24, 20, 14);
            rightVlg.spacing = 12f;
            rightVlg.childControlWidth = true;
            rightVlg.childControlHeight = true;
            rightVlg.childForceExpandWidth = true;
            rightVlg.childForceExpandHeight = false;

            var farmHeaderGo = new GameObject("FarmHeaderBlock");
            farmHeaderGo.transform.SetParent(rightPane.transform, false);
            var fhLe = farmHeaderGo.AddComponent<LayoutElement>();
            fhLe.flexibleWidth = 1f;
            fhLe.flexibleHeight = 0f;
            var fhVlg = farmHeaderGo.AddComponent<VerticalLayoutGroup>();
            fhVlg.spacing = 8f;
            fhVlg.childControlWidth = true;
            fhVlg.childControlHeight = true;
            fhVlg.childForceExpandWidth = true;
            fhVlg.childForceExpandHeight = false;
            _farmHeaderContainer = farmHeaderGo.GetComponent<RectTransform>();

            // Segmented Pill Nav Tab Bar (strictly 44px height)
            var navWrapper = FarmUiFactory.CreateHorizontalRow(rightPane.transform, "NavWrapper", 0f, 44f);
            var navPillBox = FarmUiFactory.CreateRoundedPanel("SegmentedNavPill", navWrapper.transform, FarmUiFactory.BgNav, FarmUiFactory.BorderSubtle, radius: 11);
            var navHlg = navPillBox.AddComponent<HorizontalLayoutGroup>();
            navHlg.padding = new RectOffset(5, 5, 4, 4);
            navHlg.spacing = 4f;
            navHlg.childControlWidth = true;
            navHlg.childControlHeight = true;
            navHlg.childForceExpandWidth = false;
            navHlg.childForceExpandHeight = false;
            navHlg.childAlignment = TextAnchor.MiddleLeft;
            var navBoxLe = navPillBox.AddComponent<LayoutElement>();
            navBoxLe.preferredHeight = 44f;
            navBoxLe.minHeight = 44f;
            navBoxLe.flexibleWidth = 0f;
            navBoxLe.flexibleHeight = 0f;
            _navContainer = navPillBox.GetComponent<RectTransform>();

            // Feedback Banner
            _bannerGo = FarmUiFactory.CreateRoundedPanel("Banner", rightPane.transform, FarmUiFactory.AccentGreenDark, FarmUiFactory.BorderGreen, radius: 8);
            var bannerLe = _bannerGo.AddComponent<LayoutElement>();
            bannerLe.preferredHeight = 32f;
            bannerLe.minHeight = 32f;
            bannerLe.flexibleHeight = 0f;
            _bannerBg = _bannerGo.GetComponent<Image>();
            _bannerText = FarmUiFactory.CreateText(_bannerGo.transform, "", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            FarmUiFactory.StretchFull(_bannerText.rectTransform);
            _bannerGo.SetActive(false);

            // Scrollable Content Area
            var (_, contentRect) = FarmUiFactory.CreateScrollView(rightPane.transform, padding: 2);
            _contentContainer = contentRect;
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
            if (!_isOpen || _coordinator == null || _saveManager == null)
                return;

            if (_titleText != null)
                _titleText.text = ModLoc.Get("agrifarm.ui.title");

            var save = _saveManager.CurrentData;
            var farms = save.Farms;
            var compat = _coordinator.World.GetCompatibilityInfo();

            // 1. Top Pills
            ClearChildren(_topPillsContainer);
            if (_topPillsContainer != null)
            {
                FarmUiFactory.CreatePill(_topPillsContainer, compat.IsRLODetected ? $"RLO v{compat.RLOVersion}" : "Vanilla Rules",
                    compat.IsRLODetected ? FarmUiFactory.BgPillGreen : FarmUiFactory.BgPillDark,
                    compat.IsRLODetected ? FarmUiFactory.BorderGreen : FarmUiFactory.BorderLight,
                    compat.IsRLODetected ? FarmUiFactory.TextSuccess : FarmUiFactory.TextSecondary);
                FarmUiFactory.CreatePill(_topPillsContainer, $"GPA {save.Education.CumulativeGpa:F2}", FarmUiFactory.BgPillDark, FarmUiFactory.BorderBlue, FarmUiFactory.AccentCyan);
                FarmUiFactory.CreatePill(_topPillsContainer, "Hotkey: F9", FarmUiFactory.BgPillDark, FarmUiFactory.BorderSubtle, FarmUiFactory.TextMuted);
            }

            // 2. Left Sidebar List & Footer
            ClearChildren(_sidebarListContainer);
            if (_sidebarListContainer != null)
            {
                if (farms.Count == 0)
                {
                    var emptyCard = FarmUiFactory.CreateCard(_sidebarListContainer, "NoFarmsCard", FarmUiFactory.BgCardDark, 12, 6);
                    FarmUiFactory.CreateText(emptyCard.transform, "No Farms Owned", 13, FontStyle.Bold, FarmUiFactory.TextWarn);
                    FarmUiFactory.CreateText(emptyCard.transform, "Rent a Warehouse & open any Farm business type in-game.", 11, FontStyle.Normal, FarmUiFactory.TextMuted);
                }
                else
                {
                    if (_selectedFarmIndex >= farms.Count) _selectedFarmIndex = 0;
                    for (int i = 0; i < farms.Count; i++)
                    {
                        int idx = i;
                        var f = farms[i];
                        bool selected = idx == _selectedFarmIndex;
                        var itemCard = FarmUiFactory.CreateCard(_sidebarListContainer, $"FarmItem_{i}",
                            selected ? FarmUiFactory.BgCardSelected : FarmUiFactory.BgCardDark,
                            padding: 12, spacing: 4,
                            border: selected ? FarmUiFactory.BorderGreen : FarmUiFactory.BorderSubtle, radius: 10);

                        var btn = itemCard.AddComponent<Button>();
                        btn.targetGraphic = itemCard.GetComponent<Image>();
                        btn.onClick.AddListener(() => { _selectedFarmIndex = idx; RefreshView(); });

                        FarmUiFactory.CreateText(itemCard.transform, f.BusinessName, 14, FontStyle.Bold, selected ? FarmUiFactory.TextSuccess : FarmUiFactory.TextPrimary);
                        FarmUiFactory.CreateText(itemCard.transform, $"{f.Kind} • {f.Stations.Count} stations • {f.AssignedStaffCount} staff", 11, FontStyle.Normal, FarmUiFactory.TextMuted);
                    }
                }
            }

            ClearChildren(_sidebarFooterContainer);
            if (_sidebarFooterContainer != null)
            {
                int totalAlerts = farms.Sum(f => f.Alerts.Count);
                FarmUiFactory.CreateKeyValueRow(_sidebarFooterContainer, "Total Farms", farms.Count.ToString(), FarmUiFactory.TextPrimary);
                FarmUiFactory.CreateKeyValueRow(_sidebarFooterContainer, "Active Alerts", totalAlerts.ToString(), totalAlerts > 0 ? FarmUiFactory.TextDanger : FarmUiFactory.TextSuccess);
                FarmUiFactory.CreateKeyValueRow(_sidebarFooterContainer, "Credits Earned", save.Education.TotalCreditsEarned.ToString(), FarmUiFactory.AccentCyan);
                FarmUiFactory.CreateKeyValueRow(_sidebarFooterContainer, "Degrees", $"{save.Education.EarnedDegreeIds.Count}/{_coordinator.Config.Degrees.Count}", FarmUiFactory.TextGold);
            }

            // 3. Segmented Nav Bar
            ClearChildren(_navContainer);
            if (_navContainer != null)
            {
                AddNavTab("Overview", FarmDashboardTab.Overview, 92f);
                AddNavTab("Crops", FarmDashboardTab.Crops, 74f);
                AddNavTab("Livestock", FarmDashboardTab.Livestock, 88f);
                AddNavTab("Processing", FarmDashboardTab.Processing, 96f);
                AddNavTab("Biosecurity", FarmDashboardTab.Biosecurity, 96f);
                AddNavTab("Staff/Stock", FarmDashboardTab.StaffAndStock, 94f);
                AddNavTab("Market/Rivals", FarmDashboardTab.MarketAndRivals, 112f);
                AddNavTab("University", FarmDashboardTab.University, 92f);
            }

            // 4. Right Header & Scroll Content
            ClearChildren(_farmHeaderContainer);
            ClearChildren(_contentContainer);
            UpdateBannerVisual();

            if (_activeTab == FarmDashboardTab.MarketAndRivals)
            {
                RenderMarketHeader();
                RenderMarketAndRivalsTab();
                return;
            }

            if (_activeTab == FarmDashboardTab.University)
            {
                RenderUniversityHeader();
                RenderUniversityTab();
                return;
            }

            if (farms.Count == 0)
            {
                RenderGettingStartedCard();
                return;
            }

            var farm = farms[_selectedFarmIndex];
            RenderFarmHeader(farm);

            switch (_activeTab)
            {
                case FarmDashboardTab.Overview: RenderOverview(farm); break;
                case FarmDashboardTab.Crops: RenderCropsTab(farm); break;
                case FarmDashboardTab.Livestock: RenderLivestockTab(farm); break;
                case FarmDashboardTab.Processing: RenderProcessingTab(farm); break;
                case FarmDashboardTab.Biosecurity: RenderBiosecurityTab(farm); break;
                case FarmDashboardTab.StaffAndStock: RenderStaffAndStockTab(farm); break;
            }
        }

        private void AddNavTab(string label, FarmDashboardTab tab, float width)
        {
            bool active = _activeTab == tab;
            FarmUiFactory.CreateButton(
                _navContainer!,
                label,
                active ? FarmUiFactory.AccentGreenDark : new Color(0f, 0f, 0f, 0f),
                () => { _activeTab = tab; _bannerMessage = string.Empty; RefreshView(); },
                preferredWidth: width,
                preferredHeight: 34f,
                fontSize: 12,
                textColor: active ? Color.white : FarmUiFactory.TextMuted,
                borderColor: active ? FarmUiFactory.BorderGreen : null,
                radius: 8);
        }

        private void RenderFarmHeader(FarmFacilityData farm)
        {
            var row = FarmUiFactory.CreateHorizontalRow(_farmHeaderContainer!, "FarmTitleRow", 10f, 34f);
            FarmUiFactory.CreateText(row.transform, farm.BusinessName, 22, FontStyle.Bold, FarmUiFactory.TextPrimary, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 32f);
            FarmUiFactory.CreatePill(row.transform, farm.Kind.ToString(), FarmUiFactory.BgPillGreen, FarmUiFactory.BorderGreen, FarmUiFactory.TextSuccess);
            FarmUiFactory.CreatePill(row.transform, $"Clean {farm.CleanlinessScore:F0}%", FarmUiFactory.BgPillDark, FarmUiFactory.BorderSubtle, FarmUiFactory.TextSecondary);
            FarmUiFactory.CreatePill(row.transform, $"Pest Risk {farm.PestRiskScore:F0}%",
                farm.PestRiskScore >= 50f ? FarmUiFactory.BgPillRed : FarmUiFactory.BgPillDark,
                farm.PestRiskScore >= 50f ? FarmUiFactory.BorderRed : FarmUiFactory.BorderSubtle,
                farm.PestRiskScore >= 50f ? FarmUiFactory.TextDanger : FarmUiFactory.TextSecondary);
        }

        private void RenderMarketHeader()
        {
            var row = FarmUiFactory.CreateHorizontalRow(_farmHeaderContainer!, "MarketTitleRow", 10f, 34f);
            FarmUiFactory.CreateText(row.transform, "Shared Agricultural Market & AI Competitors", 22, FontStyle.Bold, FarmUiFactory.TextPrimary, flexibleWidth: 1f, preferredHeight: 32f);
            FarmUiFactory.CreatePill(row.transform, "Background Simulated Economy", FarmUiFactory.BgPillAmber, FarmUiFactory.BorderAmber, FarmUiFactory.TextWarn);
        }

        private void RenderUniversityHeader()
        {
            var edu = _saveManager!.CurrentData.Education;
            var adapter = _coordinator!.EducationAdapter;
            var row = FarmUiFactory.CreateHorizontalRow(_farmHeaderContainer!, "UniTitleRow", 10f, 34f);
            FarmUiFactory.CreateText(row.transform, "Agricultural University & Academy", 22, FontStyle.Bold, FarmUiFactory.TextPrimary, flexibleWidth: 1f, preferredHeight: 32f);
            FarmUiFactory.CreatePill(row.transform, adapter.IsPlayerAtUniversityCampus ? "AT CAMPUS" : "Away from Campus",
                adapter.IsPlayerAtUniversityCampus ? FarmUiFactory.BgPillGreen : FarmUiFactory.BgPillDark,
                adapter.IsPlayerAtUniversityCampus ? FarmUiFactory.BorderGreen : FarmUiFactory.BorderSubtle,
                adapter.IsPlayerAtUniversityCampus ? FarmUiFactory.TextSuccess : FarmUiFactory.TextMuted);
            FarmUiFactory.CreatePill(row.transform, adapter.IsPlayerAtHomeComputer ? "AT HOME PC" : "No PC Nearby",
                adapter.IsPlayerAtHomeComputer ? FarmUiFactory.BgPillGreen : FarmUiFactory.BgPillDark,
                adapter.IsPlayerAtHomeComputer ? FarmUiFactory.BorderGreen : FarmUiFactory.BorderSubtle,
                adapter.IsPlayerAtHomeComputer ? FarmUiFactory.TextSuccess : FarmUiFactory.TextMuted);
            if (edu.OutstandingLoanBalance > 0f)
                FarmUiFactory.CreatePill(row.transform, $"Loan: ${edu.OutstandingLoanBalance:N0}", FarmUiFactory.BgPillAmber, FarmUiFactory.BorderAmber, FarmUiFactory.TextWarn);
        }

        private void RenderGettingStartedCard()
        {
            var card = FarmUiFactory.CreateCard(_contentContainer!, "GettingStartedCard", FarmUiFactory.BgCard, 20, 10, FarmUiFactory.BorderGreen);
            FarmUiFactory.CreateText(card.transform, "Welcome to Agriculture & Farming Expansion", 18, FontStyle.Bold, FarmUiFactory.TextSuccess);
            FarmUiFactory.CreateText(card.transform,
                "1. Rent a Warehouse building in the city.\n" +
                "2. Establish any Farm Business Type (Hydroponic Farm, Greenhouse, Orchard, Poultry, Dairy, Livestock, Processing Facility).\n" +
                "3. Call 'AgriFarm Supply Co.' in your Phone Contacts to order physical Hydroponic Racks, Pens, Processing Machines & Farm Storage Racks.\n" +
                "4. Place equipment inside your warehouse, hire farm workers at a Recruitment Agency, and stock Seeds/Water/Feed on storage racks.\n" +
                "5. You can already explore the 'Market/Rivals' and 'University' tabs above before opening your first farm!",
                13, FontStyle.Normal, FarmUiFactory.TextSecondary);
        }

        private void RenderOverview(FarmFacilityData farm)
        {
            var kpi = farm.TodayKpi;
            float dailyCosts = kpi.DailyUtilityCost + kpi.DailyMaintenanceCost + kpi.DailyAnimalUpkeepCost + kpi.DailyEmployeeWageEstimate;
            float estNet = kpi.EstimatedOutputValue - dailyCosts;

            var kpiRow = FarmUiFactory.CreateHorizontalRow(_contentContainer!, "KpiRow", 12f, 76f);
            FarmUiFactory.CreateKpiTile(kpiRow.transform, "EST. OUTPUT VALUE", $"${kpi.EstimatedOutputValue:N0}", FarmUiFactory.TextSuccess);
            FarmUiFactory.CreateKpiTile(kpiRow.transform, "EST. DAILY NET", $"${estNet:N0}", estNet >= 0 ? FarmUiFactory.TextSuccess : FarmUiFactory.TextDanger);
            FarmUiFactory.CreateKpiTile(kpiRow.transform, "HARVEST / PROCESSED", $"{kpi.TotalUnitsHarvested} / {kpi.TotalUnitsProcessed}", FarmUiFactory.AccentCyan);
            FarmUiFactory.CreateKpiTile(kpiRow.transform, "UTILIZATION", $"{kpi.EquipmentUtilizationPct:F0}%", FarmUiFactory.TextGold);

            var facCard = FarmUiFactory.CreateCard(_contentContainer!, "FacilitySummaryCard");
            FarmUiFactory.CreateText(facCard.transform, "Physical Facility & Environment", 15, FontStyle.Bold, FarmUiFactory.TextPrimary);
            FarmUiFactory.CreateKeyValueRow(facCard.transform, "Temperature / Humidity", $"{farm.TemperatureC:F1}°C  /  {farm.HumidityPct:F0}%", FarmUiFactory.TextSecondary);
            FarmUiFactory.CreateKeyValueRow(facCard.transform, "Storage Racks / Cold Storage", $"{farm.StorageRackCount} Racks  /  {farm.ColdStorageCount} Cold Units", FarmUiFactory.AccentCyan);
            FarmUiFactory.CreateKeyValueRow(facCard.transform, "Support Units", $"Water ({farm.WaterTankCount}) • Nutrient ({farm.NutrientTankCount}) • LED ({farm.LedGrowLightCount}) • Climate ({farm.ClimateControlCount}) • Vent ({farm.VentilationCount})", FarmUiFactory.TextSecondary);
            FarmUiFactory.CreateKeyValueRow(facCard.transform, "Daily Costs (Utilities / Maint / Animals / Native Staff)", $"${kpi.DailyUtilityCost:N0} / ${kpi.DailyMaintenanceCost:N0} / ${kpi.DailyAnimalUpkeepCost:N0} / ${kpi.DailyEmployeeWageEstimate:N0}", FarmUiFactory.TextWarn);

            var alertCard = FarmUiFactory.CreateCard(_contentContainer!, "AlertsCard", FarmUiFactory.BgCard, 16, 8, farm.Alerts.Count > 0 ? FarmUiFactory.BorderAmber : FarmUiFactory.BorderSubtle);
            FarmUiFactory.CreateText(alertCard.transform, $"Active Alerts ({farm.Alerts.Count})", 15, FontStyle.Bold, farm.Alerts.Count > 0 ? FarmUiFactory.TextWarn : FarmUiFactory.TextSuccess);
            if (farm.Alerts.Count == 0)
            {
                FarmUiFactory.CreateText(alertCard.transform, "All physical stations and biosecurity checks are operating normally.", 13, FontStyle.Normal, FarmUiFactory.TextMuted);
            }
            else
            {
                foreach (var a in farm.Alerts)
                    FarmUiFactory.CreateText(alertCard.transform, $"[{a.Severity}] {a.Message}", 13, FontStyle.Normal, a.Severity == FarmAlertSeverity.Critical ? FarmUiFactory.TextDanger : FarmUiFactory.TextWarn);
            }
        }

        private void RenderCropsTab(FarmFacilityData farm)
        {
            var cropStations = farm.Stations.Where(s => s.Kind == StationKind.CropStation || s.Kind == StationKind.OrchardStation).ToList();
            if (cropStations.Count == 0)
            {
                var empty = FarmUiFactory.CreateCard(_contentContainer!, "NoCropsCard");
                FarmUiFactory.CreateText(empty.transform, "No Crop or Orchard Stations Placed", 15, FontStyle.Bold, FarmUiFactory.TextWarn);
                FarmUiFactory.CreateText(empty.transform, "Order Hydroponic Grow Racks, Vertical Farming Towers, or Indoor Orchard Planters from AgriFarm Supply Co. and place them inside your warehouse.", 13, FontStyle.Normal, FarmUiFactory.TextMuted);
                return;
            }

            foreach (var st in cropStations)
            {
                var card = FarmUiFactory.CreateCard(_contentContainer!, "Crop_" + st.InstanceId, FarmUiFactory.BgCard, 14, 8);
                var validCrops = _coordinator!.Config.Crops.Where(c => st.Kind == StationKind.OrchardStation ? c.IsPerennial : !c.IsPerennial).ToList();

                var top = FarmUiFactory.CreateHorizontalRow(card.transform, "RowTop", 8f, 32f);
                FarmUiFactory.CreateText(top.transform, $"{st.EquipmentId} — Crop: {(string.IsNullOrEmpty(st.SelectedCropId) ? "None" : st.SelectedCropId)}", 14, FontStyle.Bold, FarmUiFactory.TextPrimary, flexibleWidth: 1f);
                FarmUiFactory.CreatePill(top.transform, st.CurrentQuality.ToString(), FarmUiFactory.BgPillGreen, FarmUiFactory.BorderGreen, FarmUiFactory.TextSuccess);
                FarmUiFactory.CreatePill(top.transform, $"Cond {st.Condition:F0}%", FarmUiFactory.BgPillDark, FarmUiFactory.BorderSubtle, FarmUiFactory.TextSecondary);

                FarmUiFactory.CreateText(card.transform, st.StatusNote, 12, FontStyle.Normal, FarmUiFactory.TextMuted);
                FarmUiFactory.CreateProgressBar(card.transform, st.Condition / 100f, st.Condition > 40f ? FarmUiFactory.AccentGreen : FarmUiFactory.AccentRed);

                var actions = FarmUiFactory.CreateHorizontalRow(card.transform, "Actions", 8f, 32f);
                FarmUiFactory.CreateButton(actions.transform, "Cycle Crop", FarmUiFactory.AccentGreenDark, () =>
                {
                    if (validCrops.Count == 0) return;
                    int idx = validCrops.FindIndex(c => string.Equals(c.Id, st.SelectedCropId, StringComparison.OrdinalIgnoreCase));
                    var next = validCrops[(idx + 1) % validCrops.Count];
                    _coordinator.Crops.ConfigureStationCrop(st, next.Id, out var err);
                    ShowBanner(string.IsNullOrEmpty(err) ? $"Configured {st.EquipmentId} to grow {next.DisplayName}." : err, !string.IsNullOrEmpty(err));
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 120f, preferredHeight: 32f);

                FarmUiFactory.CreateButton(actions.transform, st.IsEnabled ? "Disable" : "Enable", st.IsEnabled ? FarmUiFactory.AccentAmber : FarmUiFactory.AccentGreenDark, () =>
                {
                    st.IsEnabled = !st.IsEnabled;
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 95f, preferredHeight: 32f);

                FarmUiFactory.CreateButton(actions.transform, "Repair", FarmUiFactory.AccentBlue, () =>
                {
                    bool ok = _coordinator.TryRepairStation(farm, st, TimeHelper.CurrentDay, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 90f, preferredHeight: 32f);
            }
        }

        private void RenderLivestockTab(FarmFacilityData farm)
        {
            var pens = farm.Stations.Where(s => s.Kind == StationKind.LivestockPen).ToList();
            if (pens.Count == 0)
            {
                var empty = FarmUiFactory.CreateCard(_contentContainer!, "NoPensCard");
                FarmUiFactory.CreateText(empty.transform, "No Livestock Pens Placed", 15, FontStyle.Bold, FarmUiFactory.TextWarn);
                FarmUiFactory.CreateText(empty.transform, "Order Poultry Coops, Dairy Cow Stalls, Livestock Pens, and Feed/Water Troughs from AgriFarm Supply Co.", 13, FontStyle.Normal, FarmUiFactory.TextMuted);
                return;
            }

            foreach (var pen in pens)
            {
                var card = FarmUiFactory.CreateCard(_contentContainer!, "Pen_" + pen.InstanceId, FarmUiFactory.BgCard, 14, 8);
                var top = FarmUiFactory.CreateHorizontalRow(card.transform, "RowTop", 8f, 32f);
                FarmUiFactory.CreateText(top.transform, $"{pen.EquipmentId} — {pen.AnimalCount}x {(string.IsNullOrEmpty(pen.AnimalTypeId) ? "Empty" : pen.AnimalTypeId)}", 14, FontStyle.Bold, FarmUiFactory.TextPrimary, flexibleWidth: 1f);
                FarmUiFactory.CreatePill(top.transform, $"Health {pen.AnimalHealth:F0}%", FarmUiFactory.BgPillGreen, FarmUiFactory.BorderGreen, FarmUiFactory.TextSuccess);
                FarmUiFactory.CreatePill(top.transform, $"Clean {pen.PenCleanliness:F0}%", FarmUiFactory.BgPillDark, FarmUiFactory.BorderSubtle, FarmUiFactory.TextSecondary);

                FarmUiFactory.CreateText(card.transform, pen.StatusNote, 12, FontStyle.Normal, FarmUiFactory.TextMuted);

                var actions = FarmUiFactory.CreateHorizontalRow(card.transform, "Actions", 8f, 32f);
                var compatible = _coordinator!.Config.Animals.Where(a => a.SupportedPenIds.Contains(pen.EquipmentId, StringComparer.OrdinalIgnoreCase)).ToList();
                foreach (var animal in compatible.Take(3))
                {
                    FarmUiFactory.CreateButton(actions.transform, $"+1 {animal.DisplayName} (${animal.PurchaseCost:N0})", FarmUiFactory.AccentGreenDark, () =>
                    {
                        bool ok = _coordinator.Livestock.TryPurchaseAnimals(farm, pen, animal.Id, 1, _coordinator.Economy, TimeHelper.CurrentDay, out var err);
                        ShowBanner(ok ? $"Purchased 1x {animal.DisplayName} into {pen.EquipmentId}." : err, !ok);
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    }, preferredWidth: 190f, preferredHeight: 32f, fontSize: 12);
                }
            }

            var cleanCard = FarmUiFactory.CreateCard(_contentContainer!, "CleanCard", FarmUiFactory.BgCardDark, 12, 6);
            FarmUiFactory.CreateButton(cleanCard.transform, "Clean All Pens & Clear Manure", FarmUiFactory.AccentBlue, () =>
            {
                _coordinator!.Biosecurity.CleanFacilityAndPens(farm);
                ShowBanner("Cleaned facility & livestock pens; biosecurity risk reduced.");
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, preferredWidth: 260f, preferredHeight: 34f);
        }

        private void RenderProcessingTab(FarmFacilityData farm)
        {
            var machines = farm.Stations.Where(s => s.Kind == StationKind.ProcessingMachine).ToList();
            if (machines.Count == 0)
            {
                var empty = FarmUiFactory.CreateCard(_contentContainer!, "NoMachCard");
                FarmUiFactory.CreateText(empty.transform, "No Processing Machines Placed", 15, FontStyle.Bold, FarmUiFactory.TextWarn);
                FarmUiFactory.CreateText(empty.transform, "Order Washing/Sorting Lines, Juicers, Pasteurizers, Packaging Machines, Butchery Stations, or Compost Tumblers from AgriFarm Supply Co.", 13, FontStyle.Normal, FarmUiFactory.TextMuted);
                return;
            }

            foreach (var m in machines)
            {
                var card = FarmUiFactory.CreateCard(_contentContainer!, "Mach_" + m.InstanceId, FarmUiFactory.BgCard, 14, 8);
                var validRecipes = _coordinator!.Config.Recipes.Where(r => string.Equals(r.MachineId, m.EquipmentId, StringComparison.OrdinalIgnoreCase)).ToList();

                var top = FarmUiFactory.CreateHorizontalRow(card.transform, "RowTop", 8f, 32f);
                FarmUiFactory.CreateText(top.transform, $"{m.EquipmentId} — Recipe: {(string.IsNullOrEmpty(m.SelectedRecipeId) ? "None" : m.SelectedRecipeId)}", 14, FontStyle.Bold, FarmUiFactory.TextPrimary, flexibleWidth: 1f);
                FarmUiFactory.CreatePill(top.transform, $"Cond {m.Condition:F0}%", FarmUiFactory.BgPillDark, FarmUiFactory.BorderSubtle, FarmUiFactory.TextSecondary);

                FarmUiFactory.CreateText(card.transform, m.StatusNote, 12, FontStyle.Normal, FarmUiFactory.TextMuted);

                var actions = FarmUiFactory.CreateHorizontalRow(card.transform, "Actions", 8f, 32f);
                FarmUiFactory.CreateButton(actions.transform, "Cycle Recipe", FarmUiFactory.AccentBlue, () =>
                {
                    if (validRecipes.Count == 0) return;
                    int idx = validRecipes.FindIndex(r => string.Equals(r.Id, m.SelectedRecipeId, StringComparison.OrdinalIgnoreCase));
                    var next = validRecipes[(idx + 1) % validRecipes.Count];
                    _coordinator.Processing.ConfigureMachineRecipe(m, next.Id, out var err);
                    ShowBanner(string.IsNullOrEmpty(err) ? $"Assigned {next.DisplayName} to {m.EquipmentId}." : err, !string.IsNullOrEmpty(err));
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 130f, preferredHeight: 32f);

                FarmUiFactory.CreateButton(actions.transform, m.IsEnabled ? "Disable" : "Enable", m.IsEnabled ? FarmUiFactory.AccentAmber : FarmUiFactory.AccentGreenDark, () =>
                {
                    m.IsEnabled = !m.IsEnabled;
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 95f, preferredHeight: 32f);

                FarmUiFactory.CreateButton(actions.transform, "Repair", FarmUiFactory.AccentPurple, () =>
                {
                    bool ok = _coordinator.TryRepairStation(farm, m, TimeHelper.CurrentDay, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 90f, preferredHeight: 32f);
            }
        }

        private void RenderBiosecurityTab(FarmFacilityData farm)
        {
            int sprayStock = _coordinator!.World.GetPhysicalItemStock(farm.AddressKey, PestAndDiseaseService.PestControlItemId);
            var sumCard = FarmUiFactory.CreateCard(_contentContainer!, "BioSummary");
            FarmUiFactory.CreateText(sumCard.transform, "Biosecurity & Pest Risk", 15, FontStyle.Bold, FarmUiFactory.TextPrimary);
            FarmUiFactory.CreateKeyValueRow(sumCard.transform, "Facility Cleanliness", $"{farm.CleanlinessScore:F0}%", FarmUiFactory.TextSuccess);
            FarmUiFactory.CreateKeyValueRow(sumCard.transform, "Pest & Disease Risk", $"{farm.PestRiskScore:F0}%", farm.PestRiskScore >= 50f ? FarmUiFactory.TextDanger : FarmUiFactory.TextSecondary);
            FarmUiFactory.CreateKeyValueRow(sumCard.transform, "Pest Control Spray in Physical Storage", $"{sprayStock} unit(s)", FarmUiFactory.AccentCyan);

            var infested = farm.Stations.Where(s => s.ActiveIssue != BiosecurityIssueType.None).ToList();
            if (infested.Count == 0)
            {
                var okCard = FarmUiFactory.CreateCard(_contentContainer!, "NoOutbreaks");
                FarmUiFactory.CreateText(okCard.transform, "No Active Outbreaks", 14, FontStyle.Bold, FarmUiFactory.TextSuccess);
                FarmUiFactory.CreateText(okCard.transform, "All crops and livestock pens are healthy.", 12, FontStyle.Normal, FarmUiFactory.TextMuted);
                return;
            }

            foreach (var st in infested)
            {
                var card = FarmUiFactory.CreateCard(_contentContainer!, "Inf_" + st.InstanceId, FarmUiFactory.BgCard, 14, 8, FarmUiFactory.BorderRed);
                var row = FarmUiFactory.CreateHorizontalRow(card.transform, "Row", 10f, 34f);
                FarmUiFactory.CreateText(row.transform, $"[ALERT] {st.EquipmentId}: {st.ActiveIssue} (Severity {st.IssueSeverity:F0}%)", 14, FontStyle.Bold, FarmUiFactory.TextDanger, flexibleWidth: 1f);
                FarmUiFactory.CreateButton(row.transform, "Treat (1x Spray)", FarmUiFactory.AccentRed, () =>
                {
                    bool ok = _coordinator.Biosecurity.TryTreatStationIssue(farm, st, _coordinator.World, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 150f, preferredHeight: 32f);
            }
        }

        private void RenderStaffAndStockTab(FarmFacilityData farm)
        {
            var staff = _coordinator!.World.GetEmployeesAtAddress(farm.AddressKey);
            var staffCard = FarmUiFactory.CreateCard(_contentContainer!, "StaffCard");
            FarmUiFactory.CreateText(staffCard.transform, $"Native Farm Staff ({staff.Count})", 15, FontStyle.Bold, FarmUiFactory.TextPrimary);
            if (staff.Count == 0)
            {
                FarmUiFactory.CreateText(staffCard.transform, "No employees assigned. Hire Farm Workers at a Recruitment Agency.", 13, FontStyle.Normal, FarmUiFactory.TextMuted);
            }
            else
            {
                foreach (var e in staff)
                    FarmUiFactory.CreateKeyValueRow(staffCard.transform, $"{e.FullName} ({e.PrimarySkillName})", $"${e.HourlyWage:F0}/hr • {e.AssignedWeeklyHours}h/wk • {(e.IsWorkingNow ? "ON SHIFT" : (e.IsAbsent ? "ABSENT" : "Off Shift"))}", e.IsWorkingNow ? FarmUiFactory.TextSuccess : FarmUiFactory.TextMuted);
            }

            var stockCard = FarmUiFactory.CreateCard(_contentContainer!, "StockCard");
            FarmUiFactory.CreateText(stockCard.transform, "Live Physical Storage Inventory", 15, FontStyle.Bold, FarmUiFactory.TextPrimary);
            var keys = new[]
            {
                ("Water", CropSimulationService.WaterItemId),
                ("Nutrient Solution", CropSimulationService.NutrientItemId),
                ("Organic Fertilizer", CropSimulationService.FertilizerItemId),
                ("Poultry Feed", "agrifarm:itemname_poultryfeed"),
                ("Livestock Feed", "agrifarm:itemname_livestockfeed"),
                ("Pest Control Spray", PestAndDiseaseService.PestControlItemId),
                ("Empty Bottles", "agrifarm:itemname_emptybottle"),
                ("Lettuce Seeds / Bag of Lettuce", "ba:itemname_lettuceseeds"),
                ("Bag of Lettuce", "ba:itemname_lettuce"),
                ("Bag of Tomatoes", "ba:itemname_tomato"),
                ("Fresh Eggs", "agrifarm:itemname_eggs"),
                ("Milk / Bottled Milk", "ba:itemname_milk"),
                ("Bottled Milk", "agrifarm:itemname_bottledmilk"),
                ("Organic Manure", "agrifarm:itemname_manure")
            };
            foreach (var (label, id) in keys)
            {
                int qty = _coordinator.World.GetPhysicalItemStock(farm.AddressKey, id);
                FarmUiFactory.CreateKeyValueRow(stockCard.transform, label, $"{qty} units", qty > 0 ? FarmUiFactory.TextSuccess : FarmUiFactory.TextMuted);
            }
        }

        private void RenderMarketAndRivalsTab()
        {
            var save = _saveManager!.CurrentData;
            _coordinator!.Competitors.EnsureInitialized(save, TimeHelper.CurrentDay);

            var marketCard = FarmUiFactory.CreateCard(_contentContainer!, "MarketCard");
            FarmUiFactory.CreateText(marketCard.transform, "Shared Market Prices, Supply & Sales-Based Share", 15, FontStyle.Bold, FarmUiFactory.AccentCyan);
            foreach (var m in save.MarketSnapshots)
            {
                FarmUiFactory.CreateKeyValueRow(marketCard.transform,
                    $"{m.DisplayName} (Demand {m.DailyMarketDemand}/d)",
                    $"${m.CurrentMarketPrice:F2} (Base ${m.BaseMarketPrice:F2}) | Share P:{m.PlayerMarketSharePct:F1}% / AI:{m.CompetitorMarketSharePct:F1}%",
                    m.CurrentMarketPrice >= m.BaseMarketPrice ? FarmUiFactory.TextSuccess : FarmUiFactory.TextWarn);
            }

            var rivalCard = FarmUiFactory.CreateCard(_contentContainer!, "RivalsCard");
            FarmUiFactory.CreateText(rivalCard.transform, $"Competitor Intelligence ({save.Competitors.Count} Companies — Simulated)", 15, FontStyle.Bold, FarmUiFactory.TextGold);
            foreach (var c in save.Competitors)
            {
                FarmUiFactory.CreateKeyValueRow(rivalCard.transform,
                    $"[Simulated] {c.CompanyName} ({c.Profile}) • {c.PrimaryProductName}",
                    $"${c.SellingPrice:F2} [{c.ProductQuality}] | Cap:{c.DailyProductionCapacity}/d | Share:{c.MarketSharePct:F1}% | {c.LifecycleStatus}",
                    c.LifecycleStatus == CompetitorLifecycleStatus.Closed ? FarmUiFactory.TextDanger : FarmUiFactory.TextSecondary);
            }

            var newsCard = FarmUiFactory.CreateCard(_contentContainer!, "NewsCard");
            FarmUiFactory.CreateText(newsCard.transform, "Agricultural Market News", 15, FontStyle.Bold, FarmUiFactory.TextPrimary);
            if (save.MarketNews.Count == 0)
                FarmUiFactory.CreateText(newsCard.transform, "No recent market news.", 12, FontStyle.Normal, FarmUiFactory.TextMuted);
            else
                foreach (var n in save.MarketNews.Take(6))
                    FarmUiFactory.CreateText(newsCard.transform, $"[Day {n.Day}] {n.Headline}", 12, FontStyle.Normal, FarmUiFactory.TextSecondary);
        }

        private void RenderUniversityTab()
        {
            var save = _saveManager!.CurrentData;
            var edu = save.Education;

            // Active Enrollments Card
            var active = edu.Enrollments.Where(e => e.Status == CourseEnrollmentStatus.Enrolled).ToList();
            if (active.Count > 0)
            {
                var enrCard = FarmUiFactory.CreateCard(_contentContainer!, "ActiveCoursesCard", FarmUiFactory.BgCard, 14, 10, FarmUiFactory.BorderBlue);
                FarmUiFactory.CreateText(enrCard.transform, $"My Timetable & Active Courses ({active.Count})", 15, FontStyle.Bold, FarmUiFactory.AccentCyan);

                foreach (var enr in active)
                {
                    var c = _coordinator!.Config.GetCourse(enr.CourseId);
                    if (c == null) continue;

                    FarmUiFactory.CreateText(enrCard.transform,
                        $"{c.CourseId} — {c.Name} [{enr.LearningMethod}] • Day {c.ScheduleDay} ({c.StartHour:00}:00–{c.EndHour:00}:00) • Att: {enr.AttendanceHistory.Count}/{c.RequiredClasses} • HW: {enr.Assignments.Count(a => a.IsSubmitted)}/{enr.Assignments.Count}",
                        13, FontStyle.Bold, FarmUiFactory.TextPrimary);

                    var actRow = FarmUiFactory.CreateHorizontalRow(enrCard.transform, "Act_" + c.CourseId, 8f, 32f);
                    FarmUiFactory.CreateButton(actRow.transform, "Attend Class", FarmUiFactory.AccentGreenDark, () =>
                    {
                        bool ok = _coordinator.University.TryAttendScheduledClass(edu, c.CourseId, TimeHelper.CurrentDay, TimeHelper.CurrentHour, (int)TimeHelper.CurrentMinute, true, out var msg);
                        ShowBanner(msg, !ok);
                        _saveManager.SaveToCurrentGame();
                        RefreshView();
                    }, preferredWidth: 115f, preferredHeight: 30f, fontSize: 12);

                    var pendingHw = enr.Assignments.FirstOrDefault(a => !a.IsSubmitted);
                    if (pendingHw != null)
                    {
                        FarmUiFactory.CreateButton(actRow.transform, "Submit HW", FarmUiFactory.AccentBlue, () =>
                        {
                            bool ok = _coordinator.University.TrySubmitAssignment(edu, c.CourseId, pendingHw.AssignmentId, TimeHelper.CurrentDay, 88f, out var msg);
                            ShowBanner(msg, !ok);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        }, preferredWidth: 100f, preferredHeight: 30f, fontSize: 12);
                    }

                    if (c.RequiresPractical && !enr.PracticalCompleted)
                    {
                        FarmUiFactory.CreateButton(actRow.transform, "Verify Practical", FarmUiFactory.AccentAmber, () =>
                        {
                            bool ok = _coordinator.University.TryCompletePracticalTraining(save, c.CourseId, out var msg);
                            ShowBanner(msg, !ok);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        }, preferredWidth: 125f, preferredHeight: 30f, fontSize: 12);
                    }

                    if (!enr.MidtermTaken)
                    {
                        FarmUiFactory.CreateButton(actRow.transform, "Take Midterm", FarmUiFactory.AccentPurple, () =>
                        {
                            bool ok = _coordinator.University.TryTakeExam(edu, c.CourseId, false, 84f, true, out var msg);
                            ShowBanner(msg, !ok);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        }, preferredWidth: 115f, preferredHeight: 30f, fontSize: 12);
                    }
                    else
                    {
                        FarmUiFactory.CreateButton(actRow.transform, "Take Final Exam", FarmUiFactory.AccentRed, () =>
                        {
                            bool ok = _coordinator.University.TryTakeExam(edu, c.CourseId, true, 86f, true, out var msg);
                            ShowBanner(msg, !ok);
                            _saveManager.SaveToCurrentGame();
                            RefreshView();
                        }, preferredWidth: 125f, preferredHeight: 30f, fontSize: 12);
                    }
                }
            }

            // Course Catalogue Card
            var catCard = FarmUiFactory.CreateCard(_contentContainer!, "CatalogueCard");
            var depts = _coordinator!.Config.Courses.Select(c => c.Department).Distinct().ToList();
            if (_selectedDeptIndex >= depts.Count) _selectedDeptIndex = 0;
            string dept = depts[_selectedDeptIndex];

            var deptBar = FarmUiFactory.CreateHorizontalRow(catCard.transform, "DeptBar", 8f, 34f);
            FarmUiFactory.CreateText(deptBar.transform, $"Course Catalogue — {dept}", 15, FontStyle.Bold, FarmUiFactory.TextSuccess, flexibleWidth: 1f);
            FarmUiFactory.CreateButton(deptBar.transform, "Next Department ›", FarmUiFactory.BgPillDark, () =>
            {
                _selectedDeptIndex = (_selectedDeptIndex + 1) % depts.Count;
                RefreshView();
            }, preferredWidth: 160f, preferredHeight: 32f, textColor: FarmUiFactory.TextSecondary, borderColor: FarmUiFactory.BorderLight);

            foreach (var c in _coordinator.Config.Courses.Where(x => x.Department == dept))
            {
                bool passed = _coordinator.University.IsCoursePassed(edu, c.CourseId);
                var row = FarmUiFactory.CreateHorizontalRow(catCard.transform, "Course_" + c.CourseId, 6f, 34f);
                FarmUiFactory.CreateText(row.transform,
                    $"{c.CourseId}: {c.Name} (${c.Tuition:N0} • {c.Credits}cr • Day {c.ScheduleDay} {c.StartHour:00}-{c.EndHour:00})" + (passed ? " [PASSED]" : ""),
                    12, FontStyle.Normal, passed ? FarmUiFactory.TextSuccess : FarmUiFactory.TextPrimary, flexibleWidth: 1f);

                if (!passed)
                {
                    FarmUiFactory.CreateButton(row.transform, "Campus", FarmUiFactory.AccentGreenDark, () =>
                    {
                        bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.OnCampus, false, TimeHelper.CurrentDay, out var msg);
                        ShowBanner(msg, !ok);
                        _saveManager.SaveToCurrentGame();
                        RefreshView();
                    }, preferredWidth: 74f, preferredHeight: 30f, fontSize: 11);

                    FarmUiFactory.CreateButton(row.transform, "Online", FarmUiFactory.AccentBlue, () =>
                    {
                        bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, false, TimeHelper.CurrentDay, out var msg);
                        ShowBanner(msg, !ok);
                        _saveManager.SaveToCurrentGame();
                        RefreshView();
                    }, preferredWidth: 68f, preferredHeight: 30f, fontSize: 11);

                    FarmUiFactory.CreateButton(row.transform, "Loan", FarmUiFactory.AccentAmber, () =>
                    {
                        bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, true, TimeHelper.CurrentDay, out var msg);
                        ShowBanner(msg, !ok);
                        _saveManager.SaveToCurrentGame();
                        RefreshView();
                    }, preferredWidth: 58f, preferredHeight: 30f, fontSize: 11);
                }
            }

            // Degrees Card
            var degCard = FarmUiFactory.CreateCard(_contentContainer!, "DegreesCard");
            FarmUiFactory.CreateText(degCard.transform, "Bachelor's Degree Programs & Graduation", 15, FontStyle.Bold, FarmUiFactory.TextGold);
            foreach (var deg in _coordinator.Config.Degrees)
            {
                bool earned = edu.EarnedDegreeIds.Contains(deg.DegreeId);
                int done = deg.RequiredCourseIds.Count(id => _coordinator.University.IsCoursePassed(edu, id));
                var row = FarmUiFactory.CreateHorizontalRow(degCard.transform, "Deg_" + deg.DegreeId, 8f, 34f);
                FarmUiFactory.CreateText(row.transform, $"{deg.DisplayName} ({done}/{deg.RequiredCourseIds.Count} courses) — {deg.GraduationBenefit}", 12, FontStyle.Normal, earned ? FarmUiFactory.TextSuccess : FarmUiFactory.TextSecondary, flexibleWidth: 1f);
                FarmUiFactory.CreateButton(row.transform, earned ? "Graduated ✓" : "Graduate", earned ? FarmUiFactory.AccentGreenDark : FarmUiFactory.AccentBlue, () =>
                {
                    bool ok = _coordinator.University.TryGraduateDegree(edu, deg.DegreeId, TimeHelper.CurrentDay, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 110f, preferredHeight: 30f, fontSize: 12, interactable: !earned);
            }
        }
    }
}
