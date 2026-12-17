using System;
using System.Collections.Generic;

namespace Metropolis
{
    public enum Work { Position, Velocity, Following, Grid, Route }

    public struct Sample
    {
        public float X, Y, Speed, Acceleration, Odometer;
    }

    public interface IInput { Sample Read(int index); }

    public struct Input : IInput
    {
        public Sample[] Data;
        public Sample Read(int i) => Data[i];
    }

    public struct Scenario
    {
        public Work Work;
        public int Count, Nodes;
        public const int Width = 256;
        public const int Seed = 4103;

        public static IEnumerable<Scenario> Suite(bool stress = false)
        {
            foreach (int count in new[] { 1000, 10000, 100000, 1000000 })
            {
                if (count == 1000000 && !stress) break;
                for (Work w = Work.Position; w <= Work.Grid; w++)
                    yield return new Scenario { Work = w, Count = count };
            }
            foreach (int nodes in new[] { 256, 4096 })
                foreach (int requests in new[] { 32, 256 })
                    yield return new Scenario { Work = Work.Route, Count = requests, Nodes = nodes };
        }

        public Input Generate()
        {
            var random = new Random(Seed);
            var data = new Sample[Count];
            for (int i = 0; i < Count; ++i)
            {
                data[i] = new Sample {
                    X = i % Width + random.Next(8) / 8f, Y = i / Width + random.Next(8) / 8f,
                    Speed = random.Next(256) / 8f, Acceleration = random.Next(-32, 33) / 8f,
                    Odometer = i * 8 + random.Next(4)
                };
            }
            return new Input { Data = data };
        }
    }

    public static class Kernel
    {
        public static float Evaluate<T>(Scenario s, T input, int i) where T : struct, IInput
        {
            Sample p = input.Read(i);
            switch (s.Work)
            {
                case Work.Position: return p.Odometer + p.Speed / 30f;
                case Work.Velocity: return Math.Max(0f, p.Speed + p.Acceleration / 30f);
                case Work.Following:
                    return i + 1 == s.Count ? -1f : input.Read(i + 1).Odometer - p.Odometer - 4f;
                case Work.Grid:
                    const int width = Scenario.Width;
                    int nearby = 0;
                    for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        int j = i + y * width + x;
                        if (j == i || (uint)j >= s.Count || (uint)(i % width + x) >= width) continue;
                        Sample other = input.Read(j);
                        float dx = p.X - other.X, dy = p.Y - other.Y;
                        if (dx * dx + dy * dy <= 1f) nearby++;
                    }
                    return nearby;
                default:
                    return Route(i % (s.Nodes / 2), s.Nodes - 1 - i % 13);
            }
        }

        // Forward road DAG. Each node has a local edge and a two-block express edge.
        // Only the two most recent distances can affect the next relaxation.
        static int Route(int start, int end)
        {
            int prev = 1000000, current = 0;
            for (int j = start + 1; j <= end; j++)
            {
                int next = Math.Min(current + 1 + j % 5, prev + 2 + j % 7);
                prev = current;
                current = next;
            }
            return current;
        }
    }
}
