#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using Newtonsoft.Json;

namespace AgricultureExpansion.Core
{
    public static class FarmConfigLoader
    {
        private static FarmConfigDatabase? _cached;

        public static FarmConfigDatabase LoadOrGetCached(string modRootPath)
        {
            if (_cached != null)
                return _cached;

            var db = new FarmConfigDatabase();
            string dataDir = Path.Combine(modRootPath, "Data");

            db.Crops = LoadList<CropDefinition>(Path.Combine(dataDir, "crops.json"));
            db.Animals = LoadList<AnimalDefinition>(Path.Combine(dataDir, "animals.json"));
            db.Recipes = LoadList<RecipeDefinition>(Path.Combine(dataDir, "recipes.json"));
            db.Equipment = LoadList<EquipmentDefinition>(Path.Combine(dataDir, "equipment.json"));
            db.Balance = LoadObject<BalanceConfig>(Path.Combine(dataDir, "balance.json")) ?? new BalanceConfig();

            ModLogger.Info($"Loaded FarmConfigDatabase: {db.Crops.Count} crops, {db.Animals.Count} animals, {db.Recipes.Count} recipes, {db.Equipment.Count} equipment.");
            _cached = db;
            return db;
        }

        public static void ClearCache() => _cached = null;

        private static List<T> LoadList<T>(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    ModLogger.Warn($"Config file missing: '{path}'");
                    return new List<T>();
                }
                var raw = File.ReadAllText(path);
                return JsonConvert.DeserializeObject<List<T>>(raw) ?? new List<T>();
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to load config list '{path}'", ex);
                return new List<T>();
            }
        }

        private static T? LoadObject<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path))
                {
                    ModLogger.Warn($"Config file missing: '{path}'");
                    return null;
                }
                var raw = File.ReadAllText(path);
                return JsonConvert.DeserializeObject<T>(raw);
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to load config object '{path}'", ex);
                return null;
            }
        }
    }
}
