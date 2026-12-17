#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AgricultureExpansion.Utilities;
using Entities;

namespace AgricultureExpansion.Integration
{
    public sealed class FarmRLOPersonSnapshot
    {
        public string NativeEmployeeId { get; set; } = string.Empty;
        public string ProfileId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public int RoleId { get; set; } = -1;
        public float HourlyWage { get; set; } = 28f;
        public bool IsOffGamePayroll { get; set; }
    }

    /// <summary>
    /// Soft reflection bridge to RealLifeOverhaul's TechDirector ("Open Roles" / "เปิดตำแหน่งงาน" app & People roster).
    /// Zero hard assembly dependency on RLO: works automatically when RLO is installed and no-ops otherwise.
    /// </summary>
    public static class RLOHiringBridge
    {
        public static readonly string[] RLOInGameProfessionalSkills =
        {
            "ba:skill_programmer",
            "ba:skill_graphicdesigner",
            "ba:skill_customerservice",
            "ba:skill_hrmanager",
            "ba:skill_headhunter",
            "ba:skill_lawyer"
        };

        private static PropertyInfo? _instanceProp;
        private static PropertyInfo? _peopleProp;
        private static MethodInfo? _openRolesMethod;
        private static bool _lookupDone;

        // Cached person & profile FieldInfos (populated once on first RLO person seen, avoiding GetField() per loop iteration)
        private static Type? _cachedPersonType;
        private static FieldInfo? _personAtField;
        private static FieldInfo? _personGameField;
        private static FieldInfo? _personFileField;
        private static FieldInfo? _personNameField;
        private static Type? _cachedProfileType;
        private static FieldInfo? _profileRoleField;
        private static FieldInfo? _profileIdField;
        private static FieldInfo? _profileNameField;
        private static FieldInfo? _profileWageField;

        private static void EnsurePersonFieldsCached(Type pType)
        {
            if (_cachedPersonType == pType) return;
            _cachedPersonType = pType;
            _personAtField = pType.GetField("At");
            _personGameField = pType.GetField("Game");
            _personFileField = pType.GetField("File");
            _personNameField = pType.GetField("Name");
        }

        private static void EnsureProfileFieldsCached(Type prType)
        {
            if (_cachedProfileType == prType) return;
            _cachedProfileType = prType;
            _profileRoleField = prType.GetField("Role");
            _profileIdField = prType.GetField("Id");
            _profileNameField = prType.GetField("Name");
            _profileWageField = prType.GetField("Wage");
        }

        public static bool IsAvailable => GetTechDirectorInstance() != null;

        private static object? GetTechDirectorInstance()
        {
            if (!_lookupDone)
            {
                _lookupDone = true;
                try
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        var t = asm.GetType("RealLifeOverhaul.Tech.TechDirector", throwOnError: false);
                        if (t != null)
                        {
                            _instanceProp = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                            _peopleProp = t.GetProperty("People", BindingFlags.Public | BindingFlags.Instance);
                            _openRolesMethod = t.GetMethod("OpenRoles", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int), typeof(string) }, null);
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"Agriculture RLOHiringBridge lookup failed: {ex.Message}");
                }
            }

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

        /// <summary>
        /// Opens RealLifeOverhaul's own "Open Roles" ("เปิดตำแหน่งงาน") phone app.
        /// Tabs: 0=Team, 1=Jobs, 2=Applicants, 3=Market, 4=Search.
        /// </summary>
        public static bool TryOpenRLORolesApp(int tab = 1, string? pick = null)
        {
            var inst = GetTechDirectorInstance();
            if (inst == null || _openRolesMethod == null)
                return false;

            try
            {
                _openRolesMethod.Invoke(inst, new object?[] { tab, pick });
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to open RLO Open Roles app from AgricultureExpansion: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Zero-allocation fast check for whether any off-payroll RLO professional is assigned to the given address.
        /// </summary>
        public static bool HasOffPayrollRLOStaffAtAddress(int streetNumber, string streetName)
        {
            if (string.IsNullOrEmpty(streetName))
                return false;

            var inst = GetTechDirectorInstance();
            if (inst == null || _peopleProp == null)
                return false;

            try
            {
                if (_peopleProp.GetValue(inst) is not IEnumerable people)
                    return false;

                foreach (var person in people)
                {
                    if (person == null)
                        continue;

                    EnsurePersonFieldsCached(person.GetType());
                    var atReg = _personAtField?.GetValue(person) as BuildingRegistration;
                    if (atReg == null || !atReg.HasValidAddress || atReg.Address == null)
                        continue;

                    if (atReg.Address.streetNumber != streetNumber ||
                        !string.Equals(atReg.Address.streetName, streetName, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var gameEmp = _personGameField?.GetValue(person) as EmployeeInstance;
                    if (gameEmp == null)
                        return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// Reads all RLO professionals assigned to the given farm address (both in-game EmployeeInstances
        /// and RLO payroll-only professionals).
        /// </summary>
        public static List<FarmRLOPersonSnapshot> GetRLOPeopleAtAddress(string addressKey)
        {
            var result = new List<FarmRLOPersonSnapshot>();
            if (string.IsNullOrWhiteSpace(addressKey))
                return result;

            var inst = GetTechDirectorInstance();
            if (inst == null || _peopleProp == null)
                return result;

            try
            {
                if (_peopleProp.GetValue(inst) is not IEnumerable people)
                    return result;

                bool parsedTarget = GameFarmWorldAdapter.TryParseAddressKey(addressKey, out int targetNum, out string targetStreet);

                foreach (var person in people)
                {
                    if (person == null)
                        continue;

                    EnsurePersonFieldsCached(person.GetType());
                    var atReg = _personAtField?.GetValue(person) as BuildingRegistration;
                    if (atReg == null || !atReg.HasValidAddress || atReg.Address == null)
                        continue;

                    if (parsedTarget)
                    {
                        if (atReg.Address.streetNumber != targetNum ||
                            !string.Equals(atReg.Address.streetName, targetStreet, StringComparison.OrdinalIgnoreCase))
                            continue;
                    }
                    else
                    {
                        string personAddr = $"{atReg.Address.streetNumber} {atReg.Address.streetName}".Trim();
                        if (!string.Equals(personAddr, addressKey, StringComparison.OrdinalIgnoreCase))
                            continue;
                    }

                    var gameEmp = _personGameField?.GetValue(person) as EmployeeInstance;
                    var profile = _personFileField?.GetValue(person);
                    string name = _personNameField?.GetValue(person) as string ?? string.Empty;

                    int roleId = -1;
                    string profileId = string.Empty;
                    float wage = 28f;

                    if (profile != null)
                    {
                        EnsureProfileFieldsCached(profile.GetType());
                        if (_profileRoleField?.GetValue(profile) is int r)
                            roleId = r;
                        if (_profileIdField?.GetValue(profile) is string pid)
                            profileId = pid;
                        if (string.IsNullOrWhiteSpace(name) && _profileNameField?.GetValue(profile) is string pname)
                            name = pname;
                        if (_profileWageField?.GetValue(profile) is int cents && cents > 0)
                            wage = cents / 100f;
                    }

                    result.Add(new FarmRLOPersonSnapshot
                    {
                        NativeEmployeeId = gameEmp?.id ?? string.Empty,
                        ProfileId = profileId,
                        FullName = string.IsNullOrWhiteSpace(name) ? (gameEmp?.characterData?.name ?? "RLO Staff") : name,
                        RoleId = roleId,
                        HourlyWage = gameEmp != null ? gameEmp.hourlyWage : wage,
                        IsOffGamePayroll = gameEmp == null
                    });
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Error reading RLO People roster for farm '{addressKey}': {ex.Message}");
            }

            return result;
        }
    }
}
