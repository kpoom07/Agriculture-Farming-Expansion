#nullable enable
using System;
using System.Collections.Generic;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using Newtonsoft.Json;

namespace AgricultureExpansion.Core
{
    /// <summary>
    /// Versioned per-save persistence stored cleanly in SaveGameManager.Current.modData["agrifarm_save_v1"].
    /// Handles schema migrations and protects against duplicate ticks or corrupted payloads.
    /// </summary>
    public sealed class FarmSaveManager
    {
        public const string SaveKey = "agrifarm_save_v1";
        public const int CurrentSchemaVersion = 2;

        public FarmSaveData CurrentData { get; private set; } = new();

        public void LoadFromCurrentGame()
        {
            CurrentData = new FarmSaveData { SchemaVersion = CurrentSchemaVersion };

            try
            {
                var game = SaveGameManager.Current;
                if (game == null || game.modData == null)
                    return;

                if (!game.modData.TryGetValue(SaveKey, out var json) || string.IsNullOrWhiteSpace(json))
                    return;

                CurrentData = DeserializeAndMigrate(json);
                ModLogger.Info($"Loaded FarmSaveData v{CurrentData.SchemaVersion} ({CurrentData.Farms.Count} farm(s), LastDay={CurrentData.LastProcessedDay}).");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to load FarmSaveData; initializing clean state.", ex);
                CurrentData = new FarmSaveData { SchemaVersion = CurrentSchemaVersion };
            }
        }

        public void SaveToCurrentGame(bool markGameDirty = false)
        {
            try
            {
                var game = SaveGameManager.Current;
                if (game == null)
                    return;

                game.modData ??= new Dictionary<string, string>();
                CurrentData.SchemaVersion = CurrentSchemaVersion;
                game.modData[SaveKey] = Serialize(CurrentData);

                if (markGameDirty)
                    SaveGameManager.MarkChange();
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to save FarmSaveData", ex);
            }
        }

        public static string Serialize(FarmSaveData data)
        {
            return JsonConvert.SerializeObject(data, Formatting.None);
        }

        public static FarmSaveData DeserializeAndMigrate(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new FarmSaveData { SchemaVersion = CurrentSchemaVersion };

            var data = JsonConvert.DeserializeObject<FarmSaveData>(json) ?? new FarmSaveData();
            data.Farms ??= new List<FarmFacilityData>();
            data.Competitors ??= new List<CompetitorCompanyData>();
            data.MarketSnapshots ??= new List<ProductMarketSnapshot>();
            data.MarketNews ??= new List<MarketNewsEvent>();
            data.Education ??= new StudentEducationRecord();
            data.Education.Enrollments ??= new List<StudentCourseEnrollment>();
            data.Education.EarnedDegreeIds ??= new List<string>();

            foreach (var farm in data.Farms)
            {
                farm.Stations ??= new List<FarmStationState>();
                farm.Alerts ??= new List<FarmAlert>();
                farm.TodayKpi ??= new FarmDailyKpi();
                farm.KpiHistory ??= new List<FarmDailyKpi>();
                farm.ItemDispatchRules ??= new List<FarmItemDispatchRule>();
            }

            if (data.SchemaVersion < CurrentSchemaVersion)
            {
                data.SchemaVersion = CurrentSchemaVersion;
            }

            return data;
        }
    }
}
