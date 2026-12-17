// CLR cross-check only. This runner does not exercise Unity, Burst or NativeContainers.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Metropolis;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length != 2 || !int.TryParse(args[0], out int seconds) || seconds < 1 || seconds > 3600)
    throw new ArgumentException("Usage: Soak <seconds 1..3600> <new csv path>");
using var file = new StreamWriter(new FileStream(args[1], FileMode.CreateNew, FileAccess.Write)) { AutoFlush = true };
file.WriteLine("elapsedSeconds,windowSeconds,validatedTicks,meanTickMs,cpuPercentOfOneCore,rssBytes,liveManagedAfterGcBytes");
var s = new Scenario { Work = Work.Grid, Count = 100000 };
var input = s.Generate();
var reference = Oracle.Expected(s, input);
var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) };
using var process = Process.GetCurrentProcess();
Console.WriteLine($"{DateTime.UtcNow:O} {Environment.OSVersion} .NET {Environment.Version} parallel limit {options.MaxDegreeOfParallelism}");
var clock = Stopwatch.StartNew();
int total = 0;
while (clock.Elapsed.TotalSeconds < seconds)
{
    var output = new float[s.Count];
    var cpu = process.TotalProcessorTime;
    double start = clock.Elapsed.TotalSeconds;
    int ticks = 0;
    long compute = 0;
    do
    {
        Array.Fill(output, float.NaN);
        long begin = Stopwatch.GetTimestamp();
        Parallel.For(0, (s.Count + 63) / 64, options, batch =>
        {
            int limit = Math.Min((batch + 1) * 64, s.Count);
            for (int i = batch * 64; i < limit; i++)
                output[i] = Kernel.Evaluate(s, input, i);
        });
        compute += Stopwatch.GetTimestamp() - begin;
        for (int i = 0; i < s.Count; i++) Oracle.Check(s.Work, i, reference[i], output[i]);
        ticks++;
    } while (clock.Elapsed.TotalSeconds < Math.Min(seconds, start + 10));
    double end = clock.Elapsed.TotalSeconds;
    double load = (process.TotalProcessorTime - cpu).TotalSeconds * 100 / (end - start);
    long live = GC.GetTotalMemory(true);
    process.Refresh();
    total += ticks;
    file.WriteLine($"{end:F4},{end-start:F4},{ticks},{Measurement.Ms(compute)/ticks:F6},{load:F2},{process.WorkingSet64},{live}");
}
Console.WriteLine($"PASS {total} validated grid ticks in {clock.Elapsed.TotalSeconds:F2}s");
