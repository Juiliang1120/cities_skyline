using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Metropolis
{
    // Read the current process's combined user and kernel CPU time. On Darwin
    // use the process clock directly, avoiding Mono's per-thread enumeration.
    internal static class ProcessCpuClock
    {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
        public const string Source = "clock_gettime_nsec_np(CLOCK_PROCESS_CPUTIME_ID)";
        const int DarwinProcessCpuTime = 12;

        [System.Runtime.InteropServices.DllImport("/usr/lib/libSystem.B.dylib")]
        static extern ulong clock_gettime_nsec_np(int clockId);

        public static TimeSpan Read(Process process)
        {
            ulong nanoseconds = clock_gettime_nsec_np(DarwinProcessCpuTime);
            if (nanoseconds == 0)
                throw new InvalidOperationException("macOS process CPU clock unavailable");
            return TimeSpan.FromTicks(checked((long)(nanoseconds / 100)));
        }
#else
        public const string Source = "Process.TotalProcessorTime";
        public static TimeSpan Read(Process process) => process.TotalProcessorTime;
#endif

        public static double ElapsedMs(Process process, TimeSpan start)
        {
            TimeSpan delta = Read(process) - start;
            if (delta < TimeSpan.Zero) throw new InvalidOperationException("Process CPU clock regressed");
            return delta.TotalMilliseconds;
        }
    }

    public interface ITrial : IDisposable
    {
        void Tick();
        void Validate(float[] expected);
        long ScheduleTicks { get; }
        long JoinTicks { get; }
    }

    [Serializable]
    public sealed class Measurement
    {
        public string mode, workload, window;
        public int count, nodes, ticks;
        public double setupMs, coldMs, meanMs, medianMs, p95Ms, p99Ms, unitsPerSecond;
        public double scheduleMs, joinMs, elapsedMs, cpuPercentOfOneCore;
        public long threadAllocatedBytes, workingSetBytes, nativeBytes;
        public const int Warmup = 16;
        const int Capacity = 200000;
        public static double Ms(long ticks) => ticks * 1000d / Stopwatch.Frequency;

        public static Measurement Run(Scenario s, string mode, ITrial trial, float[] expected,
            double setup, bool sustained, Func<long> native = null)
        {
            var row = new Measurement { mode = mode, workload = s.Work.ToString(), count = s.Count,
                nodes = s.Nodes, setupMs = setup, window = sustained ? "sustained" : "short" };
            long cold = Stopwatch.GetTimestamp();
            trial.Tick();
            row.coldMs = Ms(Stopwatch.GetTimestamp() - cold);
            trial.Validate(expected);
            for (int i = 0; i < Warmup; i++) trial.Tick();

            var times = new double[sustained ? Capacity : 128];
            using var process = Process.GetCurrentProcess();
            var cpu = ProcessCpuClock.Read(process);
            long scheduled = trial.ScheduleTicks, joined = trial.JoinTicks;
            long alloc = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp(), end;
            int n = 0;
            do
            {
                long a = Stopwatch.GetTimestamp();
                trial.Tick();
                end = Stopwatch.GetTimestamp();
                times[n++] = Ms(end - a);
            } while (n < times.Length && (!sustained || Ms(end - start) < 3000));
            row.threadAllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - alloc;
            row.elapsedMs = Ms(end - start);
            row.cpuPercentOfOneCore = ProcessCpuClock.ElapsedMs(process, cpu) * 100 / row.elapsedMs;
            process.Refresh();
            row.workingSetBytes = process.WorkingSet64;
            row.nativeBytes = native?.Invoke() ?? -1;
            trial.Validate(expected);
            row.ticks = n;
            row.scheduleMs = Ms(trial.ScheduleTicks - scheduled) / n;
            row.joinMs = Ms(trial.JoinTicks - joined) / n;
            Array.Sort(times, 0, n);
            row.meanMs = times.Take(n).Average();
            row.medianMs = (times[(n - 1) / 2] + times[n / 2]) / 2;
            row.p95Ms = times[(int)Math.Ceiling(n * .95) - 1];
            row.p99Ms = times[(int)Math.Ceiling(n * .99) - 1];
            row.unitsPerSecond = s.Count * 1000d / row.meanMs;
            return row;
        }

        public static void Csv(string path, Measurement[] rows)
        {
            using var file = new StreamWriter(path);
            file.WriteLine("mode,workload,window,count,nodes,ticks,setupMs,coldMs,meanMs,medianMs,p95Ms,p99Ms,unitsPerSecond,scheduleMs,joinMs,elapsedMs,cpuPercentOfOneCore,threadAllocatedBytes,workingSetBytes,nativeBytes");
            foreach (var r in rows)
                file.WriteLine(FormattableString.Invariant($"{r.mode},{r.workload},{r.window},{r.count},{r.nodes},{r.ticks},{r.setupMs},{r.coldMs},{r.meanMs},{r.medianMs},{r.p95Ms},{r.p99Ms},{r.unitsPerSecond},{r.scheduleMs},{r.joinMs},{r.elapsedMs},{r.cpuPercentOfOneCore},{r.threadAllocatedBytes},{r.workingSetBytes},{r.nativeBytes}"));
        }
    }
}
