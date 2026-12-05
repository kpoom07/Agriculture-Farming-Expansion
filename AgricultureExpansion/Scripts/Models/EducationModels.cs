#nullable enable
using System.Collections.Generic;
using Newtonsoft.Json;

namespace AgricultureExpansion.Models
{
    public enum LearningMethod
    {
        OnCampus = 0,
        Online = 1
    }

    public enum AttendanceStatus
    {
        OnTime = 0,
        Late = 1,
        Partial = 2,
        Absent = 3
    }

    public enum CourseEnrollmentStatus
    {
        Enrolled = 0,
        Passed = 1,
        Failed = 2
    }

    public sealed class EducationConfig
    {
        [JsonProperty("EnableAgriculturalEducation")] public bool EnableAgriculturalEducation { get; set; } = true;
        [JsonProperty("UseRLOEducationIntegration")] public bool UseRLOEducationIntegration { get; set; } = true;
        [JsonProperty("EnableOnCampusLearning")] public bool EnableOnCampusLearning { get; set; } = true;
        [JsonProperty("EnableOnlineLearning")] public bool EnableOnlineLearning { get; set; } = true;
        [JsonProperty("EnableHomework")] public bool EnableHomework { get; set; } = true;
        [JsonProperty("EnableExaminations")] public bool EnableExaminations { get; set; } = true;
        [JsonProperty("EnableRetakes")] public bool EnableRetakes { get; set; } = true;
        [JsonProperty("EnableEducationLoans")] public bool EnableEducationLoans { get; set; } = true;
        [JsonProperty("EnableScholarships")] public bool EnableScholarships { get; set; } = true;
        [JsonProperty("EnablePracticalTraining")] public bool EnablePracticalTraining { get; set; } = true;
        [JsonProperty("RequireClassAttendance")] public bool RequireClassAttendance { get; set; } = true;
        [JsonProperty("RequireComputerForOnlineClasses")] public bool RequireComputerForOnlineClasses { get; set; } = true;
        [JsonProperty("HomeworkLatePenalty")] public bool HomeworkLatePenalty { get; set; } = true;
        [JsonProperty("AcademicDifficulty")] public string AcademicDifficulty { get; set; } = "Normal";
        [JsonProperty("OnTimeWindowMinutes")] public int OnTimeWindowMinutes { get; set; } = 15;
        [JsonProperty("LateWindowMinutes")] public int LateWindowMinutes { get; set; } = 45;
        [JsonProperty("RetakeFeeRatio")] public float RetakeFeeRatio { get; set; } = 0.35f;
        [JsonProperty("GraduationFee")] public float GraduationFee { get; set; } = 1500f;
        [JsonProperty("LoanInterestRate")] public float LoanInterestRate { get; set; } = 0.08f;
        [JsonProperty("LoanDailyRepayment")] public float LoanDailyRepayment { get; set; } = 150f;
        [JsonProperty("ScholarshipGpaThreshold")] public float ScholarshipGpaThreshold { get; set; } = 3.5f;
        [JsonProperty("ScholarshipAttendanceThreshold")] public float ScholarshipAttendanceThreshold { get; set; } = 85f;
        [JsonProperty("ScholarshipDiscountRatio")] public float ScholarshipDiscountRatio { get; set; } = 0.30f;
    }

    public sealed class AgriCourseDefinition
    {
        [JsonProperty("courseId")] public string CourseId { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("department")] public string Department { get; set; } = string.Empty;
        [JsonProperty("level")] public string Level { get; set; } = "Certificate";
        [JsonProperty("credits")] public int Credits { get; set; } = 3;
        [JsonProperty("tuition")] public float Tuition { get; set; } = 1000f;
        [JsonProperty("prerequisites")] public List<string> Prerequisites { get; set; } = new();
        [JsonProperty("scheduleDay")] public int ScheduleDay { get; set; } = 1; // 1=Mon..5=Fri
        [JsonProperty("startHour")] public int StartHour { get; set; } = 9;
        [JsonProperty("endHour")] public int EndHour { get; set; } = 11;
        [JsonProperty("requiredClasses")] public int RequiredClasses { get; set; } = 2;
        [JsonProperty("requiresPractical")] public bool RequiresPractical { get; set; }
        [JsonProperty("practicalEquipmentId")] public string PracticalEquipmentId { get; set; } = string.Empty;
        [JsonProperty("benefitKey")] public string BenefitKey { get; set; } = string.Empty;
    }

    public sealed class AgriDegreeDefinition
    {
        [JsonProperty("degreeId")] public string DegreeId { get; set; } = string.Empty;
        [JsonProperty("displayName")] public string DisplayName { get; set; } = string.Empty;
        [JsonProperty("department")] public string Department { get; set; } = string.Empty;
        [JsonProperty("requiredCourseIds")] public List<string> RequiredCourseIds { get; set; } = new();
        [JsonProperty("minimumGpa")] public float MinimumGpa { get; set; } = 2.0f;
        [JsonProperty("graduationBenefit")] public string GraduationBenefit { get; set; } = string.Empty;
    }

    public sealed class CourseAssignmentRecord
    {
        public string AssignmentId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public int ReleaseDay { get; set; }
        public int DueDay { get; set; }
        public float MaxScore { get; set; } = 100f;
        public bool IsSubmitted { get; set; }
        public bool IsLate { get; set; }
        public float EarnedScore { get; set; }
    }

    public sealed class AttendanceRecord
    {
        public int Day { get; set; }
        public LearningMethod Method { get; set; }
        public AttendanceStatus Status { get; set; }
    }

    public sealed class StudentCourseEnrollment
    {
        public string CourseId { get; set; } = string.Empty;
        public LearningMethod LearningMethod { get; set; } = LearningMethod.OnCampus;
        public CourseEnrollmentStatus Status { get; set; } = CourseEnrollmentStatus.Enrolled;
        public int EnrolledDay { get; set; }
        public int RetakeCount { get; set; }
        public float TuitionPaid { get; set; }
        public int LastAttendedDay { get; set; } = -1;

        public List<AttendanceRecord> AttendanceHistory { get; set; } = new();
        public List<CourseAssignmentRecord> Assignments { get; set; } = new();

        public bool PracticalCompleted { get; set; }
        public bool MidtermTaken { get; set; }
        public float MidtermScore { get; set; }
        public bool FinalExamTaken { get; set; }
        public float FinalExamScore { get; set; }
        public float StudyPrepBonus { get; set; }

        public float FinalNumericScore { get; set; }
        public string LetterGrade { get; set; } = string.Empty;
        public int CreditsEarned { get; set; }
        public List<string> PreviousGradeHistory { get; set; } = new();
    }

    public sealed class StudentEducationRecord
    {
        public string StudentId { get; set; } = "player_student_1";
        public string SelectedDegreeId { get; set; } = string.Empty;
        public List<StudentCourseEnrollment> Enrollments { get; set; } = new();
        public List<string> EarnedDegreeIds { get; set; } = new();
        public float TotalTuitionPaid { get; set; }
        public float OutstandingLoanBalance { get; set; }
        public int ScholarshipsAwardedCount { get; set; }
        public float CumulativeGpa { get; set; }
        public int TotalCreditsEarned { get; set; }
    }
}
