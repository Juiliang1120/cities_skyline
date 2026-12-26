using System;

namespace Metropolis.Foundation
{
    // One remainder unit is 1 / (Hz * 1,000,000) seconds of simulation time.
    public sealed class SimulationClock
    {
        public const int Hz = 30, MaxSteps = 12, MaxSpeed = 8;
        const long Unit = 1000000;
        long pending;
        public long Tick { get; private set; }
        public long Backlog => pending / Unit;
        public double Alpha => Math.Min(1d, pending / (double)Unit);
        public double RenderSeconds => (Tick == 0 ? 0 : Tick - 1 + Alpha) / Hz;
        public int Speed { get; private set; } = 1;
        public bool Paused { get; private set; }
        public event Action<long> Stepped;

        public void TogglePause() => Paused = !Paused;

        public void SetSpeed(int speed)
        {
            if (speed != 1 && speed != 2 && speed != 4 && speed != MaxSpeed) throw new ArgumentOutOfRangeException(nameof(speed));
            Speed = speed;
            Paused = false;
        }

        // Sample absolute timestamps in the host before taking differences.
        public int Advance(long elapsedMicroseconds)
        {
            if (elapsedMicroseconds < 0) throw new ArgumentOutOfRangeException(nameof(elapsedMicroseconds));
            if (Paused) return 0;
            pending = checked(pending + elapsedMicroseconds * Hz * Speed);
            int steps = (int)Math.Min(Backlog, MaxSteps);
            for (int i = 0; i < steps; ++i)
            {
                pending -= Unit;
                Tick++;
                Stepped?.Invoke(Tick);
            }
            return steps;
        }
    }

    public sealed class TickScheduler
    {
        public event Action<long> EveryTick, EveryThird, EverySixth, EachSecond, EveryFiveSeconds;

        public void Dispatch(long tick)
        {
            EveryTick?.Invoke(tick);
            if (tick % 3 == 0) EveryThird?.Invoke(tick);
            if (tick % 6 == 0) EverySixth?.Invoke(tick);
            if (tick % SimulationClock.Hz == 0) EachSecond?.Invoke(tick);
            if (tick % (5 * SimulationClock.Hz) == 0) EveryFiveSeconds?.Invoke(tick);
        }
    }
}
