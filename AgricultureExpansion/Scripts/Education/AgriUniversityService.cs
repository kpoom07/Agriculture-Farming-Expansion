#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Education
{
    public sealed class EducationFarmModifiers
    {
        public float CropQualityBonus { get; set; }
        public float HydroSpeedMultiplier { get; set; } = 1.0f;
        public float PestRiskMultiplier { get; set; } = 1.0f;
        public float LivestockWelfareBonus { get; set; }
        public float ProcessingSpeedMultiplier { get; set; } = 1.0f;
        public float UpkeepCostMultiplier { get; set; } = 1.0f;
    }

    /// <summary>
    /// Section 24: Complete Agricultural University & Professional Education System.
    /// Supports registration, prerequisites, timetable conflict detection, tuition/loans/scholarships,
    /// on-campus & online attendance, progressive homework release & deadlines, farm-linked practical training,
    /// midterm & final examinations, A-F grading, GPA/credits, retakes, and 4 Bachelor's Degrees.
    /// </summary>
    public sealed class AgriUniversityService
    {
        public const int RloCourseAgriScience = 46;
        public const int RloCourseHortHydroponics = 47;
        public const int RloCourseAnimalScience = 48;
        public const int RloCourseAgriFoodProcessing = 49;
        public const int RloCourseAgribusiness = 63;

        public static Func<int, bool>? ExternalCourseHoldsProvider { get; set; }

        private readonly FarmConfigDatabase _config;
        private readonly IFarmEconomyAdapter _economy;
        private readonly IEducationAdapter _eduAdapter;

        public AgriUniversityService(
            FarmConfigDatabase config,
            IFarmEconomyAdapter economy,
            IEducationAdapter eduAdapter)
        {
            _config = config;
            _economy = economy;
            _eduAdapter = eduAdapter;
        }

        public static int GetDayOfWeek(int gameDay) => gameDay <= 0 ? 1 : ((gameDay - 1) % 7) + 1;

        public bool IsCoursePassed(StudentEducationRecord edu, string courseId)
            => edu.Enrollments.Any(e => string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase) && e.Status == CourseEnrollmentStatus.Passed);

        public bool ArePrerequisitesMet(StudentEducationRecord edu, AgriCourseDefinition course)
        {
            foreach (var pre in course.Prerequisites)
            {
                if (!IsCoursePassed(edu, pre))
                    return false;
            }
            return true;
        }

        public bool HasScheduleConflict(StudentEducationRecord edu, AgriCourseDefinition candidate, out string conflictingCourseId)
        {
            conflictingCourseId = string.Empty;
            foreach (var active in edu.Enrollments.Where(e => e.Status == CourseEnrollmentStatus.Enrolled))
            {
                var other = _config.GetCourse(active.CourseId);
                if (other == null) continue;
                if (other.ScheduleDay == candidate.ScheduleDay &&
                    candidate.StartHour < other.EndHour &&
                    other.StartHour < candidate.EndHour)
                {
                    conflictingCourseId = other.CourseId;
                    return true;
                }
            }
            return false;
        }

        public float CalculateEffectiveTuition(StudentEducationRecord edu, AgriCourseDefinition course, bool isRetake, out bool scholarshipApplied)
        {
            scholarshipApplied = false;
            var cfg = _config.EducationSettings;
            float baseFee = isRetake ? (course.Tuition * cfg.RetakeFeeRatio) : course.Tuition;

            if (!isRetake && cfg.EnableScholarships && edu.TotalCreditsEarned >= 6 && edu.CumulativeGpa >= cfg.ScholarshipGpaThreshold)
            {
                float avgAtt = CalculateOverallAttendancePct(edu);
                if (avgAtt >= cfg.ScholarshipAttendanceThreshold)
                {
                    baseFee *= (1f - cfg.ScholarshipDiscountRatio);
                    scholarshipApplied = true;
                }
            }

            return (float)Math.Round(Math.Max(50f, baseFee), 2);
        }

        public bool TryEnrollCourse(
            StudentEducationRecord edu,
            string courseId,
            LearningMethod method,
            bool useEducationLoan,
            int currentDay,
            out string message)
        {
            var cfg = _config.EducationSettings;
            if (!cfg.EnableAgriculturalEducation)
            {
                message = "Agricultural Education is disabled in config.";
                return false;
            }

            if (method == LearningMethod.OnCampus && !cfg.EnableOnCampusLearning)
            {
                message = "On-campus learning is disabled.";
                return false;
            }
            if (method == LearningMethod.Online && !cfg.EnableOnlineLearning)
            {
                message = "Online learning is disabled.";
                return false;
            }

            var course = _config.GetCourse(courseId);
            if (course == null)
            {
                message = $"Course '{courseId}' not found.";
                return false;
            }

            var existing = edu.Enrollments.FirstOrDefault(e => string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase));
            bool isRetake = false;

            if (existing != null)
            {
                if (existing.Status == CourseEnrollmentStatus.Enrolled)
                {
                    message = $"Already enrolled in {course.CourseId}.";
                    return false;
                }
                if (existing.Status == CourseEnrollmentStatus.Passed)
                {
                    message = $"Already passed {course.CourseId}.";
                    return false;
                }
                if (existing.Status == CourseEnrollmentStatus.Failed)
                {
                    if (!cfg.EnableRetakes)
                    {
                        message = "Course retakes are disabled.";
                        return false;
                    }
                    isRetake = true;
                }
            }

            if (!ArePrerequisitesMet(edu, course))
            {
                message = $"Prerequisites not met for {course.CourseId}: requires {string.Join(", ", course.Prerequisites)}.";
                return false;
            }

            if (HasScheduleConflict(edu, course, out var conflictId))
            {
                message = $"Timetable conflict with {conflictId} (Day {course.ScheduleDay}, {course.StartHour:00}:00-{course.EndHour:00}:00).";
                return false;
            }

            float fee = CalculateEffectiveTuition(edu, course, isRetake, out bool scholarshipApplied);

            if (useEducationLoan)
            {
                if (!cfg.EnableEducationLoans)
                {
                    message = "Education loans are disabled.";
                    return false;
                }
                float loanAmount = (float)Math.Round(fee * (1f + cfg.LoanInterestRate), 2);
                edu.OutstandingLoanBalance += loanAmount;
            }
            else
            {
                if (!_economy.TrySpendMoney(fee, $"agrifarm_tuition_{course.CourseId}", currentDay))
                {
                    message = $"Insufficient funds for {course.CourseId} tuition (${fee:N0}). Consider an Education Loan.";
                    return false;
                }
            }

            edu.TotalTuitionPaid += fee;
            if (scholarshipApplied) edu.ScholarshipsAwardedCount++;

            if (isRetake && existing != null)
            {
                existing.Status = CourseEnrollmentStatus.Enrolled;
                existing.LearningMethod = method;
                existing.EnrolledDay = currentDay;
                existing.RetakeCount++;
                existing.TuitionPaid += fee;
                existing.LastAttendedDay = -1;
                existing.AttendanceHistory.Clear();
                existing.Assignments.Clear();
                existing.MidtermTaken = false;
                existing.FinalExamTaken = false;
                existing.PracticalCompleted = false;
                existing.StudyPrepBonus = 0f;
            }
            else
            {
                edu.Enrollments.Add(new StudentCourseEnrollment
                {
                    CourseId = course.CourseId,
                    LearningMethod = method,
                    Status = CourseEnrollmentStatus.Enrolled,
                    EnrolledDay = currentDay,
                    TuitionPaid = fee
                });
            }

            message = $"Enrolled in {course.CourseId} ({course.Name}) [{method}] for ${fee:N0}" +
                      (scholarshipApplied ? " (30% Merit Scholarship!)" : "") +
                      (useEducationLoan ? " via Education Loan." : ".");
            return true;
        }

        public bool TryAttendScheduledClass(
            StudentEducationRecord edu,
            string courseId,
            int currentDay,
            int currentHour,
            int currentMinute,
            bool enforcePhysicalLocation,
            out string message)
        {
            var enrollment = edu.Enrollments.FirstOrDefault(e =>
                string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase) &&
                e.Status == CourseEnrollmentStatus.Enrolled);
            var course = _config.GetCourse(courseId);

            if (enrollment == null || course == null)
            {
                message = "Active enrollment not found.";
                return false;
            }

            if (enrollment.LastAttendedDay == currentDay)
            {
                message = $"Already attended {course.CourseId} today.";
                return false;
            }

            int dow = GetDayOfWeek(currentDay);
            if (dow != course.ScheduleDay || currentHour < course.StartHour || currentHour >= course.EndHour)
            {
                message = $"Class {course.CourseId} is only in session on Day {course.ScheduleDay} ({course.StartHour:00}:00-{course.EndHour:00}:00).";
                return false;
            }

            if (enforcePhysicalLocation)
            {
                if (enrollment.LearningMethod == LearningMethod.OnCampus && !_eduAdapter.IsPlayerAtUniversityCampus)
                {
                    message = "Travel to the University campus to attend this On-Campus class.";
                    return false;
                }
                if (enrollment.LearningMethod == LearningMethod.Online &&
                    _config.EducationSettings.RequireComputerForOnlineClasses &&
                    !_eduAdapter.IsPlayerAtHomeComputer)
                {
                    message = "Use your Home Computer to join this Online Classroom session.";
                    return false;
                }
            }

            int minsPastStart = (currentHour - course.StartHour) * 60 + currentMinute;
            var status = minsPastStart <= _config.EducationSettings.OnTimeWindowMinutes
                ? AttendanceStatus.OnTime
                : (minsPastStart <= _config.EducationSettings.LateWindowMinutes ? AttendanceStatus.Late : AttendanceStatus.Partial);

            enrollment.LastAttendedDay = currentDay;
            enrollment.AttendanceHistory.Add(new AttendanceRecord
            {
                Day = currentDay,
                Method = enrollment.LearningMethod,
                Status = status
            });

            // Release progressive homework/assignment upon attending class (not all at once!)
            if (_config.EducationSettings.EnableHomework)
            {
                ReleaseNextAssignmentIfDue(enrollment, course, currentDay);
            }

            message = $"Attended {course.CourseId} ({enrollment.LearningMethod}, {status}). Classes: {enrollment.AttendanceHistory.Count}/{course.RequiredClasses}.";
            return true;
        }

        private static void ReleaseNextAssignmentIfDue(StudentCourseEnrollment enrollment, AgriCourseDefinition course, int currentDay)
        {
            int seq = enrollment.AttendanceHistory.Count;
            string assignId = $"{course.CourseId}_HW{seq}";
            if (enrollment.Assignments.Any(a => a.AssignmentId == assignId))
                return;

            string title = (course.CourseId, seq) switch
            {
                ("HRT201", 1) => "Homework 1: Explain NFT Hydroponics",
                ("HRT201", 2) => "Homework 2: Calculate Water & Nutrient Requirements",
                ("HRT201", 3) => "Assignment 1: Design a Small Hydroponic Farm",
                ("HRT201", 4) => "Assignment 2: Calculate Production Costs & Profit",
                _ => $"Assignment {seq}: {course.Name} Applied Exercise"
            };

            enrollment.Assignments.Add(new CourseAssignmentRecord
            {
                AssignmentId = assignId,
                Title = title,
                ReleaseDay = currentDay,
                DueDay = currentDay + 5,
                MaxScore = 100f
            });
        }

        public bool TrySubmitAssignment(
            StudentEducationRecord edu,
            string courseId,
            string assignmentId,
            int currentDay,
            float qualityScore,
            out string message)
        {
            var enrollment = edu.Enrollments.FirstOrDefault(e =>
                string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase) &&
                e.Status == CourseEnrollmentStatus.Enrolled);
            if (enrollment == null)
            {
                message = "Enrollment not found.";
                return false;
            }

            var assign = enrollment.Assignments.FirstOrDefault(a => string.Equals(a.AssignmentId, assignmentId, StringComparison.OrdinalIgnoreCase));
            if (assign == null)
            {
                message = "Assignment not released yet.";
                return false;
            }

            if (assign.IsSubmitted)
            {
                message = "Assignment already submitted.";
                return false;
            }

            bool isLate = currentDay > assign.DueDay;
            float score = Math.Max(0f, Math.Min(assign.MaxScore, qualityScore));
            if (isLate && _config.EducationSettings.HomeworkLatePenalty)
                score *= 0.80f;

            assign.IsSubmitted = true;
            assign.IsLate = isLate;
            assign.EarnedScore = (float)Math.Round(score, 1);

            message = $"Submitted '{assign.Title}' — Score: {assign.EarnedScore:F1}/{assign.MaxScore:F0}" + (isLate ? " (Late penalty applied)" : "");
            return true;
        }

        public bool TryCompletePracticalTraining(
            FarmSaveData save,
            string courseId,
            out string message)
        {
            var enrollment = save.Education.Enrollments.FirstOrDefault(e =>
                string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase) &&
                e.Status == CourseEnrollmentStatus.Enrolled);
            var course = _config.GetCourse(courseId);

            if (enrollment == null || course == null)
            {
                message = "Enrollment not found.";
                return false;
            }

            if (!course.RequiresPractical)
            {
                enrollment.PracticalCompleted = true;
                message = $"{course.CourseId} does not require practical training.";
                return true;
            }

            // Validate real physical equipment in a player-owned farm!
            bool hasMatchingStation = save.Farms.Any(f =>
                f.Stations.Any(s => string.Equals(s.EquipmentId, course.PracticalEquipmentId, StringComparison.OrdinalIgnoreCase) && s.IsEnabled) ||
                (course.PracticalEquipmentId == "climate_control" && f.ClimateControlCount > 0) ||
                (course.PracticalEquipmentId == "feed_trough" && f.FeedTroughCount > 0) ||
                (course.PracticalEquipmentId == "ventilation_unit" && f.VentilationCount > 0) ||
                (course.PracticalEquipmentId == "milking_machine" && f.MilkingMachineCount > 0) ||
                (course.PracticalEquipmentId == "farm_cold_storage" && f.ColdStorageCount > 0) ||
                (course.PracticalEquipmentId == "farm_storage_rack" && f.StorageRackCount > 0));

            if (!hasMatchingStation)
            {
                message = $"Practical requires an active '{course.PracticalEquipmentId}' placed in one of your farms.";
                return false;
            }

            enrollment.PracticalCompleted = true;
            message = $"Practical training verified using your active '{course.PracticalEquipmentId}'!";
            return true;
        }

        public bool TryTakeExam(
            StudentEducationRecord edu,
            string courseId,
            bool isFinalExam,
            float examAnswersScore0To100,
            bool enforceCampusForOnCampus,
            out string message)
        {
            var enrollment = edu.Enrollments.FirstOrDefault(e =>
                string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase) &&
                e.Status == CourseEnrollmentStatus.Enrolled);
            var course = _config.GetCourse(courseId);

            if (enrollment == null || course == null)
            {
                message = "Active enrollment not found.";
                return false;
            }

            if (enforceCampusForOnCampus && enrollment.LearningMethod == LearningMethod.OnCampus && !_eduAdapter.IsPlayerAtUniversityCampus)
            {
                message = "Visit the University campus to sit this examination.";
                return false;
            }

            if (isFinalExam)
            {
                if (_config.EducationSettings.RequireClassAttendance && enrollment.AttendanceHistory.Count < course.RequiredClasses)
                {
                    message = $"Attend at least {course.RequiredClasses} class(es) before the Final Exam (attended {enrollment.AttendanceHistory.Count}).";
                    return false;
                }
                if (course.RequiresPractical && _config.EducationSettings.EnablePracticalTraining && !enrollment.PracticalCompleted)
                {
                    message = $"Complete Practical Training ({course.PracticalEquipmentId}) before taking the Final Exam.";
                    return false;
                }
            }

            float rawExam = Math.Max(0f, Math.Min(100f, examAnswersScore0To100));
            if (!isFinalExam)
            {
                enrollment.MidtermTaken = true;
                enrollment.MidtermScore = rawExam;
                enrollment.StudyPrepBonus = Math.Min(100f, enrollment.StudyPrepBonus + 20f);
                message = $"Midterm completed for {course.CourseId}: {rawExam:F1}/100.";
                return true;
            }

            enrollment.FinalExamTaken = true;
            enrollment.FinalExamScore = rawExam;

            // Weighted final grade (Section 24.10): Attendance 10%, Homework 20%, Prep/Quizzes 10%, Midterm 20%, Final 30%, Practical 10%
            float attPct = CalculateCourseAttendanceScore(enrollment, course);
            float hwPct = enrollment.Assignments.Count > 0
                ? enrollment.Assignments.Average(a => a.IsSubmitted ? a.EarnedScore : 0f)
                : 75f;
            float prepPct = Math.Min(100f, 60f + enrollment.StudyPrepBonus);
            float midPct = enrollment.MidtermTaken ? enrollment.MidtermScore : rawExam * 0.85f;
            float pracPct = (!course.RequiresPractical || enrollment.PracticalCompleted) ? 100f : 0f;

            float finalNumeric = (attPct * 0.10f) + (hwPct * 0.20f) + (prepPct * 0.10f) + (midPct * 0.20f) + (rawExam * 0.30f) + (pracPct * 0.10f);
            finalNumeric = (float)Math.Round(Math.Max(0f, Math.Min(100f, finalNumeric)), 1);

            string letter = LetterGradeFromScore(finalNumeric);
            enrollment.FinalNumericScore = finalNumeric;
            enrollment.LetterGrade = letter;
            enrollment.PreviousGradeHistory.Add($"{letter} ({finalNumeric:F1})");

            if (finalNumeric >= 60f)
            {
                enrollment.Status = CourseEnrollmentStatus.Passed;
                enrollment.CreditsEarned = course.Credits;
                message = $"PASSED {course.CourseId} ({course.Name}) — Grade {letter} ({finalNumeric:F1}%)! Earned {course.Credits} credits.";
            }
            else
            {
                enrollment.Status = CourseEnrollmentStatus.Failed;
                enrollment.CreditsEarned = 0;
                message = $"FAILED {course.CourseId} — Grade F ({finalNumeric:F1}%). 0 credits earned. You may retake this course.";
            }

            RecalculateGpaAndCredits(edu);
            return true;
        }

        public bool TryWithdrawCourse(StudentEducationRecord edu, string courseId, out string message)
        {
            var enrollment = edu.Enrollments.FirstOrDefault(e =>
                string.Equals(e.CourseId, courseId, StringComparison.OrdinalIgnoreCase) &&
                e.Status == CourseEnrollmentStatus.Enrolled);

            if (enrollment == null)
            {
                message = "Active enrollment not found.";
                return false;
            }

            edu.Enrollments.Remove(enrollment);
            message = $"Withdrew from {courseId}. Tuition is non-refundable.";
            return true;
        }

        public bool TryGraduateDegree(StudentEducationRecord edu, string degreeId, int currentDay, out string message)
        {
            var deg = _config.GetDegree(degreeId);
            if (deg == null)
            {
                message = $"Degree '{degreeId}' not found.";
                return false;
            }

            if (edu.EarnedDegreeIds.Contains(deg.DegreeId, StringComparer.OrdinalIgnoreCase))
            {
                message = $"Already graduated with {deg.DisplayName}.";
                return false;
            }

            var missing = deg.RequiredCourseIds.Where(id => !IsCoursePassed(edu, id)).ToList();
            if (missing.Count > 0)
            {
                message = $"Missing required courses for {deg.DisplayName}: {string.Join(", ", missing)}.";
                return false;
            }

            RecalculateGpaAndCredits(edu);
            if (edu.CumulativeGpa < deg.MinimumGpa)
            {
                message = $"Minimum GPA {deg.MinimumGpa:F2} required (current: {edu.CumulativeGpa:F2}).";
                return false;
            }

            float gradFee = _config.EducationSettings.GraduationFee;
            if (!_economy.TrySpendMoney(gradFee, $"agrifarm_graduation_{deg.DegreeId}", currentDay))
            {
                message = $"Insufficient funds for Graduation Fee (${gradFee:N0}).";
                return false;
            }

            edu.EarnedDegreeIds.Add(deg.DegreeId);
            message = $"Congratulations! Graduated with {deg.DisplayName}!";
            return true;
        }

        public void ProcessDailyEducationLoans(StudentEducationRecord edu, int currentDay)
        {
            if (edu.OutstandingLoanBalance <= 0.01f)
                return;

            float payment = Math.Min(edu.OutstandingLoanBalance, _config.EducationSettings.LoanDailyRepayment);
            if (_economy.TrySpendMoney(payment, "agrifarm_education_loan_repayment", currentDay, showNotification: false))
            {
                edu.OutstandingLoanBalance = (float)Math.Round(Math.Max(0f, edu.OutstandingLoanBalance - payment), 2);
            }
        }

        public EducationFarmModifiers GetEducationModifiers(StudentEducationRecord edu)
        {
            var mod = new EducationFarmModifiers();

            var holds = ExternalCourseHoldsProvider;
            bool rloAgriSci = holds != null && holds(RloCourseAgriScience);
            bool rloHortHydro = holds != null && holds(RloCourseHortHydroponics);
            bool rloAnimalSci = holds != null && holds(RloCourseAnimalScience);
            bool rloFoodProc = holds != null && holds(RloCourseAgriFoodProcessing);
            bool rloAgriBiz = holds != null && holds(RloCourseAgribusiness);

            bool hasEdu = edu != null;
            if (rloHortHydro || (hasEdu && IsCoursePassed(edu!, "HRT201"))) mod.CropQualityBonus += 5f;
            if (rloHortHydro || (hasEdu && IsCoursePassed(edu!, "HRT202"))) mod.HydroSpeedMultiplier += 0.08f;
            if (rloAgriSci || (hasEdu && (IsCoursePassed(edu!, "PPT101") || IsCoursePassed(edu!, "PPT202")))) mod.PestRiskMultiplier *= 0.82f;
            if (rloAnimalSci || (hasEdu && (IsCoursePassed(edu!, "LIV102") || IsCoursePassed(edu!, "LIV202")))) mod.LivestockWelfareBonus += 6f;
            if (rloFoodProc || (hasEdu && (IsCoursePassed(edu!, "FPR202") || IsCoursePassed(edu!, "FPR203")))) mod.ProcessingSpeedMultiplier += 0.12f;
            if (rloAgriBiz || (hasEdu && (IsCoursePassed(edu!, "ABM102") || IsCoursePassed(edu!, "AGR103")))) mod.UpkeepCostMultiplier *= 0.92f;

            if (rloAgriSci || (hasEdu && edu!.EarnedDegreeIds.Contains("bs_agri_science"))) mod.CropQualityBonus += 8f;
            if (rloHortHydro || (hasEdu && edu!.EarnedDegreeIds.Contains("bs_hort_hydro"))) mod.HydroSpeedMultiplier += 0.12f;
            if (rloAnimalSci || (hasEdu && edu!.EarnedDegreeIds.Contains("bs_animal_science"))) mod.PestRiskMultiplier *= 0.85f;
            if (rloAgriBiz || (hasEdu && edu!.EarnedDegreeIds.Contains("bs_agribusiness"))) mod.UpkeepCostMultiplier *= 0.88f;

            return mod;
        }

        public static string LetterGradeFromScore(float score)
        {
            if (score >= 90f) return "A";
            if (score >= 80f) return "B";
            if (score >= 70f) return "C";
            if (score >= 60f) return "D";
            return "F";
        }

        public static float GpaPointsFromLetter(string letter) => letter switch
        {
            "A" => 4.0f,
            "B" => 3.0f,
            "C" => 2.0f,
            "D" => 1.0f,
            _ => 0.0f
        };

        private static float CalculateCourseAttendanceScore(StudentCourseEnrollment enrollment, AgriCourseDefinition course)
        {
            if (course.RequiredClasses <= 0) return 100f;
            float earned = 0f;
            foreach (var rec in enrollment.AttendanceHistory)
            {
                earned += rec.Status switch
                {
                    AttendanceStatus.OnTime => 1.0f,
                    AttendanceStatus.Late => 0.8f,
                    AttendanceStatus.Partial => 0.5f,
                    _ => 0f
                };
            }
            return Math.Min(100f, (earned / course.RequiredClasses) * 100f);
        }

        private float CalculateOverallAttendancePct(StudentEducationRecord edu)
        {
            var graded = edu.Enrollments.Where(e => e.AttendanceHistory.Count > 0).ToList();
            if (graded.Count == 0) return 100f;

            float sum = 0f;
            foreach (var e in graded)
            {
                var c = _config.GetCourse(e.CourseId);
                if (c != null) sum += CalculateCourseAttendanceScore(e, c);
            }
            return sum / graded.Count;
        }

        private void RecalculateGpaAndCredits(StudentEducationRecord edu)
        {
            int credits = 0;
            float qualityPoints = 0f;
            int attemptedGradedCredits = 0;

            foreach (var e in edu.Enrollments)
            {
                if (e.Status == CourseEnrollmentStatus.Enrolled)
                    continue;

                var c = _config.GetCourse(e.CourseId);
                int courseCredits = c?.Credits ?? 3;
                attemptedGradedCredits += courseCredits;
                qualityPoints += GpaPointsFromLetter(e.LetterGrade) * courseCredits;

                if (e.Status == CourseEnrollmentStatus.Passed)
                    credits += e.CreditsEarned;
            }

            edu.TotalCreditsEarned = credits;
            edu.CumulativeGpa = attemptedGradedCredits > 0
                ? (float)Math.Round(qualityPoints / attemptedGradedCredits, 2)
                : 0f;
        }
    }
}
