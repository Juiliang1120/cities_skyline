using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using Metropolis.Foundation;
using V = System.Numerics.Vector2;

static class Program
{
    static void Require(bool condition, string error)
    {
        if (!condition) throw new InvalidOperationException(error);
    }

    static void CheckRoads(RegionMap map)
    {
        var graph=new RoadNetwork(map.Height);
        var path=new RoadPath();
        var mesh=new RoadGeometry(map);
        path.Trace(new V(240,-310),null,new V(240,120),RoadKind.Street,0);
        Require(graph.Build(path)==RoadError.None && graph.Funds==996560,"Street quote");
        V junction=new V(240,-120);
        path.Trace(junction,null,new V(0,-120),RoadKind.Street,0);
        Require(graph.Build(path)==RoadError.Water && graph.Revision==1,"Water rejection");
        void Preview()
        {
            path.Trace(junction,new V(380,-120),new V(480,50),RoadKind.Boulevard,0);
            Require(graph.Check(path)==RoadError.None,"Curve preview");
            mesh.Clear();
            mesh.Preview(path,false);
        }
        var samples=new double[500];
        for(int i=0;i<50;i++) Preview();
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<samples.Length;i++)
        {
            long start=Stopwatch.GetTimestamp();
            Preview();
            samples[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
        Require(bytes==0,"Managed allocations in warmed road preview");
        Array.Sort(samples);
        Console.WriteLine($"PASS 500 curve previews, P50 {samples[249]:F3} ms, P95 {samples[474]:F3} ms, P99 {samples[494]:F3} ms, {bytes} B");
        Require(graph.Build(path)==RoadError.None && graph.Edges.Count==3,"T junction");
        mesh.Render(graph,false);
        Require(mesh.Vertices.Count>0 && mesh.Indices.TrueForAll(i=>i>=0 && i<mesh.Vertices.Count),"Road mesh");
        Require(graph.Undo() && graph.Undo() && graph.Edges.Count==0 && graph.Funds==1000000,"Undo");
        Console.WriteLine("PASS Jade Inlet road construction, rejection, topology, mesh indices and rollback");
    }

    static void CheckBridge(RegionMap map)
    {
        var graph=new RoadNetwork(map.NaturalHeight);
        var path=new RoadPath();
        var mesh=new RoadGeometry(map);
        void Preview()
        {
            path.Trace(new V(380,0),null,new V(-400,0),RoadKind.Boulevard,0);
            Require(graph.Check(path)==RoadError.None && path.BridgeMetres>0,"Bridge preview");
            mesh.Clear();
            mesh.Preview(path,false);
        }
        var times=new double[500];
        for(int i=0;i<50;i++) Preview();
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<times.Length;i++)
        {
            long start=Stopwatch.GetTimestamp();
            Preview();
            times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
        Require(bytes==0,"Managed allocations in warmed bridge preview");
        Array.Sort(times);
        Console.WriteLine($"PASS 500 bridge previews, P50 {times[249]:F3} ms, P95 {times[474]:F3} ms, P99 {times[494]:F3} ms, {bytes} B");
    }

    // Isolate CPU geometry from terrain grading, Unity uploads and rendering.
    static void CheckLocalMeshes(RegionMap map)
    {
        var graph=new RoadNetwork((x,z)=>10);
        var renderer=new RoadGeometry(map);
        var batches=new Dictionary<int,RoadGeometry>();
        bool full=true;
        void Add(int x,int z)
        {
            var path=new RoadPath();
            path.Trace(new V(x,z),null,new V(x+100,z),RoadKind.Street,0);
            Require(graph.Build(path)==RoadError.None,"Fixture road");
        }
        RoadGeometry Destination(int key)
        {
            if(!full && !graph.DirtyBatches.Contains(key)) return null;
            if(!batches.TryGetValue(key,out var mesh)) batches.Add(key,mesh=new RoadGeometry(map));
            return mesh;
        }
        int Draw(bool all)
        {
            full=all;
            foreach(var pair in batches)
                if(all || graph.DirtyBatches.Contains(pair.Key)) pair.Value.Clear();
            renderer.RenderBatches(graph,false,Destination);
            int count=0;
            foreach(var mesh in batches.Values) count+=mesh.Indices.Count;
            return count;
        }
        for(int i=0;i<10;i++)
        for(int j=0;j<10;j++) Add(i*180-900,j*180-900);
        int initial=Draw(true);
        var local=new double[120];
        var global=new double[120];
        for(int i=-30;i<local.Length;i++)
        {
            if(i%2==0) Add(820,950);
            else Require(graph.Undo(),"Road removal");
            Require(graph.DirtyBatches.Count==1,"Unexpected remote mesh invalidation");
            // Alternate order in pairs so both paths see additions and removals.
            bool localFirst=(i&2)==0;
            long start=Stopwatch.GetTimestamp();
            int first=Draw(!localFirst);
            long middle=Stopwatch.GetTimestamp();
            int second=Draw(localFirst);
            long end=Stopwatch.GetTimestamp();
            Require(first==second && (i%2==0 ? first>initial : first==initial),"Partial geometry count");
            if(i<0) continue;
            (localFirst?local:global)[i]=Stopwatch.GetElapsedTime(start,middle).TotalMilliseconds;
            (localFirst?global:local)[i]=Stopwatch.GetElapsedTime(middle,end).TotalMilliseconds;
        }
        Array.Sort(local); Array.Sort(global);
        Console.WriteLine($"PASS 120 isolated edits, 1/{batches.Count} batches, CPU mesh P50/P95 ms local {local[59]:F4}/{local[113]:F4}, full {global[59]:F4}/{global[113]:F4}");
    }

    static void CheckTraffic()
    {
        var map=new RegionMap();
        var net=new RoadNetwork(map.NaturalHeight);
        TrafficExample.Build(net,()=>map.Grade(net));
        var traffic=new TrafficSimulation(net);
        traffic.SetDemand(TrafficDemand.Heavy);
        for(int i=0;i<4500;i++) traffic.Step();
        Require(traffic.Count>0 && traffic.Completed>0 && traffic.Queued>0,"Traffic warm-up");
        var samples=new double[3000];
        int peak=0;
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<samples.Length;i++)
        {
            long start=Stopwatch.GetTimestamp();
            traffic.Step();
            samples[i]=Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            peak=Math.Max(peak,traffic.Count);
        }
        bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
        Array.Sort(samples);
        Console.WriteLine($"Traffic: {peak} peak cars, {samples.Length} ticks, P50 {samples[1499]:F2} us, P95 {samples[2849]:F2} us, P99 {samples[2969]:F2} us, {bytes} B");
        Require(bytes==0,"Traffic tick allocated");
        long trips=traffic.Completed+traffic.Count;
        traffic.SetDemand(TrafficDemand.Off);
        for(int i=0;i<36000 && traffic.Count>0;i++) traffic.Step();
        Require(traffic.Completed==trips && traffic.Count==0,"Traffic drain");
        Console.WriteLine($"PASS {trips} trips arrived after closing departures");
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
        CheckRoads(map);
        CheckBridge(map);
        CheckTraffic();
        CheckLocalMeshes(map);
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
