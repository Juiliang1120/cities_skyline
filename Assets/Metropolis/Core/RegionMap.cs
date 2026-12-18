using System;

namespace Metropolis.Foundation
{
    // Local metres, X east, Z north. Vertex rows run from south to north.
    public sealed class RegionMap
    {
        public const int Cells = 384, Tile = 64, Pitch = 8, Half = Cells * Pitch / 2;
        public const int Limit = 1024;
        readonly float[] heights = new float[(Cells + 1) * (Cells + 1)];

        public RegionMap()
        {
            for (int j = 0; j <= Cells; j++)
            for (int i = 0; i <= Cells; i++)
                heights[j * (Cells + 1) + i] = Generate(i * Pitch - Half, j * Pitch - Half);
        }

        public float Vertex(int i, int j) => heights[j * (Cells + 1) + i];
        public static float Bound(float x) => Math.Max(-Limit, Math.Min(Limit, x));
        public static float ToMap(float x) => (x + Half) / (Half * 2f);
        public static float ToWorld(float u) => (2 * u - 1) * Half;

        // Match the mesh diagonal exactly, including shorelines and tile edges.
        public float Height(float x, float z)
        {
            float a = Math.Max(0, Math.Min(Cells, (x + Half) / Pitch));
            float b = Math.Max(0, Math.Min(Cells, (z + Half) / Pitch));
            int i = Math.Min((int)a, Cells - 1), j = Math.Min((int)b, Cells - 1);
            float u = a - i, v = b - j, east = Vertex(i + 1, j), north = Vertex(i, j + 1);
            return u + v <= 1
                ? Vertex(i, j) * (1 - u - v) + east * u + north * v
                : Vertex(i + 1, j + 1) * (u + v - 1) + north * (1 - u) + east * (1 - v);
        }

        public float Surface(float x, float z) => Math.Max(0, Height(x, z));

        static float Hash(int x, int z)
        {
            unchecked
            {
                uint v = (uint)(x * 374761393 + z * 668265263 + 4103);
                v = (v ^ (v >> 13)) * 1274126177u;
                return ((v ^ (v >> 16)) & 65535) / 32767.5f - 1;
            }
        }

        static float Smooth(float s) => s * s * (3 - 2 * s);
        public static float Noise(float x, float z)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
            float u = Smooth(x - i), v = Smooth(z - j);
            return (Hash(i, j) * (1 - u) + Hash(i + 1, j) * u) * (1 - v)
                 + (Hash(i, j + 1) * (1 - u) + Hash(i + 1, j + 1) * u) * v;
        }

        static float Hill(float x, float z, float w, float h) =>
            (float)Math.Exp(-x * x / (w * w) - z * z / (h * h));

        static float Generate(float x, float z)
        {
            float broad = Noise(x / 270, z / 270);
            float detail = Noise(x / 94, z / 94) + .42f * Noise(x / 38, z / 38)
                         + .15f * Noise(x / 15, z / 15);
            float ridges = 240 * Hill(x + 850, z - 735, 420, 500)
                         + 185 * Hill(x - 920, z - 560, 375, 660)
                         + 104 * Hill(x + 800, z + 540, 340, 280)
                         + 90 * Hill(x - 620, z + 410, 220, 190);
            float river = 178 * (float)Math.Sin(z * .005f + .65f) - .21f * z - 110;
            float width = 64 + Math.Max(0, -z - 40) * .52f + 15 * broad;
            float shore = Math.Min(Math.Abs(x - river) - width, z + 820 + 145 * broad);
            shore = Math.Min(shore, 1320 - Math.Max(Math.Abs(x), Math.Abs(z)));
            shore += 34 * broad + 15 * detail;
            float land = 23 + 12 * broad + 3 * detail + ridges * (1 + .25f * broad + .11f * detail);
            float bank = shore * .24f + 1.6f * detail;
            float t = Math.Max(0, 1 - Math.Abs(bank - land) / 32);
            float bed = Math.Max(-22, Math.Min(bank, land) - 8 * t * t);
            return bed + 48 * Hill(x + 115, z + 430, 90, 166) + 27 * Hill(x - 210, z + 742, 80, 48);
        }
    }
}
