using System;

namespace Metropolis.Foundation
{
    // Nearest-rank frame durations in milliseconds, sampled without sorting the live ring.
    public sealed class FrameTimes
    {
        const int Capacity = 200;
        readonly long[] samples = new long[Capacity], ordered = new long[Capacity];
        int next, count;
        public void Clear() => next = count = 0;

        public void Record(long microseconds)
        {
            samples[next] = microseconds;
            next = (next + 1) % Capacity;
            if (count < Capacity) count++;
        }

        public void Percentiles(out double p95, out double p99)
        {
            if (count == 0) { p95 = p99 = 0; return; }
            Array.Copy(samples,ordered,count);
            Array.Sort(ordered,0,count);
            p95 = ordered[(95 * count - 1)/100] / 1000d;
            p99 = ordered[(99 * count - 1)/100] / 1000d;
        }
    }
}
