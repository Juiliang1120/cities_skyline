using System;
using System.Diagnostics;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
#if UNITY_EDITOR
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs.LowLevel.Unsafe;
#endif

namespace Metropolis
{
    public enum Mode { Managed, BurstSerial, Jobs, BurstJobs, EcsChunks }

    struct NativeInput : IInput
    {
        public NativeArray<Sample> Data;
        public Sample Read(int i) => Data[i];
    }

    struct Batch
    {
        public Scenario Scenario;
        [ReadOnly] public NativeArray<Sample> Source;
        [WriteOnly] public NativeArray<float> Output;

        public float Calculate(int i) =>
            Kernel.Evaluate(Scenario, new NativeInput { Data = Source }, i);

        [BurstDiscard]
        static void MarkFallback(ref bool fallback) => fallback = true;

        public float RequireBurst(int i)
        {
            bool fallback = false;
            MarkFallback(ref fallback);
            return fallback ? float.NaN : Calculate(i);
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    struct Serial : IJob
    {
        public Batch Data;
        public void Execute()
        {
            for (int i = 0; i < Data.Scenario.Count; i++)
                Data.Output[i] = Data.RequireBurst(i);
        }
    }

    struct ParallelManaged : IJobParallelFor
    {
        public Batch Data;
        public void Execute(int i) => Data.Output[i] = Data.Calculate(i);
    }

    [BurstCompile(CompileSynchronously = true)]
    struct ParallelBurst : IJobParallelFor
    {
        public Batch Data;
        public void Execute(int i) => Data.Output[i] = Data.RequireBurst(i);
    }

    public struct Entry : IComponentData
    {
        public int Index;
        public float Result;
    }

    [BurstCompile(CompileSynchronously = true)]
    struct Chunks : IJobChunk
    {
        public ComponentTypeHandle<Entry> Handle;
        [ReadOnly] public NativeArray<Sample> Source;
        public Scenario Scenario;

        public void Execute(in ArchetypeChunk chunk, int chunkIndex, bool useEnabledMask, in v128 mask)
        {
            // The query contains only Entry, which is not enableable.
            var entries = chunk.GetNativeArray(ref Handle);
            var data = new Batch { Scenario = Scenario, Source = Source };
            for (int k = 0; k < entries.Length; k++)
            {
                var item = entries[k];
                item.Result = data.RequireBurst(item.Index);
                entries[k] = item;
            }
        }
    }

    public sealed class UnityTrial : ITrial
    {
        readonly Mode mode;
        Batch data;
        World world;
        EntityQuery query;
        bool ownsQuery;
        public long ScheduleTicks { get; private set; }
        public long JoinTicks { get; private set; }

        public UnityTrial(Mode mode, Scenario s, Input input)
        {
            this.mode = mode;
            data.Scenario = s;
            try
            {
                data.Source = new NativeArray<Sample>(input.Data, Allocator.Persistent);
                if (mode != Mode.EcsChunks)
                {
                    data.Output = new NativeArray<float>(s.Count, Allocator.Persistent);
                    for (int i = 0; i < s.Count; i++) data.Output[i] = float.NaN;
                    return;
                }
                world = new World("Benchmark");
                var manager = world.EntityManager;
                var type = manager.CreateArchetype(ComponentType.ReadWrite<Entry>());
                using var entities = manager.CreateEntity(type, s.Count, Allocator.Temp);
                for (int i = 0; i < s.Count; i++)
                    manager.SetComponentData(entities[i], new Entry { Index = i, Result = float.NaN });
                query = manager.CreateEntityQuery(ComponentType.ReadWrite<Entry>());
                ownsQuery = true;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Tick()
        {
            int n = data.Scenario.Count;
            long start = Stopwatch.GetTimestamp();
            JobHandle job;
            switch (mode)
            {
                case Mode.Managed:
                    for (int i = 0; i < n; i++) data.Output[i] = data.Calculate(i);
                    return;
                case Mode.BurstSerial:
                    new Serial { Data = data }.Run();
                    return;
                case Mode.Jobs:
                    job = new ParallelManaged { Data = data }.Schedule(n, 64);
                    break;
                case Mode.BurstJobs:
                    job = new ParallelBurst { Data = data }.Schedule(n, 64);
                    break;
                case Mode.EcsChunks:
                    job = new Chunks {
                        Handle = world.EntityManager.GetComponentTypeHandle<Entry>(false),
                        Scenario = data.Scenario, Source = data.Source
                    }.ScheduleParallel(query, default);
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
            long scheduled = Stopwatch.GetTimestamp();
            job.Complete();
            ScheduleTicks += scheduled - start;
            JoinTicks += Stopwatch.GetTimestamp() - scheduled;
        }

        public void Validate(float[] expected)
        {
            if (mode == Mode.EcsChunks)
            {
                using var entries = query.ToComponentDataArray<Entry>(Allocator.Temp);
                var seen = new bool[expected.Length];
                if (entries.Length != expected.Length) throw new InvalidOperationException("ECS count mismatch");
                foreach (var item in entries)
                {
                    if (seen[item.Index]) throw new InvalidOperationException("Duplicate ECS index");
                    seen[item.Index] = true;
                    Oracle.Check(data.Scenario.Work, item.Index, expected[item.Index], item.Result);
                }
                return;
            }
            for (int i = 0; i < expected.Length; i++)
                Oracle.Check(data.Scenario.Work, i, expected[i], data.Output[i]);
        }

#if UNITY_EDITOR
        // A separate dispatch records ownership without adding instrumentation to
        // normal benchmarks. Each parallel index or unfiltered chunk owns one slot.
        struct Assignment
        {
            public int Thread, Items, Begin, End;
        }

        // Only the overlap probe shares a single atomic sequence across workers.
        // The two tickets bracket the actual job call, without a barrier or spin.
        static unsafe int Stamp(NativeArray<int> sequence)
        {
            if (sequence.Length == 0) return 0;
            return new UnsafeAtomicCounter32(sequence.GetUnsafePtr()).Add(1);
        }

        [BurstCompile(CompileSynchronously = true)]
        struct TraceParallel : IJobParallelFor
        {
            public ParallelBurst Job;
            [WriteOnly] public NativeArray<Assignment> Owners;
            [NativeDisableParallelForRestriction] public NativeArray<int> Sequence;
            public void Execute(int i)
            {
                int begin = Stamp(Sequence);
                Job.Execute(i);
                int end = Stamp(Sequence);
                Owners[i] = new Assignment { Thread = JobsUtility.ThreadIndex, Items = 1, Begin = begin, End = end };
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        struct TraceChunks : IJobChunk
        {
            public Chunks Job;
            [WriteOnly] public NativeArray<Assignment> Owners;
            [NativeDisableParallelForRestriction] public NativeArray<int> Sequence;
            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                int begin = Stamp(Sequence);
                Job.Execute(in chunk, index, useEnabledMask, in mask);
                int end = Stamp(Sequence);
                Owners[index] = new Assignment { Thread = JobsUtility.ThreadIndex, Items = chunk.Count, Begin = begin, End = end };
            }
        }

        public int[] TraceDistribution() => TraceDistribution(null);

        public int TraceWorkerOverlap()
        {
            var timeline = new JobTimeline();
            TraceDistribution(timeline);
            return timeline.Summarize();
        }

        int[] TraceDistribution(JobTimeline timeline)
        {
            if (mode != Mode.BurstJobs && mode != Mode.EcsChunks)
                throw new InvalidOperationException("Only parallel Burst trials support tracing");
            int n = mode == Mode.BurstJobs ? data.Scenario.Count : query.CalculateChunkCount();
            using var owners = new NativeArray<Assignment>(n, Allocator.TempJob);
            using var sequence = new NativeArray<int>(timeline == null ? 0 : 1, Allocator.TempJob);
            if (mode == Mode.BurstJobs)
                new TraceParallel { Job = new ParallelBurst { Data = data }, Owners = owners, Sequence = sequence }
                    .Schedule(n, 64).Complete();
            else
                new TraceChunks {
                    Job = new Chunks {
                        Handle = world.EntityManager.GetComponentTypeHandle<Entry>(false),
                        Scenario = data.Scenario, Source = data.Source
                    }, Owners = owners, Sequence = sequence
                }.ScheduleParallel(query, default).Complete();

            if (timeline != null && sequence[0] != 2 * n)
                throw new InvalidOperationException("Incomplete execution trace");
            var counts = new int[JobsUtility.ThreadIndexCount];
            int total = 0;
            foreach (var owner in owners)
            {
                if (owner.Items <= 0) throw new InvalidOperationException("Missing assignment");
                counts[owner.Thread] += owner.Items;
                timeline?.AddExecution(owner.Thread, owner.Begin, owner.End);
                total += owner.Items;
            }
            if (total != data.Scenario.Count) throw new InvalidOperationException("Incomplete distribution");
            return counts;
        }
#endif

        public bool ResourcesReleased => !data.Source.IsCreated && !data.Output.IsCreated &&
            !ownsQuery && (world == null || !world.IsCreated);

        public void Dispose()
        {
            if (world != null && world.IsCreated)
            {
                if (ownsQuery)
                {
                    query.Dispose();
                    ownsQuery = false;
                }
                world.Dispose();
            }
            if (data.Output.IsCreated) data.Output.Dispose();
            if (data.Source.IsCreated) data.Source.Dispose();
        }
    }
}
