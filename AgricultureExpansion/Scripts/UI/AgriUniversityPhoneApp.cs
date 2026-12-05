#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Core;
using AgricultureExpansion.Education;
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
    public enum AgriUniTab
    {
        Courses = 0,
        Enrolled = 1,
        Grades = 2,
        Degrees = 3,
        FinancialAid = 4
    }

    /// <summary>
    /// Standalone BizPhone App ("มหาวิทยาลัยเกษตร" / "Agri University") styled to match
    /// Real Life Overhaul's College (วิทยาลัย) UI: slate-blue top bar, scrollable white left inspector
    /// card with orange accent bar and bottom action buttons, white table header, light-grey selected row,
    /// folder-style tab strip, and 9-column table.
    /// </summary>
    public sealed class AgriUniversityPhoneApp : MonoBehaviour
    {
        // RLO College Exact Color Palette
        private static readonly Color BgFullScreen = new(0.243f, 0.290f, 0.341f, 0.96f);
        private static readonly Color BgTopHeader = new(0.275f, 0.365f, 0.455f, 1f);
        private static readonly Color BgLeftCard = new(0.985f, 0.988f, 0.992f, 1f);
        private static readonly Color BgLeftSection = new(0.945f, 0.955f, 0.965f, 1f);
        private static readonly Color BgPeachBadge = new(0.985f, 0.925f, 0.875f, 1f);
        private static readonly Color TextPeachBadge = new(0.745f, 0.375f, 0.145f, 1f);
        private static readonly Color AccentOrange = new(0.855f, 0.467f, 0.086f, 1f);
        private static readonly Color BtnOrange = new(0.965f, 0.625f, 0.320f, 1f);
        private static readonly Color BtnBlue = new(0.145f, 0.485f, 0.905f, 1f);
        private static readonly Color BtnTeal = new(0.125f, 0.440f, 0.640f, 1f);
        private static readonly Color BtnRed = new(0.910f, 0.320f, 0.335f, 1f);
        private static readonly Color BgFilterPill = new(0.835f, 0.859f, 0.882f, 1f);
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
        private TMP_Text? _topClockText;
        private TMP_Text? _subHeaderCountText;
        private RectTransform? _leftScrollContent;
        private RectTransform? _leftFooterButtons;
        private RectTransform? _filterBarContainer;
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

        private AgriUniTab _activeTab = AgriUniTab.Courses;
        private int _statusFilterIndex;
        private int _deptFilterIndex;
        private string? _selectedCourseId;
        private bool _isOpen;
        private string _bannerMessage = string.Empty;
        private bool _bannerIsError;

        public bool IsOpen => _isOpen;

        public static AgriUniversityPhoneApp Create(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            var go = new GameObject("AgricultureExpansion_UniversityPhoneApp");
            DontDestroyOnLoad(go);
            var app = go.AddComponent<AgriUniversityPhoneApp>();
            app.Initialize(coordinator, saveManager);
            return app;
        }

        private void Initialize(FarmSimulationCoordinator coordinator, FarmSaveManager saveManager)
        {
            _coordinator = coordinator;
            _saveManager = saveManager;
            LocalizorManager.OnLanguageChanged += HandleLanguageChanged;

            BuildRLOCollegeShell();
            SetWindowVisible(false);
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
            if (_mountedInFullMenu && _rootPanel != null)
            {
                Destroy(_rootPanel);
                _rootPanel = null;
            }
        }

        private void HandleLanguageChanged()
        {
            string lbl = ModLoc.Get("agrifarm.uni.app_button");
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

                // If mounted inside native FullMenu, sync visibility if FullMenu closed or another native app became active
                if (_mountedInFullMenu && _isOpen && _hostFullMenu != null && _hostFullMenu.appsContainer != null)
                {
                    if (!FullMenu.IsOpen || (_rootPanel != null && !_rootPanel.activeSelf))
                    {
                        _isOpen = false;
                        try { _fullMenuAppButton?.HideSelectedIcon(); } catch { }
                    }
                    else
                    {
                        // If user clicked another native FullMenu app tab, hide our panel cleanly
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

                if (kb.f10Key.wasPressedThisFrame)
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
            string lbl = ModLoc.Get("agrifarm.uni.app_button");
            var sprite = FarmIconGenerator.GetOrCreateUniversitySprite();

            if (_phoneAppButtonGo == null &&
                BizPhoneButtonHelper.TryAttachHudPhoneButton("AGRI_UniSmartphoneAppButton", lbl, sprite, ToggleWindow,
                    out _phoneAppButtonGo, out _phoneAppButton, out _phoneAppButtonLabel))
            {
                UpdateBadge();
            }

            if (_fullMenuButtonGo == null)
            {
                BizPhoneButtonHelper.TryAttachFullMenuTopBarButton("AGRI_UniFullMenuAppButton", lbl, sprite,
                    () => SetWindowVisible(true), out _fullMenuButtonGo, out _fullMenuAppButton, out _fullMenuButtonLabel,
                    closeFullMenuOnClick: false);
            }

            if (!_mountedInFullMenu && _rootPanel != null)
            {
                TryMountInsideNativeFullMenu();
            }
        }

        private void TryMountInsideNativeFullMenu()
        {
            try
            {
                var fullMenu = UnityEngine.Object.FindObjectOfType<FullMenu>(true);
                if (fullMenu == null || fullMenu.appsContainer == null || _rootPanel == null)
                    return;

                _hostFullMenu = fullMenu;
                _rootPanel.transform.SetParent(fullMenu.appsContainer, false);
                BizPhoneButtonHelper.FitPanelToFullMenuContainer(_rootPanel.GetComponent<RectTransform>(), fullMenu.appsContainer);

                // Transparent background inside native FullMenu so Big Ambitions' real glass blur & top bar show through!
                var bg = _rootPanel.GetComponent<Image>();
                if (bg != null) bg.color = new Color(0f, 0f, 0f, 0f);
                if (_fallbackTopBar != null) _fallbackTopBar.SetActive(false);
                if (_fallbackCanvas != null) _fallbackCanvas.enabled = false;

                _rootPanel.SetActive(false);
                _mountedInFullMenu = true;
                ModLogger.Info("Mounted AgriUniversityPhoneApp natively inside FullMenu.appsContainer!");
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Could not mount AgriUniversityPhoneApp inside FullMenu: {ex.Message}");
            }
        }

        private void UpdateBadge()
        {
            if (_phoneAppButton == null || _saveManager == null) return;
            try
            {
                int pendingHw = _saveManager.CurrentData.Education.Enrollments
                    .Where(e => e.Status == CourseEnrollmentStatus.Enrolled)
                    .Sum(e => e.Assignments.Count(a => !a.IsSubmitted));
                _phoneAppButton.UpdateBadgeCount(pendingHw);
            }
            catch { }
        }

        public void ToggleWindow() => SetWindowVisible(!_isOpen);

        public void OpenToTab(AgriUniTab tab)
        {
            _activeTab = tab;
            _selectedCourseId = null;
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
                        if (!FullMenu.IsOpen)
                            _hostFullMenu.Toggle(true);

                        for (int i = 0; i < _hostFullMenu.appsContainer.childCount; i++)
                        {
                            var ch = _hostFullMenu.appsContainer.GetChild(i).gameObject;
                            if (ch != _rootPanel && ch.activeSelf)
                                ch.SetActive(false);
                        }

                        _rootPanel.SetActive(true);
                        BizPhoneButtonHelper.FitPanelToFullMenuContainer(_rootPanel.GetComponent<RectTransform>(), _hostFullMenu.appsContainer);

                        // Update native FullMenu top-left app title & selected dot!
                        if (_hostFullMenu.appNameLabel != null)
                        {
                            var tmp = _hostFullMenu.appNameLabel.GetComponent<TMP_Text>();
                            if (tmp != null) tmp.text = ModLoc.Get("agrifarm.uni.app_title");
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
                    _rootPanel.SetActive(false);
                    try { _fullMenuAppButton?.HideSelectedIcon(); } catch { }
                }
            }
            else
            {
                if (_fallbackCanvas != null && _fallbackCanvas.enabled != visible)
                    _fallbackCanvas.enabled = visible;
                if (_rootPanel != null)
                    _rootPanel.SetActive(visible);
            }

            if (visible)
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
            _bannerBg.color = _bannerIsError ? BtnRed : FarmUiFactory.AccentGreenDark;
        }

        // ---------------- BUILD RLO COLLEGE EXACT SHELL ----------------
        private void BuildRLOCollegeShell()
        {
            _fallbackCanvas = gameObject.AddComponent<Canvas>();
            _fallbackCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fallbackCanvas.sortingOrder = 508;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            _rootPanel = FarmUiFactory.CreatePanel("AgriUni_FullScreen", transform, BgFullScreen);
            FarmUiFactory.StretchFull(_rootPanel.GetComponent<RectTransform>());

            var rootVlg = _rootPanel.AddComponent<VerticalLayoutGroup>();
            rootVlg.padding = new RectOffset(0, 0, 0, 0);
            rootVlg.spacing = 0f;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            // 1. Fallback Top Header Bar (hidden automatically once mounted inside native FullMenu!)
            var topBar = FarmUiFactory.CreatePanel("TopHeader", _rootPanel.transform, BgTopHeader);
            _fallbackTopBar = topBar;
            var topLe = topBar.AddComponent<LayoutElement>();
            topLe.preferredHeight = 72f;
            topLe.minHeight = 72f;
            topLe.flexibleHeight = 0f;

            var topHlg = topBar.AddComponent<HorizontalLayoutGroup>();
            topHlg.padding = new RectOffset(36, 36, 0, 0);
            topHlg.spacing = 14f;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = false;
            topHlg.childAlignment = TextAnchor.MiddleLeft;

            FarmUiFactory.CreateIcon(topBar.transform, FarmIconGenerator.GetOrCreateUniversitySprite(), Color.white, 38f);
            FarmUiFactory.CreateText(topBar.transform, ModLoc.Get("agrifarm.uni.app_title"), 28, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 42f);

            _topClockText = FarmUiFactory.CreateText(topBar.transform, "", 15, FontStyle.Bold, new Color(0.92f, 0.95f, 0.98f), TextAnchor.MiddleRight, preferredHeight: 34f);
            FarmUiFactory.CreateButton(topBar.transform, "✕ ปิด [ESC]", BtnRed, () => SetWindowVisible(false), preferredWidth: 118f, preferredHeight: 36f, fontSize: 13, radius: 8);

            // 2. Main Body
            var bodyWrap = new GameObject("BodyWrap");
            bodyWrap.transform.SetParent(_rootPanel.transform, false);
            var bwLe = bodyWrap.AddComponent<LayoutElement>();
            bwLe.flexibleWidth = 1f;
            bwLe.flexibleHeight = 1f;

            var bwVlg = bodyWrap.AddComponent<VerticalLayoutGroup>();
            bwVlg.padding = new RectOffset(36, 36, 18, 18);
            bwVlg.spacing = 14f;
            bwVlg.childControlWidth = true;
            bwVlg.childControlHeight = true;
            bwVlg.childForceExpandWidth = true;
            bwVlg.childForceExpandHeight = false;

            // Sub-header + Filter dropdowns
            var subRow = FarmUiFactory.CreateHorizontalRow(bodyWrap.transform, "SubHeaderRow", 12f, 40f);
            _subHeaderCountText = FarmUiFactory.CreateText(subRow.transform, "", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 34f);

            var filterGo = FarmUiFactory.CreateHorizontalRow(subRow.transform, "Filters", 10f, 38f);
            filterGo.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            filterGo.GetComponent<LayoutElement>().flexibleWidth = 0f;
            _filterBarContainer = filterGo.GetComponent<RectTransform>();

            // 3. 2-Column Split (Left White Inspector Card 430px + Right Folder Tabs & Table)
            var split = new GameObject("TwoColumnSplit");
            split.transform.SetParent(bodyWrap.transform, false);
            var spLe = split.AddComponent<LayoutElement>();
            spLe.flexibleWidth = 1f;
            spLe.flexibleHeight = 1f;

            var spHlg = split.AddComponent<HorizontalLayoutGroup>();
            spHlg.spacing = 24f;
            spHlg.childControlWidth = true;
            spHlg.childControlHeight = true;
            spHlg.childForceExpandWidth = false;
            spHlg.childForceExpandHeight = true;

            // LEFT WHITE INSPECTOR CARD (Scrollable body + pinned action footer, exact RLO style!)
            var leftCard = FarmUiFactory.CreateRoundedPanel("LeftInspectorCard", split.transform, BgLeftCard, new Color(0.84f, 0.87f, 0.90f), radius: 10);
            var lcLe = leftCard.AddComponent<LayoutElement>();
            lcLe.preferredWidth = 440f;
            lcLe.minWidth = 440f;
            lcLe.flexibleWidth = 0f;
            lcLe.flexibleHeight = 1f;

            var lcVlg = leftCard.AddComponent<VerticalLayoutGroup>();
            lcVlg.padding = new RectOffset(20, 20, 18, 16);
            lcVlg.spacing = 10f;
            lcVlg.childControlWidth = true;
            lcVlg.childControlHeight = true;
            lcVlg.childForceExpandWidth = true;
            lcVlg.childForceExpandHeight = false;

            var (_, leftScrollContent) = FarmUiFactory.CreateScrollView(leftCard.transform, padding: 2);
            var lsvlg = leftScrollContent.GetComponent<VerticalLayoutGroup>();
            if (lsvlg != null) lsvlg.spacing = 10f;
            _leftScrollContent = leftScrollContent;

            var footerWrap = new GameObject("LeftFooterActions");
            footerWrap.transform.SetParent(leftCard.transform, false);
            var fwLe = footerWrap.AddComponent<LayoutElement>();
            fwLe.flexibleWidth = 1f;
            fwLe.flexibleHeight = 0f;
            var fwVlg = footerWrap.AddComponent<VerticalLayoutGroup>();
            fwVlg.spacing = 8f;
            fwVlg.childControlWidth = true;
            fwVlg.childControlHeight = true;
            fwVlg.childForceExpandWidth = true;
            fwVlg.childForceExpandHeight = false;
            _leftFooterButtons = footerWrap.GetComponent<RectTransform>();

            // RIGHT WORKSPACE
            var rightCol = new GameObject("RightTableColumn");
            rightCol.transform.SetParent(split.transform, false);
            var rcLe = rightCol.AddComponent<LayoutElement>();
            rcLe.flexibleWidth = 1f;
            rcLe.flexibleHeight = 1f;

            var rcVlg = rightCol.AddComponent<VerticalLayoutGroup>();
            rcVlg.spacing = 0f;
            rcVlg.childControlWidth = true;
            rcVlg.childControlHeight = true;
            rcVlg.childForceExpandWidth = true;
            rcVlg.childForceExpandHeight = false;

            // Folder Tab Strip
            var tabStrip = FarmUiFactory.CreateHorizontalRow(rightCol.transform, "FolderTabStrip", 4f, 40f);
            _tabStripContainer = tabStrip.GetComponent<RectTransform>();

            // Feedback Banner
            _bannerGo = FarmUiFactory.CreatePanel("FeedbackBanner", rightCol.transform, FarmUiFactory.AccentGreenDark);
            var banLe = _bannerGo.AddComponent<LayoutElement>();
            banLe.preferredHeight = 32f;
            banLe.minHeight = 32f;
            banLe.flexibleHeight = 0f;
            _bannerBg = _bannerGo.GetComponent<Image>();
            _bannerText = FarmUiFactory.CreateText(_bannerGo.transform, "", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            FarmUiFactory.StretchFull(_bannerText.rectTransform);
            _bannerGo.SetActive(false);

            // White Table Column Header Bar (exact match to RLO Images 2, 3, 4, 5!)
            var headerBar = FarmUiFactory.CreatePanel("TableHeaderBar", rightCol.transform, BgTableHeader);
            var hbLe = headerBar.AddComponent<LayoutElement>();
            hbLe.preferredHeight = 44f;
            hbLe.minHeight = 44f;
            hbLe.flexibleHeight = 0f;
            var hbHlg = headerBar.AddComponent<HorizontalLayoutGroup>();
            hbHlg.padding = new RectOffset(14, 14, 0, 0);
            hbHlg.spacing = 8f;
            hbHlg.childControlWidth = true;
            hbHlg.childControlHeight = true;
            hbHlg.childForceExpandWidth = false;
            hbHlg.childForceExpandHeight = false;
            hbHlg.childAlignment = TextAnchor.MiddleLeft;
            _tableHeaderContainer = headerBar.GetComponent<RectTransform>();

            // Scrollable Table Rows (RLO-style 7px spacing & top/bottom breathing room between rounded rows!)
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
            UpdateBadge();
            if (!_isOpen || _coordinator == null || _saveManager == null)
                return;

            var save = _saveManager.CurrentData;
            var edu = save.Education;
            var adapter = _coordinator.EducationAdapter;

            int enrolledCount = edu.Enrollments.Count(e => e.Status == CourseEnrollmentStatus.Enrolled);
            int passedCount = edu.Enrollments.Count(e => e.Status == CourseEnrollmentStatus.Passed);

            if (_topClockText != null)
            {
                float money = _coordinator.Economy.GetPlayerMoney();
                int day = TimeHelper.CurrentDay;
                string dayName = GetThaiDayName(AgriUniversityService.GetDayOfWeek(day));
                _topClockText.text = $"${money:N0}   •   {dayName} (วันที่ {day})   •   {TimeHelper.CurrentHour:00}:{(int)TimeHelper.CurrentMinute:00}";
            }

            if (_subHeaderCountText != null)
                _subHeaderCountText.text = $"มหาวิทยาลัยเกษตร: กำลังเรียน {enrolledCount}, ผ่านแล้ว {passedCount}";

            RenderLeftInspector(save, adapter);
            RenderFilters();
            RenderFolderTabs();
            UpdateBannerVisual();

            ClearChildren(_tableHeaderContainer);
            ClearChildren(_tableContentContainer);

            switch (_activeTab)
            {
                case AgriUniTab.Courses: RenderCoursesTable(edu); break;
                case AgriUniTab.Enrolled: RenderEnrolledTable(save); break;
                case AgriUniTab.Grades: RenderGradesTable(edu); break;
                case AgriUniTab.Degrees: RenderDegreesTable(edu); break;
                case AgriUniTab.FinancialAid: RenderFinancialAidTable(edu); break;
            }
        }

        // ---------------- LEFT WHITE INSPECTOR CARD (EXACT RLO STYLE) ----------------
        private void RenderLeftInspector(FarmSaveData save, IEducationAdapter adapter)
        {
            ClearChildren(_leftScrollContent);
            ClearChildren(_leftFooterButtons);
            if (_leftScrollContent == null || _leftFooterButtons == null) return;

            var edu = save.Education;
            var selectedCourse = !string.IsNullOrEmpty(_selectedCourseId) ? _coordinator!.Config.GetCourse(_selectedCourseId) : null;

            // Orange top bar accent
            var bar = FarmUiFactory.CreatePanel("OrangeAccent", _leftScrollContent, AccentOrange);
            var barLe = bar.AddComponent<LayoutElement>();
            barLe.preferredWidth = 36f;
            barLe.preferredHeight = 4f;
            barLe.minHeight = 4f;
            barLe.flexibleWidth = 0f;
            barLe.flexibleHeight = 0f;

            if (selectedCourse != null && _activeTab == AgriUniTab.Courses)
            {
                RenderSelectedCourseDetail(edu, selectedCourse);
                return;
            }

            if (selectedCourse != null && _activeTab == AgriUniTab.Enrolled)
            {
                var enr = edu.Enrollments.FirstOrDefault(e => e.CourseId == selectedCourse.CourseId && e.Status == CourseEnrollmentStatus.Enrolled);
                if (enr != null)
                {
                    RenderSelectedEnrolledDetail(save, selectedCourse, enr);
                    return;
                }
            }

            // Default overview card when no course row is selected
            string heading = _activeTab switch
            {
                AgriUniTab.Courses => "หลักสูตรเกษตรศาสตร์",
                AgriUniTab.Enrolled => "กำลังเรียน",
                AgriUniTab.Grades => "ผลการเรียน",
                AgriUniTab.Degrees => "หลักสูตรปริญญาตรี",
                _ => "ทุนการศึกษาและเงินกู้"
            };

            FarmUiFactory.CreateText(_leftScrollContent, heading, 21, FontStyle.Bold, TextDark);
            FarmUiFactory.CreateText(_leftScrollContent,
                "คลิกเลือกวิชาในตารางด้านขวาเพื่อดูรายละเอียดหลักสูตร ตารางเรียน ค่าธรรมเนียม เงื่อนไขการสอบ และลงทะเบียนเรียน",
                13, FontStyle.Normal, TextDarkMuted);

            var sec = CreateWhiteSection(_leftScrollContent, "ตอนนี้");
            AddLightKvRow(sec.transform, "วิทยาเขต (Campus)", adapter.IsPlayerAtUniversityCampus ? "อยู่ที่มหาวิทยาลัย" : "อยู่นอกวิทยาเขต", adapter.IsPlayerAtUniversityCampus ? FarmUiFactory.AccentGreenDark : TextDarkMuted);
            AddLightKvRow(sec.transform, "คอมพิวเตอร์ที่บ้าน", adapter.IsPlayerAtHomeComputer ? "อยู่หน้าคอมพิวเตอร์" : "ไม่มีคอมใกล้เคียง", adapter.IsPlayerAtHomeComputer ? FarmUiFactory.AccentGreenDark : TextDarkMuted);
            AddLightKvRow(sec.transform, "เกรดเฉลี่ยสะสม (GPA)", $"{edu.CumulativeGpa:F2}", TextDark);
            AddLightKvRow(sec.transform, "หน่วยกิตสะสม", $"{edu.TotalCreditsEarned}", TextDark);
            AddLightKvRow(sec.transform, "ปริญญาที่ได้รับ", $"{edu.EarnedDegreeIds.Count} / {_coordinator!.Config.Degrees.Count}", TextDark);
            AddLightKvRow(sec.transform, "หนี้กู้ยืมเพื่อการศึกษา", $"${edu.OutstandingLoanBalance:N0}", edu.OutstandingLoanBalance > 0f ? AccentOrange : TextDark);

            FarmUiFactory.CreateText(_leftFooterButtons, "คู่มือ: หลักสูตรเกษตรศาสตร์และทักษะฟาร์ม [F10]", 11, FontStyle.Bold, TextDarkMuted);
        }

        private void RenderSelectedCourseDetail(StudentEducationRecord edu, AgriCourseDefinition c)
        {
            bool passed = _coordinator!.University.IsCoursePassed(edu, c.CourseId);
            bool prereqOk = _coordinator.University.ArePrerequisitesMet(edu, c);
            bool enrolled = edu.Enrollments.Any(e => e.CourseId == c.CourseId && e.Status == CourseEnrollmentStatus.Enrolled);

            // Title + Peach status pill (exact match to Image 1 & 2!)
            var titleRow = FarmUiFactory.CreateHorizontalRow(_leftScrollContent!, "TitleRow", 8f, 34f);
            FarmUiFactory.CreateText(titleRow.transform, $"{c.CourseId} {c.Name}", 18, FontStyle.Bold, TextDark, TextAnchor.MiddleLeft, flexibleWidth: 1f);
            string badgeTxt = passed ? "ผ่านแล้ว" : (enrolled ? "กำลังศึกษา" : (prereqOk ? "เปิดรับสำหรับคุณ" : "ติดเงื่อนไข"));
            FarmUiFactory.CreatePill(titleRow.transform, badgeTxt, BgPeachBadge, BgPeachBadge, TextPeachBadge, fontSize: 11, height: 24f, paddingH: 10);

            FarmUiFactory.CreateText(_leftScrollContent!, $"{c.Level} ที่ มหาวิทยาลัยเกษตร / ออนไลน์", 12, FontStyle.Bold, TextDarkMuted);
            FarmUiFactory.CreateText(_leftScrollContent!, $"ภาควิชา {c.Department} — เรียนรู้ภาคทฤษฎีและปฏิบัติจริงเพื่อยกระดับประสิทธิภาพธุรกิจฟาร์มของคุณ", 12, FontStyle.Normal, TextDarkMuted);

            // Section 1: หลักสูตร
            var s1 = CreateWhiteSection(_leftScrollContent!, "หลักสูตร");
            AddLightKvRow(s1.transform, "ค่าธรรมเนียม", $"${c.Tuition:N0}", TextDark);
            AddLightKvRow(s1.transform, "หน่วยกิต", $"{c.Credits} หน่วยกิต", TextDark);
            AddLightKvRow(s1.transform, "วิชาบังคับก่อน", c.Prerequisites.Count == 0 ? "ไม่มี" : string.Join(", ", c.Prerequisites), prereqOk ? TextDark : BtnRed);
            AddLightKvRow(s1.transform, "นับเป็น", "หลักสูตรในประวัติการศึกษาเกษตร", TextDark);

            // Section 2: สอนเรื่อง
            var s2 = CreateWhiteSection(_leftScrollContent!, "สอนเรื่อง");
            AddLightKvRow(s2.transform, c.Department, $"โบนัส: {c.BenefitKey}", TextDark);
            FarmUiFactory.CreateProgressBar(s2.transform, passed ? 1.0f : 0.20f, passed ? FarmUiFactory.AccentGreen : DividerLight, 6f);
            if (c.RequiresPractical)
            {
                AddLightKvRow(s2.transform, "ฝึกปฏิบัติในฟาร์มจริง", c.PracticalEquipmentId, AccentOrange);
                FarmUiFactory.CreateProgressBar(s2.transform, 0.15f, DividerLight, 6f);
            }

            // Section 3: วิธีการทำงาน
            var s3 = CreateWhiteSection(_leftScrollContent!, "วิธีการทำงาน");
            FarmUiFactory.CreateText(s3.transform,
                $"สอบ: 60 จาก 100 คะแนนเพื่อผ่าน • การบ้าน: ปล่อยตามคาบเรียน ({c.RequiredClasses} ชิ้น) • ต้องเข้าเรียนครบ {c.RequiredClasses} คาบ" +
                (c.RequiresPractical ? $" และฝึกปฏิบัติด้วย {c.PracticalEquipmentId} ในฟาร์มจริง" : "") +
                " จึงจะมีสิทธิ์สอบปลายภาค",
                12, FontStyle.Normal, TextDarkMuted);

            // Section 4: ตารางเรียน
            var s4 = CreateWhiteSection(_leftScrollContent!, "ตารางเรียน");
            AddLightKvRow(s4.transform, "โหมด", "วิทยาเขต / ออนไลน์จากที่บ้าน", TextDark);
            AddLightKvRow(s4.transform, "ตารางเรียน", $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00–{c.EndHour:00}:00", TextDark);
            AddLightKvRow(s4.transform, "แต่ละคลาส", $"{Math.Max(1, c.EndHour - c.StartHour)} ชั่วโมง", TextDark);
            AddLightKvRow(s4.transform, "จำนวนคาบ", $"{c.RequiredClasses} คาบ", TextDark);
            AddLightKvRow(s4.transform, "สถานที่", "มหาวิทยาลัยเกษตร / คอมพิวเตอร์ที่บ้าน", TextDark);

            // Pinned Bottom Action Buttons (Exact RLO Blue + Orange buttons!)
            if (!passed && !enrolled)
            {
                var btnRow1 = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons!, "EnrollRow1", 8f, 38f);
                FarmUiFactory.CreateButton(btnRow1.transform, "สมัคร (วิทยาเขต)", BtnBlue, () =>
                {
                    bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.OnCampus, false, TimeHelper.CurrentDay, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) _activeTab = AgriUniTab.Enrolled;
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 38f, fontSize: 13, radius: 7);

                FarmUiFactory.CreateButton(btnRow1.transform, "สมัคร (ออนไลน์)", BtnTeal, () =>
                {
                    bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, false, TimeHelper.CurrentDay, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) _activeTab = AgriUniTab.Enrolled;
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 38f, fontSize: 13, radius: 7);

                var btnRow2 = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons!, "EnrollRow2", 8f, 36f);
                FarmUiFactory.CreateButton(btnRow2.transform, "กู้เรียน (Education Loan)", BtnOrange, () =>
                {
                    bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, true, TimeHelper.CurrentDay, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) _activeTab = AgriUniTab.Enrolled;
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 12, radius: 7);

                FarmUiFactory.CreateButton(btnRow2.transform, "ปิด", BtnOrange, () =>
                {
                    _selectedCourseId = null;
                    RefreshView();
                }, preferredWidth: 88f, preferredHeight: 36f, fontSize: 13, radius: 7);
            }
            else
            {
                var closeRow = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons!, "CloseRow", 8f, 36f);
                FarmUiFactory.CreateButton(closeRow.transform, "ปิด", BtnOrange, () =>
                {
                    _selectedCourseId = null;
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 36f, fontSize: 13, radius: 7);
            }

            FarmUiFactory.CreateText(_leftFooterButtons!, "คู่มือ: หลักสูตรเกษตรศาสตร์และทักษะฟาร์ม", 11, FontStyle.Normal, TextDarkMuted);
        }

        private void RenderSelectedEnrolledDetail(FarmSaveData save, AgriCourseDefinition c, StudentCourseEnrollment enr)
        {
            var edu = save.Education;

            // Title + Two Peach Pills ("กำลังศึกษา" + "X จาก Y คลาส") — exact RLO match!
            var titleRow = FarmUiFactory.CreateHorizontalRow(_leftScrollContent!, "EnrTitleRow", 6f, 34f);
            FarmUiFactory.CreateText(titleRow.transform, $"{c.CourseId} {c.Name}", 16, FontStyle.Bold, TextDark, TextAnchor.MiddleLeft, flexibleWidth: 1f);
            FarmUiFactory.CreatePill(titleRow.transform, "กำลังศึกษา", BgPeachBadge, BgPeachBadge, TextPeachBadge, fontSize: 10, height: 22f, paddingH: 8);
            FarmUiFactory.CreatePill(titleRow.transform, $"{enr.AttendanceHistory.Count} จาก {c.RequiredClasses} คลาส", BgPeachBadge, BgPeachBadge, TextPeachBadge, fontSize: 10, height: 22f, paddingH: 8);

            FarmUiFactory.CreateText(_leftScrollContent!,
                $"{(enr.LearningMethod == LearningMethod.OnCampus ? "เต็มเวลา ที่ มหาวิทยาลัยเกษตร" : "เรียนออนไลน์ ที่ คอมพิวเตอร์ที่บ้าน")}",
                12, FontStyle.Bold, TextDarkMuted);

            // Section 1: ชั้นเรียน
            var s1 = CreateWhiteSection(_leftScrollContent!, "ชั้นเรียน");
            AddLightKvRow(s1.transform, "ตั้งแต่", $"วันที่ {enr.EnrolledDay}", TextDark);
            float attRatio = c.RequiredClasses > 0 ? Math.Min(1f, (float)enr.AttendanceHistory.Count / c.RequiredClasses) : 1f;
            AddLightKvRow(s1.transform, "เข้าเรียนแล้ว", $"{enr.AttendanceHistory.Count} จาก {c.RequiredClasses} ({attRatio * 100f:F0}%)", attRatio >= 1f ? FarmUiFactory.AccentGreenDark : BtnRed);
            FarmUiFactory.CreateProgressBar(s1.transform, Math.Max(0.03f, attRatio), attRatio >= 1f ? FarmUiFactory.AccentGreen : BtnRed, 6f);
            AddLightKvRow(s1.transform, "คลาสทั้งหมด", $"{c.RequiredClasses}", TextDark);
            AddLightKvRow(s1.transform, "ตารางเรียน", $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00–{c.EndHour:00}:00", TextDark);

            // Section 2: การบ้าน
            var s2 = CreateWhiteSection(_leftScrollContent!, "การบ้าน");
            int hwDone = enr.Assignments.Count(a => a.IsSubmitted);
            int hwTotal = enr.Assignments.Count;
            float hwRatio = hwTotal > 0 ? (float)hwDone / hwTotal : 0f;
            AddLightKvRow(s2.transform, "เสร็จสิ้น", $"{hwDone} จาก {hwTotal}, มอบหมายแล้ว {hwTotal} รายการ", TextDark);
            FarmUiFactory.CreateProgressBar(s2.transform, Math.Max(0.03f, hwRatio), FarmUiFactory.AccentGreen, 6f);

            // Section 3: สิ่งที่คะแนนของคุณประกอบด้วย (Full RLO breakdown with individual progress bars!)
            var s3 = CreateWhiteSection(_leftScrollContent!, "สิ่งที่คะแนนของคุณประกอบด้วย");
            FarmUiFactory.CreateText(s3.transform,
                "การคาดการณ์ ไม่ใช่ผลลัพธ์ — คะแนนนี้จะเปลี่ยนไปเมื่อคุณเข้าชั้นเรียน ทำการบ้าน ฝึกปฏิบัติ หรือสอบกลางภาค",
                11, FontStyle.Normal, TextDarkMuted);

            float attPts = attRatio * 10f;
            float hwPts = (hwTotal > 0 ? enr.Assignments.Average(a => a.IsSubmitted ? a.EarnedScore : 0f) : 75f) * 0.20f;
            float prepPts = Math.Min(100f, 60f + enr.StudyPrepBonus) * 0.10f;
            float midPts = (enr.MidtermTaken ? enr.MidtermScore : 0f) * 0.20f;
            float finalEstPts = (enr.FinalExamTaken ? enr.FinalExamScore : 75f) * 0.30f;
            float pracPts = (!c.RequiresPractical || enr.PracticalCompleted) ? 10f : 0f;
            float estTotal = Math.Min(100f, attPts + hwPts + prepPts + midPts + finalEstPts + pracPts);

            AddLightKvRow(s3.transform, "คะแนนคาดการณ์", $"{estTotal:F0} จาก 100 ({(estTotal >= 60f ? "ผ่าน" : "ตก")})", estTotal >= 60f ? FarmUiFactory.AccentGreenDark : BtnRed);
            FarmUiFactory.CreateProgressBar(s3.transform, estTotal / 100f, estTotal >= 60f ? FarmUiFactory.AccentGreen : BtnRed, 6f);

            AddLightKvRow(s3.transform, "ชั้นเรียนที่เข้าร่วม", $"{attPts:F0} จาก 10", attPts >= 10f ? FarmUiFactory.AccentGreenDark : BtnRed);
            FarmUiFactory.CreateProgressBar(s3.transform, Math.Max(0.02f, attPts / 10f), attPts >= 10f ? FarmUiFactory.AccentGreen : DividerLight, 5f);

            AddLightKvRow(s3.transform, "การบ้านที่ทำแล้ว", $"{hwPts:F0} จาก 20", TextDark);
            FarmUiFactory.CreateProgressBar(s3.transform, Math.Max(0.02f, hwPts / 20f), hwPts >= 12f ? FarmUiFactory.AccentGreen : DividerLight, 5f);

            AddLightKvRow(s3.transform, "การทบทวนและเตรียมตัว", $"{prepPts:F0} จาก 10", TextDark);
            FarmUiFactory.CreateProgressBar(s3.transform, Math.Max(0.02f, prepPts / 10f), FarmUiFactory.AccentGreen, 5f);

            AddLightKvRow(s3.transform, "สอบกลางภาค", $"{midPts:F0} จาก 20", enr.MidtermTaken ? FarmUiFactory.AccentGreenDark : TextDarkMuted);
            FarmUiFactory.CreateProgressBar(s3.transform, Math.Max(0.02f, midPts / 20f), enr.MidtermTaken ? FarmUiFactory.AccentGreen : DividerLight, 5f);

            AddLightKvRow(s3.transform, "ฝึกปฏิบัติในฟาร์มจริง", $"{pracPts:F0} จาก 10", pracPts >= 10f ? FarmUiFactory.AccentGreenDark : AccentOrange);
            FarmUiFactory.CreateProgressBar(s3.transform, Math.Max(0.02f, pracPts / 10f), pracPts >= 10f ? FarmUiFactory.AccentGreen : DividerLight, 5f);

            FarmUiFactory.CreateText(s3.transform,
                "คอร์สเรียนนี้จะถูกประเมินเมื่อสอบปลายภาค ทำการบ้านทุกชิ้นที่เปิดอยู่ก่อนเวลานั้น มิฉะนั้นจะนับว่าไม่ได้ทำ",
                11, FontStyle.Normal, TextDarkMuted);

            // Section 4: การเงิน (exact match to RLO!)
            var s4 = CreateWhiteSection(_leftScrollContent!, "การเงิน");
            AddLightKvRow(s4.transform, "ชำระเงินแล้ว", $"${enr.TuitionPaid:N0}", TextDark);
            AddLightKvRow(s4.transform, "เงินกู้เพื่อการศึกษาคงเหลือ", $"${edu.OutstandingLoanBalance:N0}", edu.OutstandingLoanBalance > 0f ? AccentOrange : TextDark);
            AddLightKvRow(s4.transform, "งวดที่ชำระแล้ว", "1 จาก 1", TextDark);

            // Section 5: การสอบ (exact match to RLO!)
            var s5 = CreateWhiteSection(_leftScrollContent!, "การสอบ");
            FarmUiFactory.CreateText(s5.transform,
                $"ต้องเข้าเรียนครบ {c.RequiredClasses} คาบ" +
                (c.RequiresPractical ? $" และตรวจฝึกปฏิบัติด้วย {c.PracticalEquipmentId} ในฟาร์มจริง" : "") +
                $" จากนั้นสามารถเข้าสอบได้ที่ {(enr.LearningMethod == LearningMethod.OnCampus ? "มหาวิทยาลัยเกษตร (วิทยาเขต)" : "คอมพิวเตอร์ที่บ้าน (ออนไลน์)")} เกณฑ์ผ่าน 60 จาก 100 คะแนน",
                11, FontStyle.Normal, TextDarkMuted);

            // Bottom Action Buttons inside Left Card
            var r1 = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons!, "StudyAct1", 6f, 34f);
            FarmUiFactory.CreateButton(r1.transform, "เข้าเรียน", FarmUiFactory.AccentGreenDark, () =>
            {
                bool ok = _coordinator!.University.TryAttendScheduledClass(edu, c.CourseId, TimeHelper.CurrentDay, TimeHelper.CurrentHour, (int)TimeHelper.CurrentMinute, true, out var msg);
                ShowBanner(msg, !ok);
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, preferredWidth: -1f, preferredHeight: 34f, fontSize: 12, radius: 7);

            var pendingHw = enr.Assignments.FirstOrDefault(a => !a.IsSubmitted);
            FarmUiFactory.CreateButton(r1.transform, "ส่งการบ้าน", BtnBlue, () =>
            {
                if (pendingHw == null) return;
                bool ok = _coordinator!.University.TrySubmitAssignment(edu, c.CourseId, pendingHw.AssignmentId, TimeHelper.CurrentDay, 88f, out var msg);
                ShowBanner(msg, !ok);
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, preferredWidth: -1f, preferredHeight: 34f, fontSize: 12, interactable: pendingHw != null, radius: 7);

            if (c.RequiresPractical && !enr.PracticalCompleted)
            {
                FarmUiFactory.CreateButton(r1.transform, "ฝึกปฏิบัติ", BtnOrange, () =>
                {
                    bool ok = _coordinator!.University.TryCompletePracticalTraining(save, c.CourseId, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 96f, preferredHeight: 34f, fontSize: 12, radius: 7);
            }

            var r2 = FarmUiFactory.CreateHorizontalRow(_leftFooterButtons!, "StudyAct2", 6f, 34f);
            if (!enr.MidtermTaken)
            {
                FarmUiFactory.CreateButton(r2.transform, "สอบกลางภาค", FarmUiFactory.AccentPurple, () =>
                {
                    bool ok = _coordinator!.University.TryTakeExam(edu, c.CourseId, false, 85f, true, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 34f, fontSize: 12, radius: 7);
            }
            else
            {
                FarmUiFactory.CreateButton(r2.transform, "สอบปลายภาค", FarmUiFactory.AccentPurple, () =>
                {
                    bool ok = _coordinator!.University.TryTakeExam(edu, c.CourseId, true, 88f, true, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) _activeTab = AgriUniTab.Grades;
                    RefreshView();
                }, preferredWidth: -1f, preferredHeight: 34f, fontSize: 12, radius: 7);
            }

            FarmUiFactory.CreateButton(r2.transform, "ถอนตัว", BtnRed, () =>
            {
                bool ok = _coordinator!.University.TryWithdrawCourse(edu, c.CourseId, out var msg);
                ShowBanner(msg, !ok);
                _selectedCourseId = null;
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, preferredWidth: 88f, preferredHeight: 34f, fontSize: 12, radius: 7);

            FarmUiFactory.CreateButton(r2.transform, "ปิด", BtnOrange, () =>
            {
                _selectedCourseId = null;
                RefreshView();
            }, preferredWidth: 74f, preferredHeight: 34f, fontSize: 12, radius: 7);

            FarmUiFactory.CreateText(_leftFooterButtons!, "คู่มือ: หลักสูตรเกษตรศาสตร์และทักษะฟาร์ม", 11, FontStyle.Normal, TextDarkMuted);
        }

        private static GameObject CreateWhiteSection(Transform parent, string sectionTitle)
        {
            var box = FarmUiFactory.CreateRoundedPanel("Sec_" + sectionTitle, parent, BgLeftSection, null, radius: 8);
            var le = box.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.flexibleHeight = 0f;
            var vlg = box.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 10, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            FarmUiFactory.CreateText(box.transform, sectionTitle, 12, FontStyle.Bold, TextDarkMuted);
            var div = FarmUiFactory.CreatePanel("Div", box.transform, DividerLight);
            var dle = div.AddComponent<LayoutElement>();
            dle.preferredHeight = 1f;
            dle.minHeight = 1f;
            dle.flexibleHeight = 0f;
            return box;
        }

        private static void AddLightKvRow(Transform parent, string label, string value, Color valueColor)
        {
            var row = FarmUiFactory.CreateHorizontalRow(parent, "LKV_" + label, 6f, 20f);
            FarmUiFactory.CreateText(row.transform, label, 12, FontStyle.Normal, TextDarkMuted, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 20f);
            var vt = FarmUiFactory.CreateText(row.transform, value, 12, FontStyle.Bold, valueColor, TextAnchor.MiddleRight, preferredHeight: 20f);
            vt.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // ---------------- RIGHT TABLE & TABS ----------------
        private void RenderFilters()
        {
            ClearChildren(_filterBarContainer);
            if (_filterBarContainer == null || _activeTab != AgriUniTab.Courses) return;

            string statusLabel = _statusFilterIndex switch
            {
                1 => "เฉพาะวิชาที่เปิดลงทะเบียน ⌄",
                2 => "เฉพาะวิชาที่ผ่านแล้ว ⌄",
                _ => "เปิดหรือไม่เปิด ⌄"
            };

            var depts = _coordinator!.Config.Courses.Select(c => c.Department).Distinct().ToList();
            string deptLabel = _deptFilterIndex == 0 || _deptFilterIndex > depts.Count
                ? "ทุกภาควิชา ⌄"
                : $"{depts[_deptFilterIndex - 1]} ⌄";

            FarmUiFactory.CreateButton(_filterBarContainer, statusLabel, BgFilterPill, () =>
            {
                _statusFilterIndex = (_statusFilterIndex + 1) % 3;
                RefreshView();
            }, preferredWidth: 220f, preferredHeight: 36f, fontSize: 13, textColor: TextDark, radius: 6);

            FarmUiFactory.CreateButton(_filterBarContainer, deptLabel, BgFilterPill, () =>
            {
                _deptFilterIndex = (_deptFilterIndex + 1) % (depts.Count + 1);
                RefreshView();
            }, preferredWidth: 230f, preferredHeight: 36f, fontSize: 13, textColor: TextDark, radius: 6);
        }

        private void RenderFolderTabs()
        {
            ClearChildren(_tabStripContainer);
            if (_tabStripContainer == null) return;

            AddFolderTab("หลักสูตร", AgriUniTab.Courses, 118f);
            AddFolderTab("กำลังเรียน", AgriUniTab.Enrolled, 118f);
            AddFolderTab("ผลการเรียน", AgriUniTab.Grades, 118f);
            AddFolderTab("ปริญญา", AgriUniTab.Degrees, 110f);
            AddFolderTab("ทุนและเงินกู้", AgriUniTab.FinancialAid, 128f);
        }

        private void AddFolderTab(string label, AgriUniTab tab, float width)
        {
            bool active = _activeTab == tab;
            FarmUiFactory.CreateButton(
                _tabStripContainer!,
                label,
                active ? BgTabActive : BgTabInactive,
                () => { _activeTab = tab; _selectedCourseId = null; _bannerMessage = string.Empty; RefreshView(); },
                preferredWidth: width,
                preferredHeight: 40f,
                fontSize: 14,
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

        private void AddRowCell(Transform row, string text, float width, Color color, FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = FarmUiFactory.CreateText(row, text, 13, style, color, align, preferredHeight: 36f);
            var le = t.GetComponent<LayoutElement>();
            if (width > 0f) { le.preferredWidth = width; le.minWidth = width; le.flexibleWidth = 0f; }
            else { le.flexibleWidth = 1f; }
        }

        private void RenderCoursesTable(StudentEducationRecord edu)
        {
            AddHeaderCol("หลักสูตร", 235f);
            AddHeaderCol("ประเภท", 115f);
            AddHeaderCol("สถานที่", 135f);
            AddHeaderCol("ชั้นเรียน", 65f, TextAnchor.MiddleCenter);
            AddHeaderCol("ตารางเรียน", 140f);
            AddHeaderCol("หน่วยกิต", 68f, TextAnchor.MiddleCenter);
            AddHeaderCol("ค่าธรรมเนียม", 98f, TextAnchor.MiddleRight);
            AddHeaderCol("สอนเรื่อง", -1f);
            AddHeaderCol("สถานะ", 88f, TextAnchor.MiddleRight);

            var depts = _coordinator!.Config.Courses.Select(c => c.Department).Distinct().ToList();
            string? filterDept = _deptFilterIndex > 0 && _deptFilterIndex <= depts.Count ? depts[_deptFilterIndex - 1] : null;

            int rowIdx = 0;
            foreach (var c in _coordinator.Config.Courses)
            {
                if (filterDept != null && !string.Equals(c.Department, filterDept, StringComparison.OrdinalIgnoreCase))
                    continue;

                bool passed = _coordinator.University.IsCoursePassed(edu, c.CourseId);
                bool prereqOk = _coordinator.University.ArePrerequisitesMet(edu, c);
                bool enrolled = edu.Enrollments.Any(e => e.CourseId == c.CourseId && e.Status == CourseEnrollmentStatus.Enrolled);

                if (_statusFilterIndex == 1 && (passed || !prereqOk)) continue;
                if (_statusFilterIndex == 2 && !passed) continue;

                bool isSelected = string.Equals(_selectedCourseId, c.CourseId, StringComparison.OrdinalIgnoreCase);
                string statusText = passed ? "ผ่านแล้ว" : (enrolled ? "กำลังเรียน" : (prereqOk ? "เปิด" : "ล็อก"));

                Color rowBgCol = isSelected ? BgRowSelected : ((rowIdx++ % 2 == 0) ? BgRowEven : BgRowOdd);
                Color mainTextCol = isSelected ? TextDark : Color.white;
                Color subTextCol = isSelected ? TextDarkMuted : new Color(0.84f, 0.88f, 0.92f);
                Color statusCol = isSelected ? TextDark : (passed ? FarmUiFactory.TextSuccess : (enrolled ? FarmUiFactory.AccentCyan : (prereqOk ? Color.white : FarmUiFactory.TextWarn)));

                var rowBg = FarmUiFactory.CreateRoundedPanel("Row_" + c.CourseId, _tableContentContainer!, rowBgCol, null, radius: 6);
                var rowLe = rowBg.AddComponent<LayoutElement>();
                rowLe.preferredHeight = 46f;
                rowLe.minHeight = 46f;
                rowLe.flexibleHeight = 0f;
                var hlg = rowBg.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 0, 0);
                hlg.spacing = 8f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                var rowBtn = rowBg.AddComponent<Button>();
                rowBtn.targetGraphic = rowBg.GetComponent<Image>();
                string cid = c.CourseId;
                rowBtn.onClick.AddListener(() =>
                {
                    _selectedCourseId = cid;
                    RefreshView();
                });

                AddRowCell(rowBg.transform, $"{c.CourseId} — {c.Name}", 235f, mainTextCol, FontStyle.Bold);
                AddRowCell(rowBg.transform, c.Level, 115f, subTextCol);
                AddRowCell(rowBg.transform, "วิทยาเขต / ออนไลน์", 135f, subTextCol);
                AddRowCell(rowBg.transform, c.RequiredClasses.ToString(), 65f, mainTextCol, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(rowBg.transform, $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00", 140f, mainTextCol);
                AddRowCell(rowBg.transform, c.Credits.ToString(), 68f, mainTextCol, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(rowBg.transform, $"${c.Tuition:N0}", 98f, mainTextCol, FontStyle.Bold, TextAnchor.MiddleRight);
                AddRowCell(rowBg.transform, c.Department, -1f, subTextCol);
                AddRowCell(rowBg.transform, statusText, 88f, statusCol, FontStyle.Bold, TextAnchor.MiddleRight);
            }
        }

        private void RenderEnrolledTable(FarmSaveData save)
        {
            var edu = save.Education;
            AddHeaderCol("หลักสูตร", 280f);
            AddHeaderCol("โหมด", 120f);
            AddHeaderCol("ตารางเรียน", 150f);
            AddHeaderCol("เข้าเรียนแล้ว", 110f, TextAnchor.MiddleCenter);
            AddHeaderCol("การบ้าน", 100f, TextAnchor.MiddleCenter);
            AddHeaderCol("ชำระเงินแล้ว", 110f, TextAnchor.MiddleRight);
            AddHeaderCol("สถานะ", -1f, TextAnchor.MiddleRight);

            var active = edu.Enrollments.Where(e => e.Status == CourseEnrollmentStatus.Enrolled).ToList();
            if (active.Count == 0)
            {
                var empty = FarmUiFactory.CreatePanel("EmptyEnr", _tableContentContainer!, BgRowEven);
                empty.AddComponent<LayoutElement>().preferredHeight = 56f;
                FarmUiFactory.CreateText(empty.transform, "ยังไม่มีวิชาที่ลงทะเบียนเรียน — เลือกวิชาในแท็บ 'หลักสูตร' เพื่อสมัครเรียน", 14, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
                return;
            }

            // Auto-select first enrolled course if none selected (just like RLO Image 3!)
            if (string.IsNullOrEmpty(_selectedCourseId) || !active.Any(a => a.CourseId == _selectedCourseId))
            {
                _selectedCourseId = active[0].CourseId;
                RenderLeftInspector(save, _coordinator!.EducationAdapter);
            }

            int idx = 0;
            foreach (var enr in active)
            {
                var c = _coordinator!.Config.GetCourse(enr.CourseId);
                if (c == null) continue;

                bool isSelected = string.Equals(_selectedCourseId, c.CourseId, StringComparison.OrdinalIgnoreCase);
                Color rowBgCol = isSelected ? BgRowSelected : ((idx++ % 2 == 0) ? BgRowEven : BgRowOdd);
                Color txtCol = isSelected ? TextDark : Color.white;

                var row = FarmUiFactory.CreateRoundedPanel("Enr_" + c.CourseId, _tableContentContainer!, rowBgCol, null, radius: 6);
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 48f;
                le.minHeight = 48f;
                le.flexibleHeight = 0f;
                var hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 0, 0);
                hlg.spacing = 8f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                var btn = row.AddComponent<Button>();
                btn.targetGraphic = row.GetComponent<Image>();
                string cid = c.CourseId;
                btn.onClick.AddListener(() => { _selectedCourseId = cid; RefreshView(); });

                AddRowCell(row.transform, $"{c.CourseId} — {c.Name}", 280f, txtCol, FontStyle.Bold);
                AddRowCell(row.transform, enr.LearningMethod == LearningMethod.OnCampus ? "วิทยาเขต" : "ออนไลน์", 120f, txtCol);
                AddRowCell(row.transform, $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00", 150f, txtCol);
                AddRowCell(row.transform, $"{enr.AttendanceHistory.Count} จาก {c.RequiredClasses}", 110f, txtCol, FontStyle.Bold, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"{enr.Assignments.Count(a => a.IsSubmitted)} จาก {enr.Assignments.Count}", 100f, txtCol, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"${enr.TuitionPaid:N0}", 110f, txtCol, FontStyle.Bold, TextAnchor.MiddleRight);
                AddRowCell(row.transform, "กำลังศึกษา", -1f, isSelected ? TextDark : FarmUiFactory.AccentCyan, FontStyle.Bold, TextAnchor.MiddleRight);
            }
        }

        private void RenderGradesTable(StudentEducationRecord edu)
        {
            AddHeaderCol("หลักสูตร", 290f);
            AddHeaderCol("ประเภท", 115f);
            AddHeaderCol("เกรด", 80f, TextAnchor.MiddleCenter);
            AddHeaderCol("คะแนน", 95f, TextAnchor.MiddleCenter);
            AddHeaderCol("หน่วยกิต", 85f, TextAnchor.MiddleCenter);
            AddHeaderCol("ชำระเงินแล้ว", 110f, TextAnchor.MiddleRight);
            AddHeaderCol("สถานะ", -1f, TextAnchor.MiddleRight);

            var graded = edu.Enrollments.Where(e => e.Status != CourseEnrollmentStatus.Enrolled).ToList();
            if (graded.Count == 0)
            {
                var empty = FarmUiFactory.CreatePanel("EmptyGrades", _tableContentContainer!, BgRowEven);
                empty.AddComponent<LayoutElement>().preferredHeight = 56f;
                FarmUiFactory.CreateText(empty.transform, "ยังไม่มีอะไรที่เรียนจบ", 14, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
                return;
            }

            int idx = 0;
            foreach (var enr in graded)
            {
                var c = _coordinator!.Config.GetCourse(enr.CourseId);
                bool passed = enr.Status == CourseEnrollmentStatus.Passed;
                var row = FarmUiFactory.CreateRoundedPanel("Gr_" + enr.CourseId, _tableContentContainer!, (idx++ % 2 == 0) ? BgRowEven : BgRowOdd, null, radius: 6);
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 48f;
                le.minHeight = 48f;
                le.flexibleHeight = 0f;
                var hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 0, 0);
                hlg.spacing = 8f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                AddRowCell(row.transform, $"{enr.CourseId} — {c?.Name ?? enr.CourseId}", 290f, Color.white, FontStyle.Bold);
                AddRowCell(row.transform, c?.Level ?? "-", 115f, new Color(0.84f, 0.88f, 0.92f));
                AddRowCell(row.transform, enr.LetterGrade, 80f, passed ? FarmUiFactory.TextSuccess : BtnRed, FontStyle.Bold, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"{enr.FinalNumericScore:F1}%", 95f, Color.white, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, enr.CreditsEarned.ToString(), 85f, Color.white, FontStyle.Normal, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, $"${enr.TuitionPaid:N0}", 110f, Color.white, FontStyle.Bold, TextAnchor.MiddleRight);

                if (!passed)
                {
                    FarmUiFactory.CreateButton(row.transform, "ลงทะเบียนสอบซ่อม", BtnOrange, () =>
                    {
                        bool ok = _coordinator.University.TryEnrollCourse(edu, enr.CourseId, enr.LearningMethod, false, TimeHelper.CurrentDay, out var msg);
                        ShowBanner(msg, !ok);
                        _saveManager!.SaveToCurrentGame();
                        RefreshView();
                    }, preferredWidth: 150f, preferredHeight: 32f, fontSize: 12);
                }
                else
                {
                    AddRowCell(row.transform, "ผ่านแล้ว", -1f, FarmUiFactory.TextSuccess, FontStyle.Bold, TextAnchor.MiddleRight);
                }
            }
        }

        private void RenderDegreesTable(StudentEducationRecord edu)
        {
            AddHeaderCol("ชื่อหลักสูตรปริญญาตรี", 290f);
            AddHeaderCol("ความคืบหน้า", 120f, TextAnchor.MiddleCenter);
            AddHeaderCol("สิทธิประโยชน์ต่อธุรกิจฟาร์ม", -1f);
            AddHeaderCol("รับปริญญา", 145f, TextAnchor.MiddleRight);

            int idx = 0;
            foreach (var deg in _coordinator!.Config.Degrees)
            {
                bool earned = edu.EarnedDegreeIds.Contains(deg.DegreeId);
                int done = deg.RequiredCourseIds.Count(id => _coordinator.University.IsCoursePassed(edu, id));

                var row = FarmUiFactory.CreateRoundedPanel("Deg_" + deg.DegreeId, _tableContentContainer!, (idx++ % 2 == 0) ? BgRowEven : BgRowOdd, null, radius: 6);
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 56f;
                le.minHeight = 56f;
                le.flexibleHeight = 0f;
                var hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 0, 0);
                hlg.spacing = 8f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                AddRowCell(row.transform, deg.DisplayName, 290f, earned ? FarmUiFactory.TextSuccess : Color.white, FontStyle.Bold);
                AddRowCell(row.transform, $"{done}/{deg.RequiredCourseIds.Count} วิชา", 120f, FarmUiFactory.AccentCyan, FontStyle.Bold, TextAnchor.MiddleCenter);
                AddRowCell(row.transform, deg.GraduationBenefit, -1f, new Color(0.86f, 0.90f, 0.94f));

                FarmUiFactory.CreateButton(row.transform, earned ? "สำเร็จการศึกษา ✓" : "ยื่นจบ ($1,500)", earned ? FarmUiFactory.AccentGreenDark : BtnBlue, () =>
                {
                    bool ok = _coordinator.University.TryGraduateDegree(edu, deg.DegreeId, TimeHelper.CurrentDay, out var msg);
                    ShowBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                }, preferredWidth: 140f, preferredHeight: 34f, fontSize: 12, interactable: !earned);
            }
        }

        private void RenderFinancialAidTable(StudentEducationRecord edu)
        {
            AddHeaderCol("รายการด้านการเงินการศึกษา", 340f);
            AddHeaderCol("รายละเอียด / ยอดคงเหลือ", -1f);

            var cfg = _coordinator!.Config.EducationSettings;
            var rows = new (string K, string V)[]
            {
                ("ค่าธรรมเนียมการศึกษาที่ชำระแล้วทั้งหมด", $"${edu.TotalTuitionPaid:N0}"),
                ("ยอดหนี้เงินกู้เพื่อการศึกษาคงเหลือ", $"${edu.OutstandingLoanBalance:N0} (ดอกเบี้ย {cfg.LoanInterestRate * 100f:F0}%, ผ่อนอัตโนมัติ ${cfg.LoanDailyRepayment:N0}/วัน)"),
                ("ทุนการศึกษา Merit Scholarship ที่ได้รับ", $"{edu.ScholarshipsAwardedCount} ครั้ง (ลดค่าเทอม {cfg.ScholarshipDiscountRatio * 100f:F0}% เมื่อ GPA ≥ {cfg.ScholarshipGpaThreshold:F1})"),
                ("ค่าธรรมเนียมสอบซ่อม (Retake)", $"{cfg.RetakeFeeRatio * 100f:F0}% ของค่าลงทะเบียนวิชา"),
                ("ค่าธรรมเนียมรับปริญญา", $"${cfg.GraduationFee:N0}")
            };

            int idx = 0;
            foreach (var (k, v) in rows)
            {
                var row = FarmUiFactory.CreateRoundedPanel("Fin_" + idx, _tableContentContainer!, (idx++ % 2 == 0) ? BgRowEven : BgRowOdd, null, radius: 6);
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 48f;
                le.minHeight = 48f;
                le.flexibleHeight = 0f;
                var hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 0, 0);
                hlg.spacing = 12f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                AddRowCell(row.transform, k, 340f, Color.white, FontStyle.Bold);
                AddRowCell(row.transform, v, -1f, FarmUiFactory.TextGold);
            }
        }

        private static string GetThaiDayName(int dow) => dow switch
        {
            1 => "วันจันทร์",
            2 => "วันอังคาร",
            3 => "วันพุธ",
            4 => "วันพฤหัสบดี",
            5 => "วันศุกร์",
            6 => "วันเสาร์",
            _ => "วันอาทิตย์"
        };

        private static string GetThaiDayShort(int dow) => dow switch
        {
            1 => "จ.",
            2 => "อ.",
            3 => "พ.",
            4 => "พฤ.",
            5 => "ศ.",
            6 => "ส.",
            _ => "อา."
        };
    }
}
