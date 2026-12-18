using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;
using Process = System.Diagnostics.Process;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Metropolis
{
    public sealed class PlayerSoak : IDisposable
    {
        const int Windows = 90, Seconds = 10;
        [Serializable] sealed class Report
        {
            public UnityReport benchmark = new UnityReport();
            public string status = "Interrupted", error;
            public string cpuClock = ProcessCpuClock.Source;
#if ENABLE_IL2CPP
            public string backend = "IL2CPP";
#elif ENABLE_MONO
            public string backend = "Mono";
#else
            public string backend = "Unknown";
#endif
            public List<int> slicesByWindow = new List<int>(Windows);
            public int targetSeconds = Windows * Seconds;
            public double wallSeconds;
            public List<int> thermalPeakByWindow = new List<int>();
        }

        readonly Report report = new Report();
        readonly Stopwatch wall = Stopwatch.StartNew();
        readonly Scenario grid = new Scenario { Work = Work.Grid, Count = 100000 };
        readonly Input input;
        readonly float[] expected;
        readonly SoakWindow window = new SoakWindow(Seconds);
        readonly Process process;
        UnityTrial trial;
        int thermalPeak = -1;
        double previousEnd;
        bool disposed;

        public string PathName { get; }
        int Completed => report.benchmark.rows.Count;
        Mode Current => Completed % 2 == 0 ? Mode.BurstJobs : Mode.EcsChunks;
        public bool Done => Completed == Windows;
        public string Progress => $"{(int)(Completed * Seconds + window.Seconds)} / {Windows * Seconds} s";
        public string Details
        {
            get
            {
                string line = Done ? "90 / 90" : $"{Current}   /   Grid × {grid.Count:N0}";
                if (Completed == 0) return line;
                var r = report.benchmark.rows[Completed - 1];
                return $"{line}\nLast   {r.mode}   Mean {r.meanMs:F4} ms    P95 {r.p95Ms:F4} ms\n" +
                    $"RSS {r.workingSetBytes / 1048576d:F1} MiB    CPU {r.cpuPercentOfOneCore:F0}%    GC {r.threadAllocatedBytes} B";
            }
        }

        public PlayerSoak()
        {
            string dir = Path.Combine(Application.persistentDataPath, "Benchmarks",
                "Soak-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(dir);
            PathName = Path.Combine(dir, "player-soak.json");
            Save();
            input = grid.Generate();
            expected = Oracle.Expected(grid, input);
            process = Process.GetCurrentProcess();
        }

        void Save()
        {
            report.wallSeconds = wall.Elapsed.TotalSeconds;
            string temp = PathName + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(report, true));
            if (File.Exists(PathName)) File.Replace(temp, PathName, null);
            else File.Move(temp, PathName);
        }

        public void Step()
        {
            if (disposed || Done) throw new InvalidOperationException("Soak is not active");
            try
            {
                if (previousEnd > 0 && wall.Elapsed.TotalSeconds - previousEnd > 5)
                    throw new InvalidOperationException("Long interruption between frames. Keep the app active.");
                thermalPeak = Math.Max(thermalPeak, ThermalState.Read());
                if (thermalPeak >= 2)
                    throw new InvalidOperationException($"macOS thermal state {thermalPeak}. Stopping to cool down.");
                if (trial == null)
                {
                    window.Reset();
                    trial = new UnityTrial(Current, grid, input);
                    trial.Tick();
                    trial.Validate(expected);
                    for (int i = 0; i < Measurement.Warmup; i++) trial.Tick();
                }
                window.Slice(trial, process);
                previousEnd = wall.Elapsed.TotalSeconds;
                if (!window.Complete) return;
                trial.Validate(expected);
                Release();
                process.Refresh();
                report.benchmark.rows.Add(window.Summarize(grid, Current.ToString(),
                    process.WorkingSet64, Profiler.GetTotalAllocatedMemoryLong()));
                report.slicesByWindow.Add(window.Slices);
                report.thermalPeakByWindow.Add(thermalPeak);
                thermalPeak = -1;
                window.Reset();
                if (Done) report.status = "Completed";
                Save();
            }
            catch (Exception e)
            {
                report.status = "Stopped";
                report.error = e.ToString();
                try { Release(); }
                finally { Save(); }
                throw;
            }
        }

        void Release()
        {
            if (trial == null) return;
            trial.Dispose();
            if (!trial.ResourcesReleased) throw new InvalidOperationException("Native resources still open");
            trial = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { Release(); }
            finally { process.Dispose(); }
        }
    }

    // NSProcessInfoThermalState is an NSInteger on 64-bit macOS.
    static class ThermalState
    {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        const string ObjC = "/usr/lib/libobjc.A.dylib";
        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC)] static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);
        static IntPtr info, state;
        static bool unavailable;
#endif
        public static int Read()
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if (unavailable) return -1;
            try
            {
                if (info == IntPtr.Zero)
                {
                    info = objc_msgSend(objc_getClass("NSProcessInfo"), sel_registerName("processInfo"));
                    state = sel_registerName("thermalState");
                }
                if (info != IntPtr.Zero && state != IntPtr.Zero) return objc_msgSend(info, state).ToInt32();
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            unavailable = true;
#endif
            return -1;
        }
    }
}
