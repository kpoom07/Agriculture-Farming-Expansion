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

                foreach (var person in people)
                {
                    if (person == null)
                        continue;

                    var pType = person.GetType();
                    var atReg = pType.GetField("At")?.GetValue(person) as BuildingRegistration;
                    if (atReg == null || !atReg.HasValidAddress)
                        continue;

                    string personAddr = $"{atReg.Address.streetNumber} {atReg.Address.streetName}".Trim();
                    if (!string.Equals(personAddr, addressKey, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var gameEmp = pType.GetField("Game")?.GetValue(person) as EmployeeInstance;
                    var profile = pType.GetField("File")?.GetValue(person);
                    string name = pType.GetField("Name")?.GetValue(person) as string ?? string.Empty;

                    int roleId = -1;
                    string profileId = string.Empty;
                    float wage = 28f;

                    if (profile != null)
                    {
                        var prType = profile.GetType();
                        if (prType.GetField("Role")?.GetValue(profile) is int r)
                            roleId = r;
                        if (prType.GetField("Id")?.GetValue(profile) is string pid)
                            profileId = pid;
                        if (string.IsNullOrWhiteSpace(name) && prType.GetField("Name")?.GetValue(profile) is string pname)
                            name = pname;
                        if (prType.GetField("Wage")?.GetValue(profile) is int cents && cents > 0)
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
