using System;
using System.Collections.Generic;

namespace Metropolis
{
    // Use one timeline per dispatch (event order) or profiler capture (ms).
    // Nested markers on one thread count once. Touching intervals do not overlap.
    public sealed class JobTimeline
    {
        readonly Dictionary<int, List<(double start, double end)>> tracks =
            new Dictionary<int, List<(double, double)>>();

        public void AddExecution(int threadIndex, int begin, int end)
        {
            if (threadIndex < 0 || begin < 0 || end <= begin)
                throw new ArgumentException("Invalid job execution interval");
            // Unity job index zero is reserved for main-thread participation.
            if (threadIndex != 0) Add(threadIndex, begin, end - begin);
        }

        public void Add(int thread, double start, double duration)
        {
            if (duration <= 0) return;
            if (!tracks.TryGetValue(thread, out var spans))
                tracks.Add(thread, spans = new List<(double, double)>());
            spans.Add((start, start + duration));
        }

        public int Summarize(Action<int, double> threadTime = null)
        {
            var events = new List<(double time, int change)>();
            foreach (var pair in tracks)
            {
                var spans = pair.Value;
                spans.Sort();
                var (begin, end) = spans[0];
                double busy = 0;
                void Close()
                {
                    busy += end - begin;
                    events.Add((begin, 1));
                    events.Add((end, -1));
                }
                foreach (var span in spans)
                {
                    if (span.start > end)
                    {
                        Close();
                        begin = span.start;
                    }
                    end = Math.Max(end, span.end);
                }
                Close();
                threadTime?.Invoke(pair.Key, busy);
            }
            events.Sort();
            int current = 0, peak = 0;
            foreach (var point in events)
            {
                current += point.change;
                peak = Math.Max(peak, current);
            }
            return peak;
        }
    }
}
