using System;

namespace Metropolis.Foundation
{
    // Accumulate AppKit points between Unity frames. A pinch supersedes any
    // remaining scroll momentum in the same frame, even at the zoom limits.
    public struct MapGestures
    {
        double x, y, inertiaX, inertiaY, wheel, magnification;
        public bool HasInput => x != 0 || y != 0 || inertiaX != 0 || inertiaY != 0 ||
                                wheel != 0 || magnification != 0;

        public void Scroll(double dx, double dy, bool precise, bool phased, bool momentum)
        {
            if (!Finite(dx) || !Finite(dy)) return;
            if (precise && (phased || momentum))
            {
                // AppKit already accounts for the user's Natural Scrolling setting.
                if (momentum) { inertiaX += dx; inertiaY += dy; }
                else { x += dx; y += dy; }
            }
            else wheel -= dy * (precise ? .0047 : .14);
        }

        public void Magnify(double delta)
        {
            if (Finite(delta)) magnification += delta;
        }

        public void Resolve(bool reduceMotion, out float horizontal, out float vertical,
                            out float zoom, out bool pinch)
        {
            pinch = magnification != 0;
            horizontal = pinch ? 0 : (float)(x + (reduceMotion ? 0 : inertiaX));
            vertical = pinch ? 0 : (float)(y + (reduceMotion ? 0 : inertiaY));
            // SurveyCamera takes log distance. A positive spread decreases range.
            zoom = (float)(pinch ? -magnification : wheel);
        }

        static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }
}
