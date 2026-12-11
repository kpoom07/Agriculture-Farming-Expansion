#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Core;
using AgricultureExpansion.Education;
using AgricultureExpansion.Models;
using AgricultureExpansion.UI.RloClone;
using AgricultureExpansion.Utilities;
using Localizor;
using UI.Smartphone;
using UnityEngine;
using UnityEngine.InputSystem;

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
    /// Agricultural University App ("มหาวิทยาลัยเกษตร") built directly on Real Life Overhaul's
    /// exact Campus (วิทยาลัย) UI architecture: clones Big Ambitions' native MyEmployees via
    /// RloAppShell + RloInfoBox + RloDataTable + RloFilterDrop + RloPhoneApp.
    /// Appears natively on both the HUD BizPhone and FullMenu's Top App Bar (Topbar/AppButtons).
    /// </summary>
    public sealed class AgriUniversityPhoneApp : MonoBehaviour
    {
        public const string AppId = "AgriUniApp";

        private static readonly string[] TabLabels =
        {
            "หลักสูตร", "กำลังเรียน", "ผลการเรียน", "ปริญญา", "ทุนและเงินกู้"
        };

        private static readonly RloTableSpec CoursesSpec = new RloTableSpec("Campus", "Courses")
            .Column("หลักสูตร", 460f, RloTableSort.Text, flexible: true)
            .Column("ประเภท", 200f, RloTableSort.Text)
            .Column("สถานที่", 220f, RloTableSort.Text)
            .Column("ชั้นเรียน", 120f, RloTableSort.Number, right: true)
            .Column("ตารางเรียน", 220f, RloTableSort.Text)
            .Column("หน่วยกิต", 120f, RloTableSort.Number, right: true)
            .Column("ค่าธรรมเนียม", 180f, RloTableSort.Money, right: true)
            .Column("สอนเรื่อง", 260f, RloTableSort.Text)
            .Column("สถานะ", 180f, RloTableSort.Text, right: true)
            .Filter("เปิดหรือไม่เปิด", new[] { "เปิดรับสำหรับคุณ", "กำลังศึกษา", "ผ่านแล้ว", "ติดเงื่อนไข" })
            .Filter("ทุกภาควิชา")
            .Empty("ไม่พบหลักสูตรที่ตรงกับตัวกรอง");

        private static readonly RloTableSpec EnrolledSpec = new RloTableSpec("Campus", "Enrolled")
            .Column("หลักสูตร", 520f, RloTableSort.Text, flexible: true)
            .Column("โหมด", 220f, RloTableSort.Text)
            .Column("ตารางเรียน", 260f, RloTableSort.Text)
            .Column("เข้าเรียนแล้ว", 200f, RloTableSort.Number, right: true)
            .Column("การบ้าน", 180f, RloTableSort.Number, right: true)
            .Column("ชำระเงินแล้ว", 200f, RloTableSort.Money, right: true)
            .Column("สถานะ", 200f, RloTableSort.Text, right: true)
            .Empty("ยังไม่มีวิชาที่ลงทะเบียนเรียน — เลือกวิชาในแท็บ 'หลักสูตร' เพื่อสมัครเรียน");

        private static readonly RloTableSpec GradesSpec = new RloTableSpec("Campus", "Grades")
            .Column("หลักสูตร", 540f, RloTableSort.Text, flexible: true)
            .Column("ประเภท", 220f, RloTableSort.Text)
            .Column("เกรด", 150f, RloTableSort.Text, right: true)
            .Column("คะแนน", 170f, RloTableSort.Number, right: true)
            .Column("หน่วยกิต", 160f, RloTableSort.Number, right: true)
            .Column("ชำระเงินแล้ว", 200f, RloTableSort.Money, right: true)
            .Column("สถานะ", 220f, RloTableSort.Text, right: true)
            .Empty("ยังไม่มีอะไรที่เรียนจบ");

        private static readonly RloTableSpec DegreesSpec = new RloTableSpec("Campus", "Degrees")
            .Column("ชื่อหลักสูตรปริญญาตรี", 520f, RloTableSort.Text, flexible: true)
            .Column("ความคืบหน้า", 220f, RloTableSort.Number, right: true)
            .Column("สิทธิประโยชน์ต่อธุรกิจฟาร์ม", 640f, RloTableSort.Text)
            .Column("สถานะ", 240f, RloTableSort.Text, right: true)
            .Empty("ยังไม่มีหลักสูตรปริญญา");

        private static readonly RloTableSpec FinancialSpec = new RloTableSpec("Campus", "Financial")
            .Column("รายการด้านการเงินการศึกษา", 680f, RloTableSort.Text, flexible: true)
            .Column("รายละเอียด / ยอดคงเหลือ", 780f, RloTableSort.None, right: true)
            .Empty("ไม่มีข้อมูลการเงินการศึกษา");

        private FarmSimulationCoordinator? _coordinator;
        private FarmSaveManager? _saveManager;

        private RloPhoneApp? _phoneApp;
        private RloAppShell? _shell;
        private RloDataTable? _table;
        private readonly List<RloTableRow> _rows = new(64);
        private readonly List<RloTableRow> _pool = new(64);

        private AgriUniTab _activeTab = AgriUniTab.Courses;
        private string? _pickedId;
        private string _statusMessage = string.Empty;
        private bool _statusIsError;
        private float _nextInstallCheck;
        private bool _writing;

        public bool IsOpen => _phoneApp != null && _phoneApp.Showing;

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

            string lbl = ModLoc.Get("agrifarm.uni.app_button");
            var icon = FarmIconGenerator.GetOrCreateUniversitySprite();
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
            _phoneApp?.SetTitle(ModLoc.Get("agrifarm.uni.app_button"));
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
                        UpdateBadge();
                }

                var kb = Keyboard.current;
                if (kb != null && kb.f10Key.wasPressedThisFrame)
                {
                    if (!GameManager.ShouldBlockKeyboardShortcuts() && !GameManager.HasInputSelected())
                        ToggleWindow();
                }
            }
            catch { }
        }

        private GameObject? BuildPanel(FullMenu menu, Transform dormant)
        {
            _shell = RloAppShell.Make(menu, dormant, AppId, RloLookRules.CampusAccent);
            _table = RloDataTable.On(_shell, "Campus");
            if (_shell == null || _table == null || !_shell.SetTabCount(TabLabels.Length) || !_shell.SetColumns(CoursesSpec))
                return null;

            _table.Money = amount => $"${amount:N0}";
            _table.SelectionLost = () =>
            {
                _pickedId = null;
                RefreshView();
            };
            _table.onRowSelected.AddListener(row => RloUiClone.Safe(() => OnRowClicked(row)));

            for (int i = 0; i < TabLabels.Length; i++)
            {
                int tabIdx = i;
                RloUiClone.Words(_shell.TabLabels[i], TabLabels[i]);
                RloUiClone.Rewire(_shell.Tabs[i], () =>
                {
                    _activeTab = (AgriUniTab)tabIdx;
                    _pickedId = null;
                    _statusMessage = string.Empty;
                    RefreshView();
                });
            }
            return _shell.Root;
        }

        private void OnOpened()
        {
            RefreshView();
        }

        private void OnClosed()
        {
            _statusMessage = string.Empty;
        }

        private void UpdateBadge()
        {
            if (_phoneApp == null || _saveManager == null) return;
            int pendingHw = _saveManager.CurrentData.Education.Enrollments
                .Where(e => e.Status == CourseEnrollmentStatus.Enrolled)
                .Sum(e => e.Assignments.Count(a => !a.IsSubmitted));
            _phoneApp.SetBadge(pendingHw);
        }

        public void ToggleWindow()
        {
            if (_phoneApp == null) return;
            if (IsOpen) _phoneApp.Close();
            else _phoneApp.Open();
        }

        public void OpenToTab(AgriUniTab tab)
        {
            _activeTab = tab;
            _pickedId = null;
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
            _pickedId = row.Id;
            RefreshView();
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
            UpdateBadge();
            if (!IsOpen || _shell == null || _table == null || _writing || _coordinator == null || _saveManager == null)
                return;

            _writing = true;
            try
            {
                for (int i = 0; i < _rows.Count; i++) _pool.Add(_rows[i]);
                _rows.Clear();

                var save = _saveManager.CurrentData;
                var edu = save.Education;
                var adapter = _coordinator.EducationAdapter;

                int enrolledCount = edu.Enrollments.Count(e => e.Status == CourseEnrollmentStatus.Enrolled);
                int passedCount = edu.Enrollments.Count(e => e.Status == CourseEnrollmentStatus.Passed);

                _shell.ShowTab((int)_activeTab);
                RloUiClone.Words(_shell.Header, $"มหาวิทยาลัยเกษตร: กำลังเรียน {enrolledCount}, ผ่านแล้ว {passedCount}");

                // Auto-select first enrolled course on Enrolled tab (just like RLO Campus!)
                if (_activeTab == AgriUniTab.Enrolled && string.IsNullOrEmpty(_pickedId))
                {
                    var firstEnr = edu.Enrollments.FirstOrDefault(e => e.Status == CourseEnrollmentStatus.Enrolled);
                    if (firstEnr != null) _pickedId = "enr:" + firstEnr.CourseId;
                }

                RloInfoBox box = _shell.Box;
                box.Clear();

                if (!string.IsNullOrEmpty(_statusMessage))
                {
                    box.Line(_statusMessage, _statusIsError ? RloCellTone.Red : RloCellTone.Green);
                }

                WriteLeftInspector(box, save, adapter);
                box.Done();

                RloTableSpec spec;
                switch (_activeTab)
                {
                    case AgriUniTab.Enrolled:
                        spec = EnrolledSpec;
                        BuildEnrolledRows(edu);
                        break;
                    case AgriUniTab.Grades:
                        spec = GradesSpec;
                        BuildGradesRows(edu);
                        break;
                    case AgriUniTab.Degrees:
                        spec = DegreesSpec;
                        BuildDegreesRows(edu);
                        break;
                    case AgriUniTab.FinancialAid:
                        spec = FinancialSpec;
                        BuildFinancialRows(edu);
                        break;
                    default:
                        spec = CoursesSpec;
                        BuildCoursesRows(edu);
                        break;
                }

                _table.Show(spec, _rows, _pickedId);
            }
            finally
            {
                _writing = false;
            }
        }

        // ---------------- LEFT WHITE INSPECTOR CARD (EXACT RLO CAMPUS INFOBOX) ----------------

        private void WriteLeftInspector(RloInfoBox box, FarmSaveData save, IEducationAdapter adapter)
        {
            var edu = save.Education;

            if (!string.IsNullOrEmpty(_pickedId))
            {
                if (_pickedId!.StartsWith("course:", StringComparison.Ordinal))
                {
                    var c = _coordinator!.Config.GetCourse(_pickedId.Substring(7));
                    if (c != null) { WriteCourseDetail(box, edu, c); return; }
                }
                else if (_pickedId.StartsWith("enr:", StringComparison.Ordinal))
                {
                    string cid = _pickedId.Substring(4);
                    var c = _coordinator!.Config.GetCourse(cid);
                    var enr = edu.Enrollments.FirstOrDefault(e => e.CourseId == cid && e.Status == CourseEnrollmentStatus.Enrolled);
                    if (c != null && enr != null) { WriteEnrolledDetail(box, save, c, enr); return; }
                }
                else if (_pickedId.StartsWith("grade:", StringComparison.Ordinal))
                {
                    string cid = _pickedId.Substring(6);
                    var c = _coordinator!.Config.GetCourse(cid);
                    var enr = edu.Enrollments.FirstOrDefault(e => e.CourseId == cid && e.Status != CourseEnrollmentStatus.Enrolled);
                    if (enr != null) { WriteGradeDetail(box, edu, c, enr); return; }
                }
                else if (_pickedId.StartsWith("deg:", StringComparison.Ordinal))
                {
                    string did = _pickedId.Substring(4);
                    var deg = _coordinator!.Config.Degrees.FirstOrDefault(d => d.DegreeId == did);
                    if (deg != null) { WriteDegreeDetail(box, edu, deg); return; }
                }
            }

            string heading = _activeTab switch
            {
                AgriUniTab.Courses => "หลักสูตรเกษตรศาสตร์",
                AgriUniTab.Enrolled => "กำลังเรียน",
                AgriUniTab.Grades => "ผลการเรียน",
                AgriUniTab.Degrees => "หลักสูตรปริญญาตรี",
                _ => "ทุนการศึกษาและเงินกู้"
            };

            box.Header(heading);
            box.Note("คลิกเลือกวิชาในตารางด้านขวาเพื่อดูรายละเอียดหลักสูตร ตารางเรียน ค่าธรรมเนียม เงื่อนไขการสอบ และลงทะเบียนเรียน");

            box.SectionWords("ตอนนี้");
            box.RowWords("วิทยาเขต (Campus)", adapter.IsPlayerAtUniversityCampus ? "อยู่ที่มหาวิทยาลัย" : "อยู่นอกวิทยาเขต",
                adapter.IsPlayerAtUniversityCampus ? RloCellTone.Green : RloCellTone.Plain);
            box.RowWords("คอมพิวเตอร์ที่บ้าน", adapter.IsPlayerAtHomeComputer ? "อยู่หน้าคอมพิวเตอร์" : "ไม่มีคอมใกล้เคียง",
                adapter.IsPlayerAtHomeComputer ? RloCellTone.Green : RloCellTone.Plain);
            box.RowWords("เกรดเฉลี่ยสะสม (GPA)", $"{edu.CumulativeGpa:F2}");
            box.RowWords("หน่วยกิตสะสม", $"{edu.TotalCreditsEarned}");
            box.RowWords("ปริญญาที่ได้รับ", $"{edu.EarnedDegreeIds.Count} / {_coordinator!.Config.Degrees.Count}");
            box.RowWords("หนี้กู้ยืมเพื่อการศึกษา", $"${edu.OutstandingLoanBalance:N0}",
                edu.OutstandingLoanBalance > 0f ? RloCellTone.Yellow : RloCellTone.Plain);

            box.GuideLink("หลักสูตรเกษตรศาสตร์และทักษะฟาร์ม [F10]");
        }

        private void WriteCourseDetail(RloInfoBox box, StudentEducationRecord edu, AgriCourseDefinition c)
        {
            bool passed = _coordinator!.University.IsCoursePassed(edu, c.CourseId);
            bool prereqOk = _coordinator.University.ArePrerequisitesMet(edu, c);
            bool enrolled = edu.Enrollments.Any(e => e.CourseId == c.CourseId && e.Status == CourseEnrollmentStatus.Enrolled);

            box.Header($"{c.CourseId} {c.Name}");
            if (passed) box.Chip("ผ่านแล้ว", RloCellTone.Green);
            else if (enrolled) box.Chip("กำลังศึกษา", RloCellTone.Plain);
            else if (prereqOk) box.Chip("เปิดรับสำหรับคุณ", RloCellTone.Plain);
            else box.Chip("ติดเงื่อนไข", RloCellTone.Red);

            box.Subtitle($"{c.Level} ที่ มหาวิทยาลัยเกษตร / ออนไลน์");
            box.Note($"ภาควิชา {c.Department} — เรียนรู้ภาคทฤษฎีและปฏิบัติจริงเพื่อยกระดับประสิทธิภาพธุรกิจฟาร์มของคุณ");

            box.SectionWords("หลักสูตร");
            box.RowWords("ค่าธรรมเนียม", $"${c.Tuition:N0}");
            box.RowWords("หน่วยกิต", $"{c.Credits} หน่วยกิต");
            box.RowWords("วิชาบังคับก่อน", c.Prerequisites.Count == 0 ? "ไม่มี" : string.Join(", ", c.Prerequisites),
                prereqOk ? RloCellTone.Plain : RloCellTone.Red);
            box.RowWords("นับเป็น", "หลักสูตรในประวัติการศึกษาเกษตร");

            box.SectionWords("สอนเรื่อง");
            box.MeterWords(c.Department, passed ? 1.0f : 0.2f, $"โบนัส: {c.BenefitKey}",
                passed ? RloCellTone.Green : RloCellTone.Plain);
            if (c.RequiresPractical)
            {
                box.MeterWords("ฝึกปฏิบัติในฟาร์มจริง", 0.15f, c.PracticalEquipmentId, RloCellTone.Yellow);
            }

            box.SectionWords("วิธีการทำงาน");
            box.Note($"สอบ: 60 จาก 100 คะแนนเพื่อผ่าน • การบ้าน: ปล่อยตามคาบเรียน ({c.RequiredClasses} ชิ้น) • ต้องเข้าเรียนครบ {c.RequiredClasses} คาบ" +
                (c.RequiresPractical ? $" และฝึกปฏิบัติด้วย {c.PracticalEquipmentId} ในฟาร์มจริง" : "") +
                " จึงจะมีสิทธิ์สอบปลายภาค");

            box.SectionWords("ตารางเรียน");
            box.RowWords("โหมด", "วิทยาเขต / ออนไลน์จากที่บ้าน");
            box.RowWords("ตารางเรียน", $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00–{c.EndHour:00}:00");
            box.RowWords("แต่ละคลาส", $"{Math.Max(1, c.EndHour - c.StartHour)} ชั่วโมง");
            box.RowWords("จำนวนคาบ", $"{c.RequiredClasses} คาบ");
            box.RowWords("สถานที่", "มหาวิทยาลัยเกษตร / คอมพิวเตอร์ที่บ้าน");

            if (!passed && !enrolled)
            {
                Transform r1 = box.ButtonRow();
                RloInfoBox.Button(r1, RloInfoBox.Additional, "สมัคร (วิทยาเขต)", () =>
                {
                    bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.OnCampus, false, TimeHelper.CurrentDay, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) { _activeTab = AgriUniTab.Enrolled; _pickedId = "enr:" + c.CourseId; }
                    RefreshView();
                });
                RloInfoBox.Button(r1, RloInfoBox.Positive, "สมัคร (ออนไลน์)", () =>
                {
                    bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, false, TimeHelper.CurrentDay, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) { _activeTab = AgriUniTab.Enrolled; _pickedId = "enr:" + c.CourseId; }
                    RefreshView();
                });

                Transform r2 = box.ButtonRow();
                RloInfoBox.Button(r2, RloInfoBox.Positive, "กู้เรียน (Loan)", () =>
                {
                    bool ok = _coordinator.University.TryEnrollCourse(edu, c.CourseId, LearningMethod.Online, true, TimeHelper.CurrentDay, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) { _activeTab = AgriUniTab.Enrolled; _pickedId = "enr:" + c.CourseId; }
                    RefreshView();
                });
                RloInfoBox.Button(r2, RloInfoBox.Negative, "ปิด", () =>
                {
                    _pickedId = null;
                    _table?.ClearSelection();
                    RefreshView();
                });
            }
            else
            {
                Transform r1 = box.ButtonRow();
                RloInfoBox.Button(r1, RloInfoBox.Negative, "ปิด", () =>
                {
                    _pickedId = null;
                    _table?.ClearSelection();
                    RefreshView();
                });
            }

            box.GuideLink("หลักสูตรเกษตรศาสตร์และทักษะฟาร์ม");
        }

        private void WriteEnrolledDetail(RloInfoBox box, FarmSaveData save, AgriCourseDefinition c, StudentCourseEnrollment enr)
        {
            var edu = save.Education;

            box.Header($"{c.CourseId} {c.Name}");
            box.Chip("กำลังศึกษา", RloCellTone.Plain);
            box.Chip($"{enr.AttendanceHistory.Count} จาก {c.RequiredClasses} คลาส", RloCellTone.Plain);
            box.Subtitle(enr.LearningMethod == LearningMethod.OnCampus
                ? "เต็มเวลา ที่ มหาวิทยาลัยเกษตร"
                : "เรียนออนไลน์ ที่ คอมพิวเตอร์ที่บ้าน");

            // Section 1: ชั้นเรียน
            box.SectionWords("ชั้นเรียน");
            box.RowWords("ตั้งแต่", $"วันที่ {enr.EnrolledDay}");
            float attRatio = c.RequiredClasses > 0 ? Math.Min(1f, (float)enr.AttendanceHistory.Count / c.RequiredClasses) : 1f;
            box.MeterWords("เข้าเรียนแล้ว", attRatio, $"{enr.AttendanceHistory.Count} จาก {c.RequiredClasses} ({attRatio * 100f:F0}%)",
                attRatio >= 1f ? RloCellTone.Green : RloCellTone.Red);
            box.RowWords("คลาสทั้งหมด", $"{c.RequiredClasses}");
            box.RowWords("ตารางเรียน", $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00–{c.EndHour:00}:00");

            // Section 2: การบ้าน
            box.SectionWords("การบ้าน");
            int hwDone = enr.Assignments.Count(a => a.IsSubmitted);
            int hwTotal = enr.Assignments.Count;
            float hwRatio = hwTotal > 0 ? (float)hwDone / hwTotal : 0f;
            box.MeterWords("เสร็จสิ้น", hwRatio, $"{hwDone} จาก {hwTotal}, มอบหมายแล้ว {hwTotal} รายการ", RloCellTone.Green);

            // Section 3: สิ่งที่คะแนนของคุณประกอบด้วย
            box.SectionWords("สิ่งที่คะแนนของคุณประกอบด้วย");
            box.Note("การคาดการณ์ ไม่ใช่ผลลัพธ์ — คะแนนนี้จะเปลี่ยนไปเมื่อคุณเข้าชั้นเรียน ทำการบ้าน ฝึกปฏิบัติ หรือสอบกลางภาค");

            float attPts = attRatio * 10f;
            float hwPts = (hwTotal > 0 ? enr.Assignments.Average(a => a.IsSubmitted ? a.EarnedScore : 0f) : 75f) * 0.20f;
            float prepPts = Math.Min(100f, 60f + enr.StudyPrepBonus) * 0.10f;
            float midPts = (enr.MidtermTaken ? enr.MidtermScore : 0f) * 0.20f;
            float finalEstPts = (enr.FinalExamTaken ? enr.FinalExamScore : 75f) * 0.30f;
            float pracPts = (!c.RequiresPractical || enr.PracticalCompleted) ? 10f : 0f;
            float estTotal = Math.Min(100f, attPts + hwPts + prepPts + midPts + finalEstPts + pracPts);

            box.MeterWords("คะแนนคาดการณ์", estTotal / 100f, $"{estTotal:F0} จาก 100 ({(estTotal >= 60f ? "ผ่าน" : "ตก")})",
                estTotal >= 60f ? RloCellTone.Green : RloCellTone.Red);
            box.MeterWords("ชั้นเรียนที่เข้าร่วม", attPts / 10f, $"{attPts:F0} จาก 10",
                attPts >= 10f ? RloCellTone.Green : RloCellTone.Red);
            box.MeterWords("การบ้านที่ทำแล้ว", hwPts / 20f, $"{hwPts:F0} จาก 20", RloCellTone.Plain);
            box.MeterWords("การทบทวนและเตรียมตัว", prepPts / 10f, $"{prepPts:F0} จาก 10", RloCellTone.Green);
            box.MeterWords("สอบกลางภาค", midPts / 20f, $"{midPts:F0} จาก 20",
                enr.MidtermTaken ? RloCellTone.Green : RloCellTone.Plain);
            box.MeterWords("ฝึกปฏิบัติในฟาร์มจริง", pracPts / 10f, $"{pracPts:F0} จาก 10",
                pracPts >= 10f ? RloCellTone.Green : RloCellTone.Yellow);
            box.Note("คอร์สเรียนนี้จะถูกประเมินเมื่อสอบปลายภาค ทำการบ้านทุกชิ้นที่เปิดอยู่ก่อนเวลานั้น มิฉะนั้นจะนับว่าไม่ได้ทำ");

            // Section 4: การเงิน
            box.SectionWords("การเงิน");
            box.RowWords("ชำระเงินแล้ว", $"${enr.TuitionPaid:N0}");
            box.RowWords("เงินกู้เพื่อการศึกษาคงเหลือ", $"${edu.OutstandingLoanBalance:N0}",
                edu.OutstandingLoanBalance > 0f ? RloCellTone.Yellow : RloCellTone.Plain);
            box.RowWords("งวดที่ชำระแล้ว", "1 จาก 1");

            // Section 5: การสอบ
            box.SectionWords("การสอบ");
            box.Note($"ต้องเข้าเรียนครบ {c.RequiredClasses} คาบ" +
                (c.RequiresPractical ? $" และตรวจฝึกปฏิบัติด้วย {c.PracticalEquipmentId} ในฟาร์มจริง" : "") +
                $" จากนั้นสามารถเข้าสอบได้ที่ {(enr.LearningMethod == LearningMethod.OnCampus ? "มหาวิทยาลัยเกษตร (วิทยาเขต)" : "คอมพิวเตอร์ที่บ้าน (ออนไลน์)")} เกณฑ์ผ่าน 60 จาก 100 คะแนน");

            // Footer action buttons
            Transform r1 = box.ButtonRow();
            RloInfoBox.Button(r1, RloInfoBox.Positive, "เข้าเรียน", () =>
            {
                bool ok = _coordinator!.University.TryAttendScheduledClass(edu, c.CourseId, TimeHelper.CurrentDay, TimeHelper.CurrentHour, (int)TimeHelper.CurrentMinute, true, out var msg);
                SetBanner(msg, !ok);
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });

            var pendingHw = enr.Assignments.FirstOrDefault(a => !a.IsSubmitted);
            RloInfoBox.Button(r1, RloInfoBox.Additional, "ส่งการบ้าน", () =>
            {
                if (pendingHw == null) return;
                bool ok = _coordinator!.University.TrySubmitAssignment(edu, c.CourseId, pendingHw.AssignmentId, TimeHelper.CurrentDay, 88f, out var msg);
                SetBanner(msg, !ok);
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, interactable: pendingHw != null);

            if (c.RequiresPractical && !enr.PracticalCompleted)
            {
                RloInfoBox.Button(r1, RloInfoBox.Positive, "ฝึกปฏิบัติ", () =>
                {
                    bool ok = _coordinator!.University.TryCompletePracticalTraining(save, c.CourseId, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });
            }

            Transform r2 = box.ButtonRow();
            if (!enr.MidtermTaken)
            {
                RloInfoBox.Button(r2, RloInfoBox.Additional, "สอบกลางภาค", () =>
                {
                    bool ok = _coordinator!.University.TryTakeExam(edu, c.CourseId, false, 85f, true, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    RefreshView();
                });
            }
            else
            {
                RloInfoBox.Button(r2, RloInfoBox.Additional, "สอบปลายภาค", () =>
                {
                    bool ok = _coordinator!.University.TryTakeExam(edu, c.CourseId, true, 88f, true, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) { _activeTab = AgriUniTab.Grades; _pickedId = "grade:" + c.CourseId; }
                    RefreshView();
                });
            }

            RloInfoBox.Button(r2, RloInfoBox.Negative, "ถอนตัว", () =>
            {
                bool ok = _coordinator!.University.TryWithdrawCourse(edu, c.CourseId, out var msg);
                SetBanner(msg, !ok);
                _pickedId = null;
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            });

            box.GuideLink("หลักสูตรเกษตรศาสตร์และทักษะฟาร์ม");
        }

        private void WriteGradeDetail(RloInfoBox box, StudentEducationRecord edu, AgriCourseDefinition? c, StudentCourseEnrollment enr)
        {
            bool passed = enr.Status == CourseEnrollmentStatus.Passed;
            box.Header($"{enr.CourseId} {c?.Name ?? enr.CourseId}");
            box.Chip(passed ? "ผ่านแล้ว" : "ไม่ผ่าน", passed ? RloCellTone.Green : RloCellTone.Red);

            box.SectionWords("ผลการเรียน");
            box.RowWords("เกรดที่ได้", enr.LetterGrade, passed ? RloCellTone.Green : RloCellTone.Red);
            box.MeterWords("คะแนนรวม", enr.FinalNumericScore / 100f, $"{enr.FinalNumericScore:F1}%",
                passed ? RloCellTone.Green : RloCellTone.Red);
            box.RowWords("หน่วยกิตที่ได้", enr.CreditsEarned.ToString());
            box.RowWords("ค่าธรรมเนียมที่ชำระแล้ว", $"${enr.TuitionPaid:N0}");

            Transform row = box.ButtonRow();
            if (!passed)
            {
                RloInfoBox.Button(row, RloInfoBox.Positive, "ลงทะเบียนสอบซ่อม", () =>
                {
                    bool ok = _coordinator!.University.TryEnrollCourse(edu, enr.CourseId, enr.LearningMethod, false, TimeHelper.CurrentDay, out var msg);
                    SetBanner(msg, !ok);
                    _saveManager!.SaveToCurrentGame();
                    if (ok) { _activeTab = AgriUniTab.Enrolled; _pickedId = "enr:" + enr.CourseId; }
                    RefreshView();
                });
            }
            RloInfoBox.Button(row, RloInfoBox.Negative, "ปิด", () =>
            {
                _pickedId = null;
                _table?.ClearSelection();
                RefreshView();
            });

            box.GuideLink("ผลการเรียนเกษตรศาสตร์");
        }

        private void WriteDegreeDetail(RloInfoBox box, StudentEducationRecord edu, AgriDegreeDefinition deg)
        {
            bool earned = edu.EarnedDegreeIds.Contains(deg.DegreeId);
            int done = deg.RequiredCourseIds.Count(id => _coordinator!.University.IsCoursePassed(edu, id));

            box.Header(deg.DisplayName);
            box.Chip(earned ? "สำเร็จการศึกษา" : $"{done}/{deg.RequiredCourseIds.Count} วิชา",
                earned ? RloCellTone.Green : RloCellTone.Plain);

            box.SectionWords("สิทธิประโยชน์ต่อธุรกิจฟาร์ม");
            box.Note(deg.GraduationBenefit);

            box.SectionWords("วิชาบังคับของหลักสูตร");
            foreach (var reqId in deg.RequiredCourseIds)
            {
                var reqCourse = _coordinator!.Config.GetCourse(reqId);
                bool ok = _coordinator.University.IsCoursePassed(edu, reqId);
                box.Check($"{reqId} — {reqCourse?.Name ?? reqId}", ok);
            }

            Transform row = box.ButtonRow();
            RloInfoBox.Button(row, RloInfoBox.Additional, earned ? "สำเร็จการศึกษา ✓" : "ยื่นจบ ($1,500)", () =>
            {
                bool ok = _coordinator!.University.TryGraduateDegree(edu, deg.DegreeId, TimeHelper.CurrentDay, out var msg);
                SetBanner(msg, !ok);
                _saveManager!.SaveToCurrentGame();
                RefreshView();
            }, interactable: !earned);

            RloInfoBox.Button(row, RloInfoBox.Negative, "ปิด", () =>
            {
                _pickedId = null;
                _table?.ClearSelection();
                RefreshView();
            });

            box.GuideLink("หลักสูตรปริญญาตรีเกษตรศาสตร์");
        }

        // ---------------- TABLE ROWS ----------------

        private void BuildCoursesRows(StudentEducationRecord edu)
        {
            // Populate dynamic department filter names
            var deptFilter = CoursesSpec.Filters[1];
            deptFilter.Names.Clear();
            foreach (var d in _coordinator!.Config.Courses.Select(c => c.Department).Distinct())
                deptFilter.Names.Add(d);

            foreach (var c in _coordinator.Config.Courses)
            {
                bool passed = _coordinator.University.IsCoursePassed(edu, c.CourseId);
                bool prereqOk = _coordinator.University.ArePrerequisitesMet(edu, c);
                bool enrolled = edu.Enrollments.Any(e => e.CourseId == c.CourseId && e.Status == CourseEnrollmentStatus.Enrolled);

                string statusText = passed ? "ผ่านแล้ว" : (enrolled ? "กำลังศึกษา" : (prereqOk ? "เปิด" : "ล็อก"));
                RloCellTone tone = passed ? RloCellTone.Green : (enrolled ? RloCellTone.Yellow : (prereqOk ? RloCellTone.Plain : RloCellTone.Red));
                int statusKind = passed ? 2 : (enrolled ? 1 : (prereqOk ? 0 : 3));

                var row = NewRow("course:" + c.CourseId, pick: true);
                row.Kind = statusKind;
                row.Kind2 = deptFilter.Names.IndexOf(c.Department);

                row.Set(0, $"{c.CourseId} — {c.Name}");
                row.Set(1, c.Level);
                row.Set(2, "วิทยาเขต / ออนไลน์");
                row.Set(3, c.RequiredClasses.ToString(), c.RequiredClasses);
                row.Set(4, $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00");
                row.Set(5, c.Credits.ToString(), c.Credits);
                row.Set(6, $"${c.Tuition:N0}", c.Tuition);
                row.Set(7, c.Department);
                row.Set(8, statusText, tone);
            }
        }

        private void BuildEnrolledRows(StudentEducationRecord edu)
        {
            foreach (var enr in edu.Enrollments.Where(e => e.Status == CourseEnrollmentStatus.Enrolled))
            {
                var c = _coordinator!.Config.GetCourse(enr.CourseId);
                if (c == null) continue;
                var row = NewRow("enr:" + c.CourseId, pick: true);
                row.Set(0, $"{c.CourseId} — {c.Name}");
                row.Set(1, enr.LearningMethod == LearningMethod.OnCampus ? "วิทยาเขต" : "ออนไลน์");
                row.Set(2, $"{GetThaiDayShort(c.ScheduleDay)} เวลา {c.StartHour:00}:00");
                row.Set(3, $"{enr.AttendanceHistory.Count} จาก {c.RequiredClasses}", enr.AttendanceHistory.Count);
                row.Set(4, $"{enr.Assignments.Count(a => a.IsSubmitted)} จาก {enr.Assignments.Count}", enr.Assignments.Count(a => a.IsSubmitted));
                row.Set(5, $"${enr.TuitionPaid:N0}", enr.TuitionPaid);
                row.Set(6, "กำลังศึกษา", RloCellTone.Yellow);
            }
        }

        private void BuildGradesRows(StudentEducationRecord edu)
        {
            foreach (var enr in edu.Enrollments.Where(e => e.Status != CourseEnrollmentStatus.Enrolled))
            {
                var c = _coordinator!.Config.GetCourse(enr.CourseId);
                bool passed = enr.Status == CourseEnrollmentStatus.Passed;
                var row = NewRow("grade:" + enr.CourseId, pick: true);
                row.Set(0, $"{enr.CourseId} — {c?.Name ?? enr.CourseId}");
                row.Set(1, c?.Level ?? "-");
                row.Set(2, enr.LetterGrade, passed ? RloCellTone.Green : RloCellTone.Red);
                row.Set(3, $"{enr.FinalNumericScore:F1}%", enr.FinalNumericScore);
                row.Set(4, enr.CreditsEarned.ToString(), enr.CreditsEarned);
                row.Set(5, $"${enr.TuitionPaid:N0}", enr.TuitionPaid);
                row.Set(6, passed ? "ผ่านแล้ว" : "สอบซ่อมได้", passed ? RloCellTone.Green : RloCellTone.Red);
            }
        }

        private void BuildDegreesRows(StudentEducationRecord edu)
        {
            foreach (var deg in _coordinator!.Config.Degrees)
            {
                bool earned = edu.EarnedDegreeIds.Contains(deg.DegreeId);
                int done = deg.RequiredCourseIds.Count(id => _coordinator.University.IsCoursePassed(edu, id));
                var row = NewRow("deg:" + deg.DegreeId, pick: true);
                row.Set(0, deg.DisplayName, earned ? RloCellTone.Green : RloCellTone.Plain);
                row.Set(1, $"{done}/{deg.RequiredCourseIds.Count} วิชา", done);
                row.Set(2, deg.GraduationBenefit);
                row.Set(3, earned ? "สำเร็จการศึกษา ✓" : "กำลังสะสมหน่วยกิต", earned ? RloCellTone.Green : RloCellTone.Yellow);
            }
        }

        private void BuildFinancialRows(StudentEducationRecord edu)
        {
            var cfg = _coordinator!.Config.EducationSettings;
            var items = new (string K, string V)[]
            {
                ("ค่าธรรมเนียมการศึกษาที่ชำระแล้วทั้งหมด", $"${edu.TotalTuitionPaid:N0}"),
                ("ยอดหนี้เงินกู้เพื่อการศึกษาคงเหลือ", $"${edu.OutstandingLoanBalance:N0} (ดอกเบี้ย {cfg.LoanInterestRate * 100f:F0}%, ผ่อนอัตโนมัติ ${cfg.LoanDailyRepayment:N0}/วัน)"),
                ("ทุนการศึกษา Merit Scholarship ที่ได้รับ", $"{edu.ScholarshipsAwardedCount} ครั้ง (ลดค่าเทอม {cfg.ScholarshipDiscountRatio * 100f:F0}% เมื่อ GPA ≥ {cfg.ScholarshipGpaThreshold:F1})"),
                ("ค่าธรรมเนียมสอบซ่อม (Retake)", $"{cfg.RetakeFeeRatio * 100f:F0}% ของค่าลงทะเบียนวิชา"),
                ("ค่าธรรมเนียมรับปริญญา", $"${cfg.GraduationFee:N0}")
            };

            for (int i = 0; i < items.Length; i++)
            {
                var row = NewRow("fin:" + i, pick: false);
                row.Set(0, items[i].K);
                row.Set(1, items[i].V, RloCellTone.Yellow);
            }
        }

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
