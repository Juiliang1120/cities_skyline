using System;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Local metres, X east, Z north. Vertex rows run from south to north.
    public sealed class RegionMap
    {
        public const int Cells = 384, Tile = 64, Pitch = 8, Half = Cells * Pitch / 2;
        public const int Limit = 1024;
        readonly float[] heights = new float[(Cells + 1) * (Cells + 1)];

        public TaipeiTerrain Survey { get; }
        public RegionMap() : this(null) {}

        public RegionMap(TaipeiTerrain survey)
        {
            Survey=survey;
            for (int j = 0; j <= Cells; j++)
            for (int i = 0; i <= Cells; i++)
            {
                float x=i*Pitch-Half, z=j*Pitch-Half;
                heights[j*(Cells+1)+i]=survey==null ? Generate(x,z) : survey.Elevation(x,z)-TaipeiTerrain.WaterLevel;
            }
        }

        float[] graded, weight, weightedHeight, coverage;
        public float Vertex(int i, int j) => (graded??heights)[j * (Cells + 1) + i];

        // Reconstruct the local road bed from immutable survey samples.
        // Overlapping corridors share a weighted grade at a junction.
        public void Grade(RoadNetwork graph,bool full=false)
        {
            if(graded==null)
            {
                graded=(float[])heights.Clone();
                weight=new float[heights.Length]; weightedHeight=new float[heights.Length];
                coverage=new float[heights.Length];
            }
            const int stride=Cells+1;
            int west=Grid(graph.ChangeMin.X),east=Grid(graph.ChangeMax.X);
            int south=Grid(graph.ChangeMin.Y),north=Grid(graph.ChangeMax.Y);
            if(full) { west=south=0; east=north=Cells; }
            for(int z=south;z<=north;z++)
                for(int x=west;x<=east;x++)
                {
                    int k=z*stride+x;
                    weight[k]=weightedHeight[k]=coverage[k]=0;
                }

            var paths=graph.Paths;
            for(int index=0;index<paths.Count;index++)
            {
                var path=paths[index];
                float half=path.Spec.Width*.5f, radius=half+12;
                if(!full && !graph.Affected(path.Min,path.Max,radius+Pitch)) continue;
                // Integrate along arc length so a densely sampled curve has
                // the same influence as a straight line at a crossing.
                int count=(int)Math.Ceiling(path.Length/2);
                float step=path.Length/count;
                for(int i=0;i<count;i++)
                {
                    if(path.DeckAt((i+.5f)*step).Weight>=1) continue;
                    V p=path.At((i+.5f)*step);
                    float target=NaturalHeight(p.X,p.Y);
                    int x0=Math.Max(west,Grid(p.X-radius)),x1=Math.Min(east,Grid(p.X+radius));
                    int z0=Math.Max(south,Grid(p.Y-radius)),z1=Math.Min(north,Grid(p.Y+radius));
                    for(int z=z0;z<=z1;z++)
                    for(int x=x0;x<=x1;x++)
                    {
                        int k=z*stride+x;
                        if(heights[k]<=0) continue;
                        float d=V.Distance(new V(x*Pitch-Half,z*Pitch-Half),p);
                        if(d>=radius) continue;
                        float influence=1-d*d/(radius*radius);
                        float w=step*influence*influence;
                        weight[k]+=w; weightedHeight[k]+=target*w;
                        coverage[k]=Math.Max(coverage[k],Smooth(Math.Min(1,(radius-d)/10)));
                    }
                }
            }
            for(int z=south;z<=north;z++)
            for(int x=west;x<=east;x++)
            {
                int k=z*stride+x;
                graded[k]=weight[k]>0 ? heights[k]+coverage[k]*(weightedHeight[k]/weight[k]-heights[k]) : heights[k];
            }
            static int Grid(float x) => Math.Clamp((int)((x+Half)/Pitch),0,Cells);
        }
        public static float Bound(float x) => Math.Max(-Limit, Math.Min(Limit, x));
        public static float ToMap(float x) => (x + Half) / (Half * 2f);
        public static float ToWorld(float u) => (2 * u - 1) * Half;

        // Match the mesh diagonal exactly, including shorelines and tile edges.
        public float Height(float x,float z) => Sample(graded??heights,x,z);
        public float NaturalHeight(float x,float z) => Sample(heights,x,z);
        static float Sample(float[] grid,float x,float z) => Sample(grid,x,z,out _);
        static float Sample(float[] grid,float x,float z,out int plane)
        {
            float Vertex(int u,int v) => grid[v*(Cells+1)+u];
            float a = Math.Max(0, Math.Min(Cells, (x + Half) / Pitch));
            float b = Math.Max(0, Math.Min(Cells, (z + Half) / Pitch));
            int i = Math.Min((int)a, Cells - 1), j = Math.Min((int)b, Cells - 1);
            float u = a - i, v = b - j, east = Vertex(i + 1, j), north = Vertex(i, j + 1);
            plane=2*(j*Cells+i)+(u+v<=1?0:1);
            return u + v <= 1
                ? Vertex(i, j) * (1 - u - v) + east * u + north * v
                : Vertex(i + 1, j + 1) * (u + v - 1) + north * (1 - u) + east * (1 - v);
        }

        public float Surface(float x, float z) => Math.Max(0, Height(x, z));

        internal float Surface(float x,float z,out int plane) =>
            Math.Max(0,Sample(graded??heights,x,z,out plane));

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
