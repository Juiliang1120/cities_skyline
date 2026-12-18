using System;
using System.Collections.Generic;
using System.IO;
using Metropolis;
using Unity.Collections;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

// Short Editor-only capture. Each update owns and disposes its entire workload.
internal sealed class BenchmarkDiagnostics
{
    const string Menu = "Metropolis/Run Editor Checks";
    const string Marker = "Phase00.Capture.";
    const int CaptureFrames = 8, Cycles = 20;
    static BenchmarkDiagnostics active;

    [Serializable] sealed class ThreadSample
    {
        public string name;
        public double busyMs;
    }

    [Serializable] sealed class Trace
    {
        public int frame, peakConcurrentWorkers;
        public string job;
        public List<ThreadSample> workers = new List<ThreadSample>();
    }

    [Serializable] sealed class Dispatch
    {
        public string mode;
        public int[] itemsByJobThreadIndex;
        public double scheduleMs, completeMs;
    }

    [Serializable] sealed class Report
    {
        public string unity = Application.unityVersion, cpu = SystemInfo.processorType;
        public string utc = DateTime.UtcNow.ToString("O"), outcome = "Interrupted";
        public string profiler = "Not observed", nativeLeakMode, error;
        public int configuredWorkers = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
        public int gridSize = 100000, releaseCycles, trialsReleased, jobsPeak, chunksPeak;
        public bool jobDebugger = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobDebuggerEnabled;
        public int measuredTicks;
        public List<Dispatch> dispatches = new List<Dispatch>();
        public List<Trace> frames = new List<Trace>();
        public List<long> unityBytesAfterRelease = new List<long>();
        public List<string> messages = new List<string>();
    }

    readonly Report report = new Report();
    readonly string path = Path.Combine(Application.persistentDataPath, "Benchmarks",
        "Checks-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"), "editor-checks.json");
    readonly Scenario grid = new Scenario { Work = Work.Grid, Count = 100000 };
    readonly bool recording = ProfilerDriver.enabled, editor = ProfilerDriver.profileEditor;
    readonly bool cpuArea = ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU);
    readonly NativeLeakDetectionMode detection = NativeLeakDetection.Mode;
    readonly string prefix = Marker + Guid.NewGuid().ToString("N") + ".";
    Metropolis.Input input;
    float[] expected;
    int step = -2;
    bool restoreProfiler;

    [MenuItem(Menu, true)]
    static bool Ready() => active == null && !EditorApplication.isPlayingOrWillChangePlaymode &&
        !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

    [MenuItem(Menu)]
    static void Run()
    {
        if (!Ready()) return;
        active = new BenchmarkDiagnostics();
        active.Begin();
    }

    void Begin()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Write();
            input = grid.Generate();
            expected = Oracle.Expected(grid, input);
            Application.logMessageReceivedThreaded += Observe;
            AssemblyReloadEvents.beforeAssemblyReload += Interrupt;
            EditorApplication.quitting += Interrupt;
            EditorApplication.update += Update;
            restoreProfiler = true;
            ProfilerDriver.profileEditor = true;
            ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU, true);
            ProfilerDriver.enabled = true;
        }
        catch (Exception e) { Finish("Failed", e); }
    }

    void Observe(string message, string stack, LogType type)
    {
        if (type == LogType.Log || (type == LogType.Warning &&
            message.IndexOf("leak", StringComparison.OrdinalIgnoreCase) < 0 &&
            message.IndexOf("allocation", StringComparison.OrdinalIgnoreCase) < 0)) return;
        lock (report.messages)
            if (report.messages.Count < 10) report.messages.Add(message);
    }

    void Update()
    {
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.DisplayCancelableProgressBar(
                "Metropolis · Phase 00", step < CaptureFrames + 4 ? "Recording Jobs and ECS" :
                $"Native resource checks  {report.releaseCycles} / {Cycles}",
                (step + 2f) / (CaptureFrames + Cycles + 8)))
            {
                Interrupt();
                return;
            }
            int current = step++;
            if (current < 0) return;
            if (current < CaptureFrames)
            {
                Exercise(current % 2 == 0 ? Mode.BurstJobs : Mode.EcsChunks, true);
                return;
            }
            // Allow the Profiler to publish its last samples before inspecting them.
            if (current < CaptureFrames + 4) return;
            if (current == CaptureFrames + 4)
            {
                try { ReadCapture(); }
                catch (Exception e) { report.profiler = "Inconclusive: " + e.Message; }
                RestoreProfiler();
                NativeLeakDetection.Mode = NativeLeakDetectionMode.EnabledWithStackTrace;
                report.nativeLeakMode = NativeLeakDetection.Mode.ToString();
                Write();
                return;
            }
            if (report.releaseCycles < Cycles)
            {
                foreach (Mode mode in Enum.GetValues(typeof(Mode))) Exercise(mode, false);
                report.releaseCycles++;
                report.unityBytesAfterRelease.Add(Profiler.GetTotalAllocatedMemoryLong());
                if (report.releaseCycles == Cycles)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
                return;
            }
            if (current >= CaptureFrames + Cycles + 8) Finish("Completed", null);
        }
        catch (Exception e) { Finish("Failed", e); }
    }

    void Exercise(Mode mode, bool capture)
    {
        var trial = new UnityTrial(mode, grid, input);
        using (trial)
        {
            trial.Tick();
            trial.Validate(expected);
            if (capture)
            {
                long schedule = trial.ScheduleTicks, join = trial.JoinTicks;
                Profiler.BeginSample(prefix + mode);
                try { for (int i = 0; i < 32; i++) trial.Tick(); }
                finally { Profiler.EndSample(); }
                report.measuredTicks += 32;
                trial.Validate(expected);
                report.dispatches.Add(new Dispatch {
                    mode = mode.ToString(),
                    scheduleMs = Measurement.Ms(trial.ScheduleTicks - schedule) / 32,
                    completeMs = Measurement.Ms(trial.JoinTicks - join) / 32,
                    itemsByJobThreadIndex = trial.TraceDistribution()
                });
            }
            else trial.Tick();
            trial.Validate(expected);
        }
        if (!trial.ResourcesReleased) throw new InvalidOperationException("Resource still open: " + mode);
        if (!capture) report.trialsReleased++;
    }

    void ReadCapture()
    {
        int last = ProfilerDriver.lastFrameIndex;
        int first = Math.Max(Math.Max(0, ProfilerDriver.firstFrameIndex), last - 60);
        for (int frame = first; frame <= last; frame++)
        {
            using var main = ProfilerDriver.GetRawFrameDataView(frame, 0);
            if (main == null || !main.valid) continue;
            int jobs = main.GetMarkerId(prefix + Mode.BurstJobs);
            int chunks = main.GetMarkerId(prefix + Mode.EcsChunks);
            if (jobs < 0 && chunks < 0) continue;
            for (int i = 0; i < main.sampleCount; i++)
            {
                int id = main.GetSampleMarkerId(i);
                if (id < 0 || (id != jobs && id != chunks)) continue;
                double start = main.GetSampleStartTimeMs(i);
                string job = id == jobs ? "ParallelBurst" : "Chunks";
                var trace = ReadWorkers(frame, job, start, start + main.GetSampleTimeMs(i));
                report.frames.Add(trace);
                if (id == jobs) report.jobsPeak = Math.Max(report.jobsPeak, trace.peakConcurrentWorkers);
                else report.chunksPeak = Math.Max(report.chunksPeak, trace.peakConcurrentWorkers);
            }
        }
        if (report.jobsPeak >= 2 && report.chunksPeak >= 2) report.profiler = "Overlap observed for both jobs";
        else report.profiler = "Inconclusive - check marker names and capture target";
    }

    static Trace ReadWorkers(int frame, string job, double begin, double end)
    {
        var trace = new Trace { frame = frame, job = job };
        var timeline = new JobTimeline();
        var names = new Dictionary<int, string>();
        string shortName = job + " ", qualifiedName = "Metropolis." + job;
        for (int t = 1; ; t++)
        {
            using var view = ProfilerDriver.GetRawFrameDataView(frame, t);
            if (view == null || !view.valid) break;
            string name = view.threadGroupName + "/" + view.threadName;
            if (name.IndexOf("Worker", StringComparison.OrdinalIgnoreCase) < 0) continue;
            names[t] = name;
            for (int i = 0; i < view.sampleCount; i++)
            {
                string marker = view.GetSampleName(i);
                if (marker == null || !(marker == job ||
                    marker.StartsWith(shortName, StringComparison.Ordinal) ||
                    marker.Contains(qualifiedName))) continue;
                double start = view.GetSampleStartTimeMs(i);
                double stop = Math.Min(end, start + view.GetSampleTimeMs(i));
                start = Math.Max(start, begin);
                timeline.Add(t, start, stop - start);
            }
        }
        trace.peakConcurrentWorkers = timeline.Summarize((id, ms) =>
            trace.workers.Add(new ThreadSample { name = names[id], busyMs = ms }));
        return trace;
    }

    void RestoreProfiler()
    {
        if (!restoreProfiler) return;
        ProfilerDriver.enabled = false;
        ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU, cpuArea);
        ProfilerDriver.profileEditor = editor;
        ProfilerDriver.enabled = recording;
        restoreProfiler = false;
    }

    void Write()
    {
        lock (report.messages) File.WriteAllText(path, JsonUtility.ToJson(report, true));
    }

    void Interrupt() => Finish("Interrupted", null);

    void Finish(string outcome, Exception error)
    {
        EditorApplication.update -= Update;
        EditorApplication.quitting -= Interrupt;
        AssemblyReloadEvents.beforeAssemblyReload -= Interrupt;
        Application.logMessageReceivedThreaded -= Observe;
        active = null;
        EditorUtility.ClearProgressBar();
        try { RestoreProfiler(); }
        finally { NativeLeakDetection.Mode = detection; }
        report.outcome = outcome;
        report.error = error?.ToString();
        if (error != null) Debug.LogException(error);
        Write();
        if (outcome == "Interrupted") return;
        Debug.Log($"Phase 00 {outcome} · {report.profiler} · released {report.trialsReleased}/100 · messages {report.messages.Count} · {path}");
        EditorUtility.RevealInFinder(path);
    }
}
