using System;
using System.Collections.Generic;

namespace Metropolis
{
    // Aggregate profiler spans per thread. Nested markers on the same thread
    // must not count as parallel work, and touching intervals do not overlap.
    public sealed class JobTimeline
    {
        readonly Dictionary<int, List<(double start, double end)>> tracks =
            new Dictionary<int, List<(double, double)>>();

        public void Add(int thread, double start, double duration)
        {
            if (duration <= 0) return;
            if (!tracks.TryGetValue(thread, out var spans))
                tracks.Add(thread, spans = new List<(double, double)>());
            spans.Add((start, start + duration));
        }

        public int Summarize(Action<int, double> threadTime)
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
                threadTime(pair.Key, busy);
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
