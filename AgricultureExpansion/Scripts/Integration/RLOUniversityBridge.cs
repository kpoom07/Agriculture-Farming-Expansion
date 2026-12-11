#nullable enable
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Soft reflection bridge to RealLifeOverhaul's CareersDirector &amp; StudyFile.
    /// Zero hard assembly dependency on RLO: when RLO is installed, all 5 Agriculture &amp; Farming
    /// programs live natively inside RLO's StudyCatalogue, Campus app, and Hudson City University.
    /// </summary>
    public static class RLOUniversityBridge
    {
        // RLO StudyCatalogue course IDs allocated for Agriculture & Farming Expansion
        public const int CourseAgriScience = 46;
        public const int CourseHortHydroponics = 47;
        public const int CourseAnimalScience = 48;
        public const int CourseAgriFoodProcessing = 49;
        public const int CourseAgribusiness = 63;

        private static bool _lookupDone;
        private static Type? _careersDirectorType;
        private static PropertyInfo? _instanceProp;
        private static PropertyInfo? _studyRunningProp;
        private static PropertyInfo? _studyProp;
        private static MethodInfo? _openCampusMethod;

        private static Type? _studyFileType;
        private static MethodInfo? _holdsMethod;
        private static FieldInfo? _resultsField;

        private static Type? _enrolmentType;
        private static FieldInfo? _enrolCourseField;
        private static FieldInfo? _enrolStageField;
        private static FieldInfo? _enrolGradeField;
        private static FieldInfo? _enrolScoreField;
        private static FieldInfo? _enrolEndedField;
        private static FieldInfo? _enrolGraduatedField;

        private static bool _legacySynced;

        /// <summary>True when RealLifeOverhaul's CareersDirector type is loaded in the game.</summary>
        public static bool IsInstalled
        {
            get
            {
                EnsureLookup();
                return _careersDirectorType != null;
            }
        }

        /// <summary>True when RLO CareersDirector is active and Study system is running for the current save.</summary>
        public static bool IsAvailable => GetStudyFile() != null;

        public static void ResetSessionState()
        {
            _legacySynced = false;
        }

        private static void EnsureLookup()
        {
            if (_lookupDone)
                return;
            _lookupDone = true;

            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("RealLifeOverhaul.Careers.CareersDirector", throwOnError: false);
                    if (t == null)
                        continue;

                    _careersDirectorType = t;
                    _instanceProp = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                    _studyRunningProp = t.GetProperty("StudyRunning", BindingFlags.Public | BindingFlags.Instance);
                    _studyProp = t.GetProperty("Study", BindingFlags.Public | BindingFlags.Instance);
                    _openCampusMethod = t.GetMethod("OpenCampus", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int), typeof(string) }, null);

                    _studyFileType = asm.GetType("RealLifeOverhaul.Careers.StudyFile", throwOnError: false);
                    if (_studyFileType != null)
                    {
                        _holdsMethod = _studyFileType.GetMethod("Holds", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);
                        _resultsField = _studyFileType.GetField("Results", BindingFlags.Public | BindingFlags.Instance);
                    }

                    _enrolmentType = asm.GetType("RealLifeOverhaul.Careers.Enrolment", throwOnError: false);
                    if (_enrolmentType != null)
                    {
                        _enrolCourseField = _enrolmentType.GetField("Course", BindingFlags.Public | BindingFlags.Instance);
                        _enrolStageField = _enrolmentType.GetField("Stage", BindingFlags.Public | BindingFlags.Instance);
                        _enrolGradeField = _enrolmentType.GetField("Grade", BindingFlags.Public | BindingFlags.Instance);
                        _enrolScoreField = _enrolmentType.GetField("Score", BindingFlags.Public | BindingFlags.Instance);
                        _enrolEndedField = _enrolmentType.GetField("Ended", BindingFlags.Public | BindingFlags.Instance);
                        _enrolGraduatedField = _enrolmentType.GetField("Graduated", BindingFlags.Public | BindingFlags.Instance);
                    }
                    break;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"RLOUniversityBridge reflection lookup failed: {ex.Message}");
            }
        }

        private static object? GetCareersDirectorInstance()
        {
            EnsureLookup();
            if (_instanceProp == null)
                return null;

            try
            {
                var inst = _instanceProp.GetValue(null);
                if (inst is UnityEngine.Object uo && uo == null)
                    return null;
                return inst;
            }
            catch
            {
                return null;
            }
        }

        private static object? GetStudyFile()
        {
            var inst = GetCareersDirectorInstance();
            if (inst == null || _studyProp == null)
                return null;

            try
            {
                if (_studyRunningProp != null && _studyRunningProp.GetValue(inst) is bool running && !running)
                    return null;
                return _studyProp.GetValue(inst);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Opens RLO's Campus phone app.</summary>
        public static bool TryOpenRLOCampusApp(int tab = 0, string? pick = null)
        {
            var inst = GetCareersDirectorInstance();
            if (inst == null || _openCampusMethod == null)
                return false;

            try
            {
                _openCampusMethod.Invoke(inst, new object?[] { tab, pick });
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to open RLO Campus app: {ex.Message}");
                return false;
            }
        }

        /// <summary>Returns true if the player has passed the given RLO StudyCatalogue course ID.</summary>
        public static bool HoldsCourse(int rloCourseId)
        {
            var study = GetStudyFile();
            if (study == null || _holdsMethod == null)
                return false;

            try
            {
                return _holdsMethod.Invoke(study, new object[] { rloCourseId }) is bool holds && holds;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// One-time migration for saves that earned Agriculture degrees/courses before the RLO university merge.
        /// </summary>
        public static int SyncLegacyEducationToRLO(StudentEducationRecord? edu, int currentDay)
        {
            if (_legacySynced || edu == null)
                return 0;

            var study = GetStudyFile();
            var holdsMethod = _holdsMethod;
            if (study == null || holdsMethod == null || _resultsField == null || _enrolmentType == null)
                return 0;

            _legacySynced = true;
            int migrated = 0;

            try
            {
                if (_resultsField.GetValue(study) is not IList results)
                    return 0;

                bool HasLegacyCourse(string id) => edu.Enrollments.Any(e =>
                    string.Equals(e.CourseId, id, StringComparison.OrdinalIgnoreCase) &&
                    e.Status == CourseEnrollmentStatus.Passed);

                void GrantIfNeeded(int rloCourseId, bool condition)
                {
                    if (!condition)
                        return;
                    if (holdsMethod.Invoke(study, new object[] { rloCourseId }) is bool holds && holds)
                        return;

                    var enrol = Activator.CreateInstance(_enrolmentType);
                    if (enrol == null)
                        return;

                    _enrolCourseField?.SetValue(enrol, rloCourseId);
                    _enrolStageField?.SetValue(enrol, 2); // EnrolStage.Passed == 2
                    _enrolGradeField?.SetValue(enrol, 3); // UpperSecond / Distinction
                    _enrolScoreField?.SetValue(enrol, 75);
                    _enrolEndedField?.SetValue(enrol, Math.Max(1, currentDay));
                    _enrolGraduatedField?.SetValue(enrol, true);
                    results.Add(enrol);
                    migrated++;
                }

                GrantIfNeeded(CourseAgriScience, edu.EarnedDegreeIds.Contains("bs_agri_science"));
                GrantIfNeeded(CourseHortHydroponics, edu.EarnedDegreeIds.Contains("bs_hort_hydro"));
                GrantIfNeeded(CourseAnimalScience, edu.EarnedDegreeIds.Contains("bs_animal_science"));
                GrantIfNeeded(CourseAgriFoodProcessing, HasLegacyCourse("FPR202") || HasLegacyCourse("FPR203"));
                GrantIfNeeded(CourseAgribusiness, edu.EarnedDegreeIds.Contains("bs_agribusiness"));

                if (migrated > 0)
                    ModLogger.Info($"Migrated {migrated} legacy Agriculture qualification(s) into RealLifeOverhaul Campus.");
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to migrate legacy Agriculture qualifications to RLO: {ex.Message}");
            }

            return migrated;
        }
    }
}
