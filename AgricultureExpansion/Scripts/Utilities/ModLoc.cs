#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Localizor;
using Newtonsoft.Json;

namespace AgricultureExpansion.Utilities
{
    public static class ModLoc
    {
        private static readonly Dictionary<string, string> EnFallback = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> ThFallback = new(StringComparer.OrdinalIgnoreCase);

        public static void LoadFallbackLocales(string modRootPath)
        {
            if (string.IsNullOrWhiteSpace(modRootPath))
                return;

            LoadFile(Path.Combine(modRootPath, "Locales", "en.json"), EnFallback);
            LoadFile(Path.Combine(modRootPath, "Locales", "th.json"), ThFallback);
        }

        private static void LoadFile(string path, Dictionary<string, string> target)
        {
            try
            {
                if (!File.Exists(path))
                    return;

                var raw = File.ReadAllText(path);
                var parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(raw);
                if (parsed == null)
                    return;

                target.Clear();
                foreach (var kv in parsed)
                    target[kv.Key] = kv.Value;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to load fallback locale '{path}': {ex.Message}");
            }
        }

        public static string Get(string key, params object[] args)
        {
            if (string.IsNullOrWhiteSpace(key))
                return string.Empty;

            string? resolved = null;
            try
            {
                var native = LocalizorManager.GetLocalization(key);
                if (!string.IsNullOrWhiteSpace(native) && !string.Equals(native, key, StringComparison.OrdinalIgnoreCase))
                    resolved = native;
            }
            catch { }

            if (string.IsNullOrEmpty(resolved))
            {
                bool preferThai = false;
                try
                {
                    preferThai = string.Equals(LocalizorManager.LoadedLocale, "th", StringComparison.OrdinalIgnoreCase);
                }
                catch { }

                if (preferThai && ThFallback.TryGetValue(key, out var thVal))
                    resolved = thVal;
                else if (EnFallback.TryGetValue(key, out var enVal))
                    resolved = enVal;
                else
                    resolved = key;
            }

            if (args != null && args.Length > 0)
            {
                try { return string.Format(resolved!, args); }
                catch { return resolved!; }
            }

            return resolved!;
        }
    }
}
