using System;
using System.Diagnostics;
using System.Globalization;
using Metropolis.Foundation;

static class Program
{
    static void Require(bool condition, string error)
    {
        if (!condition) throw new InvalidOperationException(error);
    }

    static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var clock = new SimulationClock();
        var scheduler = new TickScheduler();
        long steps=0, slow=0;
        scheduler.EveryTick += tick => { Require(tick==++steps,"Tick sequence"); };
        scheduler.EveryFiveSeconds += tick => slow++;
        clock.Stepped += scheduler.Dispatch;
        var random = new Random(4103);
        long simulated=0;
        for (int i=0; i<10000; i++)
        {
            if (i%79==0) clock.TogglePause();
            if (i%113==0) clock.SetSpeed(1 << random.Next(3));
            long elapsed = i%599==0 ? 6500000 : random.Next(1,85000);
            if (!clock.Paused) simulated += elapsed*clock.Speed;
            int count = clock.Advance(elapsed);
            Require(count<=SimulationClock.MaxSteps && (clock.Tick + clock.Backlog)==simulated*30/1000000,"Lost simulation time");
            Require(clock.Alpha>=0 && clock.Alpha<=1,"Invalid interpolation");
        }
        clock.SetSpeed(1);
        while (clock.Backlog != 0) clock.Advance(0);
        Require(steps==clock.Tick && slow==steps/150,"Cadence");
        Console.WriteLine($"PASS 10000 irregular frames: {steps} ticks, no lost time");
        const int countUpdates=1000000;
        long start = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i=0; i<countUpdates; i++) clock.Advance(16667);
        bytes = GC.GetAllocatedBytesForCurrentThread()-bytes;
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Require(bytes==0,"Unexpected steady-state allocation");
        Console.WriteLine($"PASS {countUpdates} clock advances with callbacks: {ms:F3} ms, {bytes} B");
        start = Stopwatch.GetTimestamp();
        var map = new RegionMap();
        ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var second = new RegionMap();
        int wet=0, dry=0;
        float min=float.MaxValue, max=float.MinValue;
        for(int i=0;i<=RegionMap.Cells;i++)
        for(int j=0;j<=RegionMap.Cells;j++)
        {
            float h=map.Vertex(i,j);
            int x=i*RegionMap.Pitch-RegionMap.Half, z=j*RegionMap.Pitch-RegionMap.Half;
            Require(float.IsFinite(h) && h==second.Vertex(i,j) && h==map.Height(x,z),"Height mismatch");
            Require(Math.Abs(RegionMap.ToWorld(RegionMap.ToMap(x))-x)<.001,"Map mismatch");
            if(h<0) wet++; else dry++;
            min=Math.Min(min,h); max=Math.Max(max,h);
        }
        Require(wet>0 && dry>0,"No coastline");
        Console.WriteLine($"PASS {wet+dry} vertices ({dry} dry, {wet} submerged), {min:F1}..{max:F1} m, first build {ms:F3} ms");
    }
}
