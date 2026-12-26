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
        public readonly float Glow;
        public readonly Vector3 Horizon;

        static float Smooth(float value)
        {
            float t=Math.Clamp(value,0,1);
            return t*t*(3-2*t);
        }

        public Daylight(double seconds)
        {
            double hour = (seconds % 1440 + StartMinute - 720) * (Math.PI / 720);
            float altitude = (float)Math.Cos(hour);
            // East is +X. Cap the projection at grazing angles and fade to
            // diffuse moonlight instead of casting horizon-length silhouettes.
            Direction = Vector3.Normalize(new Vector3(-(float)Math.Sin(hour),
                Math.Max(.44f,altitude),-.37f));
            Strength = Smooth((altitude+.16f)/.58f);

            // Use the true altitude, before the shadow projection cap.
            // Peak roughly 35 minutes after sunrise and before sunset.
            Glow = Smooth((altitude+.16f)/.31f)*Smooth((.5f-altitude)/.35f);
            var sky=Vector3.Lerp(new Vector3(.165f,.243f,.337f),new Vector3(.76f,.85f,.87f),Strength);
            var gold=new Vector3(1f,.80f,.36f+.24f*Strength);
            Horizon=Vector3.Lerp(sky,gold,Glow*.9f);
        }
    }
}
