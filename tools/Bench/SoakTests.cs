using System;
using System.Diagnostics;
using Metropolis;

static class SoakTests
{
    public static void Run()
    {
        var s = new Scenario { Count = 100000, Work = Work.Grid };
        var input = s.Generate();
        var expected = Oracle.Expected(s, input);
        using var trial = new ManagedTrial(s, input);
        using var process = Process.GetCurrentProcess();
        var window = new SoakWindow(1);
        void RejectPartial()
        {
            try { window.Summarize(s, "A-CLR", 0, -1); }
            catch (InvalidOperationException) { return; }
            throw new Exception("Accepted a partial soak");
        }
        window.Slice(trial, process);
        if (window.Slices != 1) throw new Exception("Slice count mismatch");
        RejectPartial();
        window.Reset();
        if (window.Seconds != 0 || window.Slices != 0) throw new Exception("Reset did not clear timer");
        int slices = 0;
        while (!window.Complete)
        {
            window.Slice(trial, process);
            slices++;
        }
        if (window.Slices != slices) throw new Exception("Completed slice count mismatch");
        trial.Validate(expected);
        var r = window.Summarize(s, "A-CLR", process.WorkingSet64, -1);
        if (r.elapsedMs < 1000 || r.ticks <= 0 || !(r.meanMs > 0) || !(r.cpuPercentOfOneCore > 0) ||
            !(r.p99Ms >= r.p95Ms && r.p95Ms >= r.medianMs && r.medianMs > 0) ||
            r.scheduleMs != 0 || r.joinMs != 0 || r.threadAllocatedBytes < 0 ||
            Math.Abs(r.unitsPerSecond * r.meanMs - s.Count * 1000d) > .01)
            throw new Exception("Unexpected soak result");
        window.Reset();
        RejectPartial();
        Console.WriteLine($"PASS soak interruption, reset, timing and percentiles ({r.ticks} ticks)");
    }
}
