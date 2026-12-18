using System;
using System.Diagnostics;

namespace Metropolis
{
    // Time only completed batches. Yield to Unity between slices without counting
    // the frame delay, warmup, correctness checks or exporting as simulation time.
    public sealed class SoakWindow
    {
        readonly double[] samples = new double[500000];
        readonly long goal;
        int count;
        long elapsed, allocations, schedule, join;
        double cpuMs;

        public SoakWindow(int seconds)
        {
            if (seconds <= 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            goal = seconds * Stopwatch.Frequency;
        }

        public int Slices { get; private set; }
        public double Seconds => elapsed / (double)Stopwatch.Frequency;
        public bool Complete => elapsed >= goal;

        public void Reset()
        {
            Slices = 0;
            count = 0;
            elapsed = allocations = schedule = join = 0;
            cpuMs = 0;
        }

        public void Slice(ITrial trial, Process process)
        {
            if (Complete) throw new InvalidOperationException("Window already complete");
            var cpu = ProcessCpuClock.Read(process);
            long beforeSchedule = trial.ScheduleTicks, beforeJoin = trial.JoinTicks;
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long limit = Math.Min(goal - elapsed, Stopwatch.Frequency / 10);
            long start = Stopwatch.GetTimestamp(), end;
            do
            {
                if (count >= samples.Length) throw new InvalidOperationException("Sample capacity exceeded");
                long t = Stopwatch.GetTimestamp();
                trial.Tick();
                end = Stopwatch.GetTimestamp();
                samples[count++] = Measurement.Ms(end - t);
            } while (end - start < limit);
            allocations += GC.GetAllocatedBytesForCurrentThread() - bytes;
            if (end - start > 5 * Stopwatch.Frequency)
                throw new InvalidOperationException("Over 5 seconds in one slice. Check suspension or stalls.");
            Slices++;
            elapsed += end - start;
            schedule += trial.ScheduleTicks - beforeSchedule;
            join += trial.JoinTicks - beforeJoin;
            cpuMs += ProcessCpuClock.ElapsedMs(process, cpu);
        }

        public Measurement Summarize(Scenario scenario, string mode, long rss, long unityBytes)
        {
            if (!Complete) throw new InvalidOperationException("Incomplete window");
            Array.Sort(samples, 0, count);
            double sum = 0;
            for (int i = 0; i < count; ++i) sum += samples[i];
            return new Measurement {
                mode = mode, workload = scenario.Work.ToString(), window = "soak",
                count = scenario.Count, nodes = scenario.Nodes, ticks = count,
                setupMs = -1, coldMs = -1, elapsedMs = Measurement.Ms(elapsed),
                meanMs = sum / count, medianMs = (samples[(count-1)/2] + samples[count/2]) / 2,
                p95Ms = samples[(int)Math.Ceiling(count * .95) - 1],
                p99Ms = samples[(int)Math.Ceiling(count * .99) - 1],
                unitsPerSecond = scenario.Count * 1000d * count / sum,
                cpuPercentOfOneCore = cpuMs * 100 / Measurement.Ms(elapsed),
                threadAllocatedBytes = allocations, scheduleMs = Measurement.Ms(schedule) / count,
                joinMs = Measurement.Ms(join) / count, workingSetBytes = rss, nativeBytes = unityBytes
            };
        }
    }
}
