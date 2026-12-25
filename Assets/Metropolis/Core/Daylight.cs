using System;
using System.Numerics;

namespace Metropolis.Foundation
{
    // The HUD advances one minute per simulated second. Keep the presentation
    // clock continuous between ticks, including the wrap from midnight to 00:01.
    public readonly struct Daylight
    {
        public const int StartMinute = 480;
        public readonly Vector3 Direction;
        public readonly float Strength;

        public Daylight(double seconds)
        {
            double hour = (seconds % 1440 + StartMinute - 720) * (Math.PI / 720);
            float altitude = (float)Math.Cos(hour);
            // East is +X. Cap the projection at grazing angles and fade to
            // diffuse moonlight instead of casting horizon-length silhouettes.
            Direction = Vector3.Normalize(new Vector3(-(float)Math.Sin(hour),
                Math.Max(.44f,altitude),-.37f));
            float twilight = Math.Clamp((altitude+.16f)/.58f,0,1);
            Strength = twilight*twilight*(3-2*twilight);
        }
    }
}
