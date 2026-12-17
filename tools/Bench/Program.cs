using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Metropolis;

sealed class ManagedTrial : ITrial
{
    readonly Scenario scenario;
    readonly Input input;
    readonly float[] output;
    public long ScheduleTicks => 0;
    public long JoinTicks => 0;
    public ManagedTrial(Scenario scenario, Input input)
    {
        this.scenario = scenario;
        this.input = input;
        output = new float[scenario.Count];
        Array.Fill(output, float.NaN);
    }

    public void Tick()
    {
        for (int i = 0; i < scenario.Count; i++)
            output[i] = Kernel.Evaluate(scenario, input, i);
    }

    public void Validate(float[] expected)
    {
        for (int i = 0; i < output.Length; i++)
            Oracle.Check(scenario.Work, i, expected[i], output[i]);
    }

    public void Dispose() { }
}

static class Program
{
    static void Main(string[] args)
    {
        if (args.Length == 0 || args[0] != "test" && args[0] != "run")
            throw new ArgumentException("test | run [output directory] [--stress]");
        bool test = args[0] == "test";
        int checkedCases = 0;
        var rows = new List<Measurement>();
        foreach (var s in Scenario.Suite(args.Contains("--stress")))
        {
            var input = s.Generate();
            float[] expected = Oracle.Expected(s, input);
            long t = Stopwatch.GetTimestamp();
            using var trial = new ManagedTrial(s, input);
            double setup = Measurement.Ms(Stopwatch.GetTimestamp() - t);
            if (test)
            {
                trial.Tick();
                trial.Validate(expected);
                trial.Tick();
                trial.Validate(expected);
                checkedCases++;
                continue;
            }
            void Record(bool sustained)
            {
                var r = Measurement.Run(s, "A-CLR", trial, expected, setup, sustained);
                rows.Add(r);
                Console.WriteLine($"{s.Work,-10} {s.Count,7} {s.Nodes,4} {r.window,-10} {r.meanMs:F6} ms  GC {r.threadAllocatedBytes} B");
            }
            Record(false);
            if (s.Work == Work.Grid && s.Count == 100000) Record(true);
        }
        if (test)
        {
            TimelineTests.Run();
            SoakTests.Run();
            if (checkedCases < 16) throw new Exception("Incomplete suite");
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, 1f })
            {
                try { Oracle.Check(Work.Grid, 0, 0, bad); }
                catch (InvalidOperationException) { continue; }
                throw new Exception("Validator accepted corrupted output");
            }
            Console.WriteLine($"PASS {checkedCases} cases × 2 ticks, 3 invalid output checks");
            return;
        }
        string dir = args.Length > 1 && args[1] != "--stress" ? args[1] : "runs";
        Directory.CreateDirectory(dir);
        string cpu = OperatingSystem.IsLinux() ? File.ReadLines("/proc/cpuinfo")
            .FirstOrDefault(line => line.StartsWith("model name"))?.Split(':').Last().Trim() : null;
        var report = new {
            utc = DateTime.UtcNow, cpu, logicalProcessors = Environment.ProcessorCount,
            platform = RuntimeInformation.OSDescription, architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            runtime = RuntimeInformation.FrameworkDescription, timerHz = Stopwatch.Frequency,
#if DEBUG
            build = "Debug",
#else
            build = "Release",
#endif
            warmup = Measurement.Warmup, seed = Scenario.Seed, rows
        };
        File.WriteAllText(Path.Combine(dir, "baseline.json"), JsonSerializer.Serialize(report,
            new JsonSerializerOptions { IncludeFields = true, WriteIndented = true }));
        Measurement.Csv(Path.Combine(dir, "baseline.csv"), rows.ToArray());
    }
}
