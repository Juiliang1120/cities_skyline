using System;
using System.Collections.Generic;

namespace Metropolis
{
    public static class Oracle
    {
        // Separate reference implementations, never included in timed work.
        public static float[] Expected(Scenario s, Input input)
        {
            var result = new float[s.Count];
            var cells = new Dictionary<(int, int), int>();
            if (s.Work == Work.Grid)
                for (int i = 0; i < s.Count; i++)
                    cells.Add(((int)input.Read(i).X, (int)input.Read(i).Y), i);

            for (int i = 0; i < s.Count; i++)
            {
                Sample p = input.Read(i);
                switch (s.Work)
                {
                    case Work.Position: result[i] = (float)(p.Odometer + p.Speed / 30d); break;
                    case Work.Velocity: result[i] = (float)Math.Max(0, p.Speed + p.Acceleration / 30d); break;
                    case Work.Following:
                        result[i] = i == s.Count - 1 ? -1 : input.Read(i + 1).Odometer - (p.Odometer + 4);
                        break;
                    case Work.Grid:
                        for (int x = (int)p.X - 1; x <= (int)p.X + 1; x++)
                        for (int y = (int)p.Y - 1; y <= (int)p.Y + 1; y++)
                        {
                            if (!cells.TryGetValue((x, y), out int j) || i == j) continue;
                            Sample q = input.Read(j);
                            if (Math.Pow(q.X - p.X, 2) + Math.Pow(q.Y - p.Y, 2) <= 1) result[i]++;
                        }
                        break;
                    case Work.Route:
                        int start = i % (s.Nodes / 2), end = s.Nodes - 1 - i % 13;
                        var cost = new int[s.Nodes];
                        Array.Fill(cost, int.MaxValue);
                        cost[start] = 0;
                        for (int j = start; j < end; j++)
                        {
                            cost[j + 1] = Math.Min(cost[j + 1], cost[j] + 1 + (j + 1) % 5);
                            if (j + 2 <= end)
                                cost[j + 2] = Math.Min(cost[j + 2], cost[j] + 2 + (j + 2) % 7);
                        }
                        result[i] = cost[end];
                        break;
                }
            }
            return result;
        }

        public static void Check(Work work, int index, float expected, float actual)
        {
            double tolerance = work == Work.Position || work == Work.Velocity
                ? Math.Max(1e-6, Math.Abs(expected) * 1.2e-7) : 0;
            if (!(Math.Abs(actual - expected) <= tolerance))
                throw new InvalidOperationException($"{work}[{index}] expected {expected}, got {actual}");
        }
    }
}
