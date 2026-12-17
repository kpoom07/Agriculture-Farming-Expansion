#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using AgricultureExpansion.Core;
using AgricultureExpansion.Education;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Models;
using AgricultureExpansion.Plugin;
using AgricultureExpansion.UI;
using AgricultureExpansion.Utilities;
using BAModAPI;
using BigAmbitions.Mods;
using UI.Notification;

[assembly: RegisterModClass(typeof(AgriFarmInitMod))]
[assembly: RegisterModClass(typeof(AgriFarmCityMod))]
[assembly: RegisterModClass(typeof(AgriFarmBlueprintMod))]

namespace AgricultureExpansion.Plugin
{
    public static class AgriModSettings
    {
        public static bool EnableFarmingSystem { get; set; } = true;
        public static bool RequireStaffForFarmWork { get; set; } = true;
        public static bool RequireConnectedProductionLines { get; set; } = true;
        public static bool EnablePestEvents { get; set; } = true;
        public static bool EnableDailyUpkeep { get; set; } = true;
        public static bool EnableCompetitors { get; set; } = true;
        public static bool EnableEducation { get; set; } = true;
        public static float GrowthSpeedMultiplier { get; set; } = 1.0f;
        public static float PestRiskMultiplier { get; set; } = 1.0f;
        public static float CompetitorAggressiveness { get; set; } = 1.0f;

        public static bool ShowDebugLogs
        {
            get => ModLogger.ShowDebugLogs;
            set
            {
                ModLogger.ShowDebugLogs = value;
                FarmPerfDiagnostics.Enabled = value;
            }
        }
    }

    [ModEntryOnInitializationLoad]
    public sealed class AgriFarmInitMod : IModBigAmbitions
    {
        internal static readonly GameBusinessTypeRegistrar BusinessTypeRegistrar = new();
        internal static readonly GameEquipmentRegistrar EquipmentRegistrar = new();
        internal static readonly GameProductAdapter ProductAdapter = new();
        private string? _registeredModId;

        public string[] RelativeAssetBundlePaths => Array.Empty<string>();

        public Task OnLoadAsync(ModContext context)
        {
            _registeredModId = context.ModId;
            ModLogger.Initialize(context.Logger);
            ModLoc.LoadFallbackLocales(context.ModRootPath);
            GameItemVisualHelper.SetModRootPath(context.ModRootPath);

            var config = FarmConfigLoader.LoadOrGetCached(context.ModRootPath);
            BusinessTypeRegistrar.TryRegisterAll(config);
            EquipmentRegistrar.RegisterItemsEarly(config);
            ProductAdapter.RegisterAllModProducts();

            try
            {
                var options = new ModOptions()
                    .AddHeader("agrifarm.options.header")
                    .AddToggle("agrifarm_enable", "agrifarm.options.enable_mod", AgriModSettings.EnableFarmingSystem,
                        v => AgriModSettings.EnableFarmingSystem = v)
                    .AddToggle("agrifarm_require_staff", "agrifarm.options.require_staff", AgriModSettings.RequireStaffForFarmWork,
                        v => AgriModSettings.RequireStaffForFarmWork = v)
                    .AddToggle("agrifarm_require_connections", "agrifarm.options.require_connections", AgriModSettings.RequireConnectedProductionLines,
                        v => AgriModSettings.RequireConnectedProductionLines = v)
                    .AddToggle("agrifarm_enable_pests", "agrifarm.options.enable_pests", AgriModSettings.EnablePestEvents,
                        v => AgriModSettings.EnablePestEvents = v)
                    .AddToggle("agrifarm_enable_upkeep", "agrifarm.options.enable_upkeep", AgriModSettings.EnableDailyUpkeep,
                        v => AgriModSettings.EnableDailyUpkeep = v)
                    .AddToggle("agrifarm_enable_competitors", "agrifarm.options.enable_competitors", AgriModSettings.EnableCompetitors,
                        v => AgriModSettings.EnableCompetitors = v)
                    .AddToggle("agrifarm_enable_education", "agrifarm.options.enable_education", AgriModSettings.EnableEducation,
                        v => AgriModSettings.EnableEducation = v)
                    .AddSplitter()
                    .AddSlider("agrifarm_growth_speed", "agrifarm.options.growth_speed", 25, 300, 100,
                        v => AgriModSettings.GrowthSpeedMultiplier = v / 100f, "agrifarm.options.percent_value")
                    .AddSlider("agrifarm_pest_rate", "agrifarm.options.pest_rate", 0, 250, 100,
                        v => AgriModSettings.PestRiskMultiplier = v / 100f, "agrifarm.options.percent_value")
                    .AddSlider("agrifarm_comp_agg", "agrifarm.options.comp_agg", 25, 200, 100,
                        v => AgriModSettings.CompetitorAggressiveness = v / 100f, "agrifarm.options.percent_value")
                    .AddToggle("agrifarm_debug_logs", "agrifarm.options.debug_logs", AgriModSettings.ShowDebugLogs,
                        v => AgriModSettings.ShowDebugLogs = v);

                OptionsService.Register(context.ModId, options);
                ModLogger.Info($"Agriculture & Farming Expansion initialized (ModId={context.ModId}).");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to register Agriculture Expansion Mod Options", ex);
            }

            return Task.CompletedTask;
        }

        public Task OnUnloadAsync()
        {
            ProductAdapter.UnregisterAll();
            EquipmentRegistrar.UnregisterAll();
            BusinessTypeRegistrar.UnregisterAll();

            if (!string.IsNullOrEmpty(_registeredModId))
            {
                try { OptionsService.RemoveModOptions(_registeredModId); } catch { }
            }

            FarmConfigLoader.ClearCache();
            ModLogger.Info("Agriculture & Farming Expansion init module unloaded.");
            return Task.CompletedTask;
        }
    }

    [ModEntryOnBlueprintCreatorLoad]
    public sealed class AgriFarmBlueprintMod : IModBigAmbitions
    {
        public string[] RelativeAssetBundlePaths => Array.Empty<string>();

        public Task OnLoadAsync(ModContext context)
        {
            ModLogger.Initialize(context.Logger);
            ModLoc.LoadFallbackLocales(context.ModRootPath);
            GameItemVisualHelper.SetModRootPath(context.ModRootPath);

            var config = FarmConfigLoader.LoadOrGetCached(context.ModRootPath);
            AgriFarmInitMod.BusinessTypeRegistrar.TryRegisterAll(config);
            AgriFarmInitMod.EquipmentRegistrar.EnsurePrefabsMapped(config);
            AgriFarmInitMod.ProductAdapter.RegisterAllModProducts();
            AgriBlueprintWarningRefresher.EnsureCreated();
            ModLogger.Info("Agriculture & Farming Expansion prefabs mapped for Blueprint Creator.");
            return Task.CompletedTask;
        }

        public Task OnUnloadAsync()
        {
            AgriBlueprintWarningRefresher.DestroyIfExists();
            return Task.CompletedTask;
        }
    }

    [ModEntryOnCityLoad]
    public sealed class AgriFarmCityMod : IModBigAmbitions
    {
        private FarmSaveManager? _saveManager;
        private FarmSimulationCoordinator? _coordinator;
        private FarmDashboardUI? _dashboardUi;
        private BizManFarmInventoryBridge? _bizManInventoryBridge;
        private AgriUniversityPhoneApp? _universityApp;
        private FarmWorldController? _worldController;
        private AgriUniversityCampusController? _campusController;
        private bool _eventsSubscribed;

        public string[] RelativeAssetBundlePaths => Array.Empty<string>();

        public Task OnLoadAsync(ModContext context)
        {
            ModLogger.Initialize(context.Logger);
            ModLoc.LoadFallbackLocales(context.ModRootPath);
            GameItemVisualHelper.SetModRootPath(context.ModRootPath);

            if (!AgriModSettings.EnableFarmingSystem)
                return Task.CompletedTask;

            var config = FarmConfigLoader.LoadOrGetCached(context.ModRootPath);
            AgriFarmInitMod.BusinessTypeRegistrar.TryRegisterAll(config);
            AgriFarmInitMod.BusinessTypeRegistrar.MigrateLegacyBusinessTypes();
            AgriFarmInitMod.BusinessTypeRegistrar.EnsureRecruitmentPatched();
            AgriFarmInitMod.EquipmentRegistrar.RegisterCitySupplyAndPrefabs(config);
            AgriFarmInitMod.ProductAdapter.RegisterAllModProducts();

            _saveManager = new FarmSaveManager();
            _saveManager.LoadFromCurrentGame();

            var worldAdapter = new GameFarmWorldAdapter(config);
            worldAdapter.MigrateLegacyNestedPalletCargo();
            var economyAdapter = new GameEconomyAdapter();
            var eduAdapter = new AgriEducationAdapter();
            var rivalWorldAdapter = new GameRivalFarmBuilder();
            _coordinator = new FarmSimulationCoordinator(config, worldAdapter, economyAdapter, eduAdapter, rivalWorldAdapter);
            _coordinator.SyncWithNativeWorld(_saveManager.CurrentData, TimeHelper.CurrentDay);
            if (AgriModSettings.EnableCompetitors)
                _coordinator.Competitors.EnsureInitialized(_saveManager.CurrentData, TimeHelper.CurrentDay);

            RLOUniversityBridge.ResetSessionState();
            AgriUniversityService.ExternalCourseHoldsProvider = RLOUniversityBridge.HoldsCourse;
            SubscribeEvents();
            _dashboardUi = FarmDashboardUI.Create(_coordinator, _saveManager);
            _bizManInventoryBridge = BizManFarmInventoryBridge.Create();
            _worldController = FarmWorldController.Create(_coordinator, _saveManager);

            if (RLOUniversityBridge.IsInstalled)
            {
                _universityApp = null;
                _campusController = null;
                RLOUniversityBridge.SyncLegacyEducationToRLO(_saveManager.CurrentData.Education, TimeHelper.CurrentDay);
            }
            else
            {
                _universityApp = AgriUniversityPhoneApp.Create(_coordinator, _saveManager);
                _campusController = AgriUniversityCampusController.Create(eduAdapter);
            }

            var compat = worldAdapter.GetCompatibilityInfo();
            ModLogger.Info($"Agriculture & Farming Expansion city module loaded (Day={TimeHelper.CurrentDay}, RLO={compat.IsRLODetected}, UniMergedToRLO={RLOUniversityBridge.IsInstalled}).");
            return Task.CompletedTask;
        }

        public Task OnUnloadAsync()
        {
            UnsubscribeEvents();

            if (_dashboardUi != null)
            {
                UnityEngine.Object.Destroy(_dashboardUi.gameObject);
                _dashboardUi = null;
            }

            if (_bizManInventoryBridge != null)
            {
                UnityEngine.Object.Destroy(_bizManInventoryBridge.gameObject);
                _bizManInventoryBridge = null;
            }

            if (_universityApp != null)
            {
                UnityEngine.Object.Destroy(_universityApp.gameObject);
                _universityApp = null;
            }

            if (_worldController != null)
            {
                UnityEngine.Object.Destroy(_worldController.gameObject);
                _worldController = null;
            }

            if (_campusController != null)
            {
                UnityEngine.Object.Destroy(_campusController.gameObject);
                _campusController = null;
            }

            AgriFarmInitMod.EquipmentRegistrar.ResetCityHooks();
            FarmPerfDiagnostics.Reset();
            _coordinator = null;
            _saveManager = null;
            return Task.CompletedTask;
        }

        private void SubscribeEvents()
        {
            if (_eventsSubscribed) return;
            GlobalEvents.onNewHour += OnNewHour;
            GlobalEvents.onNewDay += OnNewDay;
            GlobalEvents.onSaveGame += OnSaveGame;
            GlobalEvents.onBuildingRegistrationChange += OnBuildingChanged;
            GlobalEvents.onGameUnloaded += OnGameUnloaded;
            _eventsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_eventsSubscribed) return;
            GlobalEvents.onNewHour -= OnNewHour;
            GlobalEvents.onNewDay -= OnNewDay;
            GlobalEvents.onSaveGame -= OnSaveGame;
            GlobalEvents.onBuildingRegistrationChange -= OnBuildingChanged;
            GlobalEvents.onGameUnloaded -= OnGameUnloaded;
            _eventsSubscribed = false;
        }

        private void OnBuildingChanged(Address _)
        {
            if (_coordinator == null || _saveManager == null) return;
            try
            {
                _coordinator.SyncWithNativeWorld(_saveManager.CurrentData, TimeHelper.CurrentDay);
                if (AgriModSettings.EnableCompetitors)
                    _coordinator.Competitors.ReconcileExistingPhysicalFacilities(_saveManager.CurrentData, TimeHelper.CurrentDay);
                _saveManager.SaveToCurrentGame(markGameDirty: false);
                FarmWorldController.MarkVisualStateDirty();
                _dashboardUi?.RefreshView();
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error syncing farms on building change", ex);
            }
        }

        private void OnNewHour()
        {
            if (_coordinator == null || _saveManager == null) return;
            using var _pm = FarmPerfDiagnostics.MarkerHourlyTick.Auto();
            using var _sw = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.HourlyTick);
            try
            {
                var summary = _coordinator.ProcessHourlyTick(
                    _saveManager.CurrentData,
                    TimeHelper.CurrentDay,
                    TimeHelper.CurrentHour,
                    AgriModSettings.GrowthSpeedMultiplier,
                    AgriModSettings.RequireStaffForFarmWork,
                    AgriModSettings.RequireConnectedProductionLines);

                if (summary.Processed)
                {
                    _saveManager.SaveToCurrentGame(markGameDirty: false);
                    FarmWorldController.MarkVisualStateDirty();
                    _dashboardUi?.RefreshView();
                    _universityApp?.RefreshView();

                    if (summary.AnyStorageFull)
                    {
                        try
                        {
                            Notifications.Show(NotificationType.Warning, "agrifarm.notif.storage_full", null, 5f,
                                $"agrifarm_full_{TimeHelper.CurrentDay}_{TimeHelper.CurrentHour}",
                                () => _dashboardUi?.OpenToTab(FarmDashboardTab.Overview), false, false);
                        }
                        catch { }
                    }

                    // Migrate legacy Agriculture qualifications to RLO once Study is running, or remind standalone classes
                    if (RLOUniversityBridge.IsInstalled)
                    {
                        RLOUniversityBridge.SyncLegacyEducationToRLO(_saveManager.CurrentData.Education, TimeHelper.CurrentDay);
                    }
                    else if (AgriModSettings.EnableEducation)
                    {
                        int dow = AgriUniversityService.GetDayOfWeek(TimeHelper.CurrentDay);
                        int hr = TimeHelper.CurrentHour;
                        var startingClass = _saveManager.CurrentData.Education.Enrollments
                            .FirstOrDefault(e => e.Status == CourseEnrollmentStatus.Enrolled &&
                                                 _coordinator.Config.GetCourse(e.CourseId) is { } c &&
                                                 c.ScheduleDay == dow && c.StartHour == hr);
                        if (startingClass != null)
                        {
                            try
                            {
                                Notifications.Show(NotificationType.Info, "agrifarm.notif.class_starting", null, 6f,
                                    $"agrifarm_class_{startingClass.CourseId}_{TimeHelper.CurrentDay}_{hr}",
                                    () => _universityApp?.OpenToTab(AgriUniTab.Enrolled), true, false);
                            }
                            catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in OnNewHour farm tick", ex);
            }
        }

        private void OnNewDay()
        {
            if (_coordinator == null || _saveManager == null) return;
            using var _pm = FarmPerfDiagnostics.MarkerDailyTick.Auto();
            using var _sw = FarmPerfDiagnostics.Measure(FarmPerfDiagnostics.MetricSlot.DailyTick);
            try
            {
                var summary = _coordinator.ProcessDailyTick(
                    _saveManager.CurrentData,
                    TimeHelper.CurrentDay,
                    AgriModSettings.EnableDailyUpkeep,
                    AgriModSettings.EnablePestEvents,
                    AgriModSettings.PestRiskMultiplier,
                    rng: null,
                    enableCompetitors: AgriModSettings.EnableCompetitors,
                    competitorAggressiveness: AgriModSettings.CompetitorAggressiveness);

                if (summary.Processed)
                {
                    _saveManager.SaveToCurrentGame(markGameDirty: false);
                    FarmWorldController.MarkVisualStateDirty();
                    _dashboardUi?.RefreshView();
                    _universityApp?.RefreshView();

                    if (summary.AnyPestOutbreak)
                    {
                        try
                        {
                            Notifications.Show(NotificationType.Warning, "agrifarm.notif.pest_outbreak", null, 6f,
                                $"agrifarm_pest_{TimeHelper.CurrentDay}",
                                () => _dashboardUi?.OpenToTab(FarmDashboardTab.Biosecurity), true, false);
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in OnNewDay farm tick", ex);
            }
        }

        private void OnSaveGame()
        {
            try { _saveManager?.SaveToCurrentGame(markGameDirty: false); }
            catch (Exception ex) { ModLogger.Error("Error saving farm data", ex); }
        }

        private void OnGameUnloaded() => UnsubscribeEvents();
    }
}
