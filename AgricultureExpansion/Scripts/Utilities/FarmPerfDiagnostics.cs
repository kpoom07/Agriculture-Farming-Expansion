#nullable enable
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace AgricultureExpansion.Utilities
{
    /// <summary>
    /// Lightweight performance profiler &amp; CSV diagnostic logger for AgricultureExpansion.
    /// Zero allocation when disabled; when enabled, records per-system Stopwatch timings,
    /// Unity ProfilerMarkers, frame-time percentiles (Avg/P95/P99, 1% low FPS), and GC heap/Gen0 stats.
    /// </summary>
    public static class FarmPerfDiagnostics
    {
        public static bool Enabled { get; set; }

        // Unity 2022.3 ProfilerMarkers (zero overhead when Unity Profiler is not attached)
        public static readonly ProfilerMarker MarkerWorldUpdate = new("Farm.World.Update");
        public static readonly ProfilerMarker MarkerLayoutCheck = new("Farm.Layout.Check");
        public static readonly ProfilerMarker MarkerShelfPatch = new("Farm.ShelfVisual.Patch");
        public static readonly ProfilerMarker MarkerRequirementEval = new("Farm.Requirement.Eval");
        public static readonly ProfilerMarker MarkerWorkerNav = new("Farm.Worker.Nav");
        public static readonly ProfilerMarker MarkerVisualSync = new("Farm.Visual.Sync");
        public static readonly ProfilerMarker MarkerVisualAnimate = new("Farm.Visual.Animate");
        public static readonly ProfilerMarker MarkerHourlyTick = new("Farm.Hourly.Tick");
        public static readonly ProfilerMarker MarkerDailyTick = new("Farm.Daily.Tick");
        public static readonly ProfilerMarker MarkerUiRefresh = new("Farm.UI.Refresh");

        public enum MetricSlot
        {
            WorldUpdate = 0,
            LayoutCheck = 1,
            ShelfPatch = 2,
            RequirementEval = 3,
            WorkerNav = 4,
            VisualSync = 5,
            VisualAnimate = 6,
            HourlyTick = 7,
            DailyTick = 8,
            UiRefresh = 9,
            Count = 10
        }

        private static readonly string[] SlotNames =
        {
            "Farm.World.Update",
            "Farm.Layout.Check",
            "Farm.ShelfVisual.Patch",
            "Farm.Requirement.Eval",
            "Farm.Worker.Nav",
            "Farm.Visual.Sync",
            "Farm.Visual.Animate",
            "Farm.Hourly.Tick",
            "Farm.Daily.Tick",
            "Farm.UI.Refresh"
        };

        private static readonly long[] _accumTicks = new long[(int)MetricSlot.Count];
        private static readonly long[] _maxTicks = new long[(int)MetricSlot.Count];
        private static readonly int[] _callCounts = new int[(int)MetricSlot.Count];

        private static readonly float[] _frameTimesMs = new float[300];
        private static readonly float[] _sortedFrameTimesMs = new float[300];
        private static int _frameCount;
        private static float _nextFlushUnscaledTime;
        private static int _lastGcGen0;
        private static long _lastHeapBytes;
        private static string? _csvPath;
        private static bool _csvHeaderWritten;
        private static readonly StringBuilder _sb = new(512);

        private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

        public readonly struct Scope : IDisposable
        {
            private readonly MetricSlot _slot;
            private readonly long _startTicks;
            private readonly bool _active;

            public Scope(MetricSlot slot, long startTicks)
            {
                _slot = slot;
                _startTicks = startTicks;
                _active = true;
            }

            public void Dispose()
            {
                if (!_active) return;
                long elapsed = Stopwatch.GetTimestamp() - _startTicks;
                int idx = (int)_slot;
                _accumTicks[idx] += elapsed;
                if (elapsed > _maxTicks[idx]) _maxTicks[idx] = elapsed;
                _callCounts[idx]++;
            }
        }

        public static Scope Measure(MetricSlot slot)
        {
            if (!Enabled) return default;
            return new Scope(slot, Stopwatch.GetTimestamp());
        }

        public static void RecordFrame(bool isInsideFarm, bool isInsideAnyBuilding)
        {
            if (!Enabled) return;

            float dtMs = Time.unscaledDeltaTime * 1000f;
            if (dtMs > 0f && dtMs < 5000f && _frameCount < _frameTimesMs.Length)
            {
                _frameTimesMs[_frameCount++] = dtMs;
            }

            float now = Time.unscaledTime;
            if (_nextFlushUnscaledTime <= 0f)
            {
                _nextFlushUnscaledTime = now + 5.0f;
                _lastGcGen0 = GC.CollectionCount(0);
                _lastHeapBytes = GC.GetTotalMemory(false);
                return;
            }

            if (now < _nextFlushUnscaledTime)
                return;

            _nextFlushUnscaledTime = now + 5.0f;
            FlushWindow(isInsideFarm, isInsideAnyBuilding);
        }

        public static void Reset()
        {
            Array.Clear(_accumTicks, 0, _accumTicks.Length);
            Array.Clear(_maxTicks, 0, _maxTicks.Length);
            Array.Clear(_callCounts, 0, _callCounts.Length);
            _frameCount = 0;
            _nextFlushUnscaledTime = 0f;
        }

        private static void FlushWindow(bool isInsideFarm, bool isInsideAnyBuilding)
        {
            int n = _frameCount;
            _frameCount = 0;

            float avgMs = 0f, p95Ms = 0f, p99Ms = 0f, maxMs = 0f, avgFps = 0f, onePctLowFps = 0f;
            if (n > 0)
            {
                float sum = 0f;
                for (int i = 0; i < n; i++)
                {
                    float v = _frameTimesMs[i];
                    sum += v;
                    _sortedFrameTimesMs[i] = v;
                }
                Array.Sort(_sortedFrameTimesMs, 0, n);
                avgMs = sum / n;
                p95Ms = _sortedFrameTimesMs[Math.Min(n - 1, (int)(n * 0.95f))];
                p99Ms = _sortedFrameTimesMs[Math.Min(n - 1, (int)(n * 0.99f))];
                maxMs = _sortedFrameTimesMs[n - 1];
                avgFps = avgMs > 0.001f ? 1000f / avgMs : 0f;
                onePctLowFps = p99Ms > 0.001f ? 1000f / p99Ms : 0f;
            }

            int gen0Now = GC.CollectionCount(0);
            int gen0Delta = gen0Now - _lastGcGen0;
            _lastGcGen0 = gen0Now;

            long heapNow = GC.GetTotalMemory(false);
            long heapDeltaKb = (heapNow - _lastHeapBytes) / 1024;
            _lastHeapBytes = heapNow;

            string loc = isInsideFarm ? "FarmInterior" : (isInsideAnyBuilding ? "OtherInterior" : "City");

            _sb.Clear();
            _sb.AppendFormat(CultureInfo.InvariantCulture,
                "[Perf:{0}] FPS={1:F1} (1%Low={2:F1}) FrameMs Avg={3:F2} P95={4:F2} P99={5:F2} Max={6:F2} | Heap={7:F1}MB (d{8:+#;-#;0}KB) Gen0+={9}",
                loc, avgFps, onePctLowFps, avgMs, p95Ms, p99Ms, maxMs, heapNow / (1024.0 * 1024.0), heapDeltaKb, gen0Delta);

            for (int i = 0; i < (int)MetricSlot.Count; i++)
            {
                if (_callCounts[i] > 0)
                {
                    double totalMs = _accumTicks[i] * TicksToMs;
                    double maxCallMs = _maxTicks[i] * TicksToMs;
                    _sb.AppendFormat(CultureInfo.InvariantCulture,
                        " | {0}:{1}x tot={2:F2}ms max={3:F2}ms",
                        SlotNames[i], _callCounts[i], totalMs, maxCallMs);
                }
            }

            ModLogger.Info(_sb.ToString());
            TryAppendCsv(loc, avgFps, onePctLowFps, avgMs, p95Ms, p99Ms, maxMs, heapNow, gen0Delta);

            Array.Clear(_accumTicks, 0, _accumTicks.Length);
            Array.Clear(_maxTicks, 0, _maxTicks.Length);
            Array.Clear(_callCounts, 0, _callCounts.Length);
        }

        private static void TryAppendCsv(
            string loc,
            float avgFps,
            float onePctLowFps,
            float avgMs,
            float p95Ms,
            float p99Ms,
            float maxMs,
            long heapBytes,
            int gen0Delta)
        {
            try
            {
                if (string.IsNullOrEmpty(_csvPath))
                {
                    string dir = Path.Combine(Application.persistentDataPath, "ModPerfLogs");
                    Directory.CreateDirectory(dir);
                    _csvPath = Path.Combine(dir, "AgricultureExpansion_perf.csv");
                }

                if (!_csvHeaderWritten)
                {
                    bool exists = File.Exists(_csvPath);
                    if (!exists)
                    {
                        var hdr = new StringBuilder(256);
                        hdr.Append("Timestamp,Location,AvgFPS,OnePctLowFPS,AvgFrameMs,P95FrameMs,P99FrameMs,MaxFrameMs,HeapMB,Gen0Delta");
                        for (int i = 0; i < SlotNames.Length; i++)
                            hdr.Append(',').Append(SlotNames[i]).Append("_MaxMs");
                        hdr.AppendLine();
                        File.AppendAllText(_csvPath, hdr.ToString());
                    }
                    _csvHeaderWritten = true;
                }

                _sb.Clear();
                _sb.AppendFormat(CultureInfo.InvariantCulture,
                    "{0:O},{1},{2:F2},{3:F2},{4:F2},{5:F2},{6:F2},{7:F2},{8:F2},{9}",
                    DateTime.UtcNow, loc, avgFps, onePctLowFps, avgMs, p95Ms, p99Ms, maxMs,
                    heapBytes / (1024.0 * 1024.0), gen0Delta);
                for (int i = 0; i < (int)MetricSlot.Count; i++)
                    _sb.AppendFormat(CultureInfo.InvariantCulture, ",{0:F3}", _maxTicks[i] * TicksToMs);
                _sb.AppendLine();
                File.AppendAllText(_csvPath, _sb.ToString());
            }
            catch { }
        }
    }
}
