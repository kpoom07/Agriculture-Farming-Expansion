#nullable enable
using System;
using BAModAPI;

namespace AgricultureExpansion.Utilities
{
    public static class ModLogger
    {
        private const string Prefix = "[AgricultureExpansion] ";
        private static IModLogger? _logger;
        public static bool ShowDebugLogs { get; set; }

        public static void Initialize(IModLogger? logger)
        {
            _logger = logger;
        }

        public static void Info(string message)
        {
            if (_logger != null)
                _logger.Info(Prefix + message);
            else
                Console.WriteLine(Prefix + message);
        }

        public static void DebugLog(string message)
        {
            if (!ShowDebugLogs)
                return;

            Info("[DEBUG] " + message);
        }

        public static void Warn(string message)
        {
            if (_logger != null)
                _logger.Warn(Prefix + message);
            else
                Console.WriteLine(Prefix + "[WARN] " + message);
        }

        public static void Error(string message, Exception? ex = null)
        {
            string full = ex == null ? message : $"{message}: {ex.Message}\n{ex.StackTrace}";
            if (_logger != null)
                _logger.Error(Prefix + full);
            else
                Console.Error.WriteLine(Prefix + "[ERROR] " + full);
        }
    }
}
