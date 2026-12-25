using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // One mesh per tile with fixed vertices. Foliage, shadows and shore share the terrain material.
    internal sealed class Landscape : IDisposable
    {
        public SunShadows Shadows { get; private set; }
        static readonly int Phase = Shader.PropertyToID("_WavePhase");
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector4> data = new List<Vector4>();
        readonly List<int> indices = new List<int>();
        readonly System.Random random = new System.Random(4103);
        readonly RegionMap map;
        sealed class TileData
        {
            public Mesh Mesh;
            public int[] Indices;
            public RoadGeometry.Canopy[] Trees;
            public int X,Z,Visible;
            public Vector3[] Original;
        }
        readonly List<TileData> woodland=new List<TileData>();
        readonly List<RoadPath> nearby=new List<RoadPath>();
        readonly List<RoadGeometry.Canopy> locations = new List<RoadGeometry.Canopy>();
        readonly bool roads;
        readonly GameObject parent;
        readonly Material material;
        readonly Texture2D detail;
        public Texture2D Overview { get; }
        public int Trees { get; private set; }

        public Landscape(Transform host, RegionMap region, bool editable=false)
        {
            map = region; roads = editable;
            var shader = Resources.Load<Shader>("Atlas/Coast");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Coast shader unavailable");
            parent = new GameObject(map.Survey==null ? "Jade Inlet" : "Taipei");
            parent.transform.SetParent(host, false);
            material = new Material(shader);
            Overview = new Texture2D(192, 192, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            try
            {
                // Independent, mip-filtered channels for soil, foliage and ripples.
                const int size=256;
                detail=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                    { wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Trilinear };
                var pixels=new Color32[size*size];
                var rng=new System.Random(8327);
                for(int i=0;i<pixels.Length;i++)
                    pixels[i]=new Color32((byte)rng.Next(256),(byte)rng.Next(256),(byte)rng.Next(256),255);
                detail.SetPixels32(pixels);
                detail.Apply(true,true);
                Shadows=new SunShadows(detail);
                material.SetTexture("_BridgeShade",Shadows.BridgeMask);
                for (int j = 0; j < RegionMap.Cells; j += RegionMap.Tile)
                for (int i = 0; i < RegionMap.Cells; i += RegionMap.Tile)
                    MakeTile(i, j);
                if(map.Survey!=null)
                    for(int side=0;side<4;side++) MakeHorizon(side);
                Overview.Apply(false, true);
                points.Clear(); colors.Clear(); data.Clear(); indices.Clear();
            }
            catch { Dispose(); throw; }
        }

        static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Tint(Color c, float light) => new Color(c.r * light, c.g * light, c.b * light);
        float Random01() => (float)random.NextDouble();

        void Add(Vector3 p, Color c, float height, float feature = 0, Vector3 normal = default)
        {
            points.Add(p);
            colors.Add(c);
            data.Add(new Vector4(height,feature,normal.x,normal.z));
        }

        void Triangle(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        void MakeTile(int left, int bottom)
        {
            points.Clear(); colors.Clear(); data.Clear(); indices.Clear();
            const int side = RegionMap.Tile, stride = side + 1;
            for (int v = 0; v <= side; v++)
            for (int u = 0; u <= side; u++)
            {
                int i = left + u, j = bottom + v;
                float x = i * RegionMap.Pitch - RegionMap.Half, z = j * RegionMap.Pitch - RegionMap.Half;
                float h = map.NaturalHeight(x,z);
                var n = new Vector3(map.NaturalHeight(x-8, z) - map.NaturalHeight(x+8, z), 16,
                    map.NaturalHeight(x, z-8) - map.NaturalHeight(x, z+8)).normalized;
                Color ground=Ground(x,z,h,n);
                if (i % 2 == 0 && j % 2 == 0 && u < side && v < side)
                    Overview.SetPixel(i/2, j/2, h <= 0 ? Color.Lerp(Rgb(0x264857), Rgb(0x729089), 1+h/9) : ground);
                // Only the island has an entirely submerged perimeter.
                if(map.Survey==null)
                {
                    if (i == 0 || i == RegionMap.Cells) x *= 5;
                    if (j == 0 || j == RegionMap.Cells) z *= 5;
                }
                int a = points.Count;
                Add(new Vector3(x, Mathf.Max(0, h), z), ground,h,0,n);
                if (u < side && v < side)
                {
                    Triangle(a, a+stride, a+1);
                    Triangle(a+1, a+stride, a+stride+1);
                }
            }
            locations.Clear();
            for (int k = 0; k < 1720; k++)
            {
                float x = (left + Random01()*side)*RegionMap.Pitch - RegionMap.Half;
                float z = (bottom + Random01()*side)*RegionMap.Pitch - RegionMap.Half;
                float y = map.NaturalHeight(x,z);
                if (y < (map.Survey==null ? 4 : 1.7f) || (map.Survey==null && y > 168)) continue;
                float density=Woodland(x,z);
                if (density + y*.004f < .38f && Random01() > .035f) continue;
                Plant(new Vector3(x,y,z));
            }

            Upload($"Region {left} {bottom}",left,bottom,roads);
        }

        static float Woodland(float x,float z) =>
            RegionMap.Noise(x/159,z/159)+.38f*RegionMap.Noise(x/38,z/38);

        Color Ground(float x,float z,float h,Vector3 n)
        {
            float moisture=.5f+.34f*RegionMap.Noise(x/210,z/210)+.22f*RegionMap.Noise(x/64,z/64);
            float density=Mathf.SmoothStep(0,1,Mathf.Clamp01((Woodland(x,z)+h*.004f-.12f)*1.8f));
            Color grass=Color.Lerp(Rgb(0x9b9968),Rgb(0x547758),moisture);
            Color ground=Color.Lerp(grass,Rgb(0x365747),density*.82f);
            float stone=Mathf.Max((h-180)/175,(1-n.y)*3.3f);
            ground=Color.Lerp(ground,Rgb(0x807e70),stone);
            float beach=map.Survey==null ? (h-.3f)/4 : h/2.2f;
            ground=Color.Lerp(Rgb(map.Survey==null ? 0xb7ac8a : 0x8e896b),ground,
                Mathf.SmoothStep(0,1,Mathf.Clamp01(beach)));
            return ground;
        }

        // Extend all four edges with actual survey samples. The inner row shares
        // every vertex with the 8 m playable mesh, then spacing grows outward.
        void MakeHorizon(int side)
        {
            points.Clear(); colors.Clear(); data.Clear(); indices.Clear();
            const int stride=RegionMap.Cells+1, rows=40;
            var survey=map.Survey;
            for(int j=0;j<=rows;j++)
            {
                float d=RegionMap.Half+(TaipeiTerrain.Radius-RegionMap.Half)*(j/(float)rows);
                for(int i=0;i<stride;i++)
                {
                    float x=d*(i-RegionMap.Cells/2)/(RegionMap.Cells/2), z=d;
                    for(int turn=0;turn<side;turn++) (x,z)=(z,-x);
                    float h=Height(x,z);
                    var n=new Vector3(Height(x-20,z)-Height(x+20,z),40,Height(x,z-20)-Height(x,z+20)).normalized;
                    int k=points.Count;
                    Add(new Vector3(x,Mathf.Max(0,h),z),Ground(x,z,h,n),h,0,n);
                    if(i==RegionMap.Cells || j==rows) continue;
                    Triangle(k,k+stride,k+1);
                    Triangle(k+1,k+stride,k+stride+1);
                }
            }
            Upload($"Taipei horizon {side}",0,0,false);

            float Height(float x,float z) => survey.Elevation(
                Mathf.Clamp(x,-TaipeiTerrain.Radius,TaipeiTerrain.Radius),
                Mathf.Clamp(z,-TaipeiTerrain.Radius,TaipeiTerrain.Radius))-TaipeiTerrain.WaterLevel;
        }

        void Upload(string name,int left,int bottom,bool editable)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            meshes.Add(mesh);
            Shadows.FinishTrees(mesh);
            mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetUVs(0, data);
            mesh.SetTriangles(indices, 0);
            if (editable) woodland.Add(new TileData { Mesh=mesh, Indices=indices.ToArray(),
                Trees=locations.ToArray(), X=left, Z=bottom, Visible=locations.Count, Original=points.ToArray() });
            else mesh.UploadMeshData(true);
            var tile = new GameObject(mesh.name);
            tile.transform.SetParent(parent.transform, false);
            tile.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = tile.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Stagger the lobes at different heights. Keep a fixed stride so edits
        // can hide one crown and its trunk without touching the neighbouring trees.
        const int Sectors=7, TreeVertices=2+3*Sectors+6, TreeIndices=(6*Sectors+6)*3;
        void Plant(Vector3 p)
        {
            Trees++;
            float h=6+12*Random01();
            bool pine=Random01()<(p.y>72 ? .7f : .22f);
            float radius=h*(pine ? .19f : .32f);
            Color crown=Color.Lerp(Rgb(0x204a3c),pine ? Rgb(0x547953) : Rgb(0x839343),Random01());
            float angle=Random01()*6.283185f;
            var canopy=new RoadGeometry.Canopy(new V(p.x,p.z),h,radius);
            Shadows.Add(canopy);
            if(roads) locations.Add(canopy);
            int start=points.Count;
            Add(p+Vector3.up*h,Tint(crown,1.29f),p.y,1);
            Add(p+Vector3.up*(h*.18f),Tint(crown,.43f),p.y,1);
            // Keep the same number of random draws per tree as the original map.
            for(int i=0;i<Sectors;i++)
            {
                Vector3 top=Direction(i),mid=Direction(i+.43f),low=Direction(i-.08f);
                float f=Random01(),g=Random01(),k=Random01();
                float waviness=i<3 ? Random01() : k;
                float r=radius*(.83f+.33f*f);
                Add(p+top*r*(pine?.37f:.73f)+Vector3.up*(h*(.69f+.17f*g)),
                    Tint(crown,1.02f+.19f*k),p.y,1,top*.68f);
                Add(p+mid*radius*(pine?.79f:1.08f)*(1.14f-.3f*f)+Vector3.up*(h*(.43f+.17f*waviness)),
                    Tint(crown,.82f+.16f*g),p.y,1,mid*.97f);
                Add(p+low*r*(pine?1f:.84f)+Vector3.up*(h*((pine?.20f:.29f)+.12f*g)),
                    Tint(crown,.56f+.13f*f),p.y,1,low*.94f);
                int a=start+2+3*i,b=start+2+3*((i+1)%Sectors);
                Triangle(start,b,a); Triangle(a,b,a+1); Triangle(b,b+1,a+1);
                Triangle(a+1,b+1,a+2); Triangle(b+1,b+2,a+2); Triangle(start+1,a+2,b+2);
            }
            int trunk=points.Count;
            for(int i=0;i<3;i++)
            {
                Vector3 q=p+Direction(i*Sectors/3f)*(.016f*h);
                Add(q-Vector3.up,Rgb(0x342f26),p.y,2);
                Add(q+Vector3.up*(h*.42f),Rgb(0x655337),p.y,2);
                int a=trunk+i*2,b=trunk+((i+1)%3)*2;
                Triangle(a,a+1,b); Triangle(b,a+1,b+1);
            }

            Vector3 Direction(float i)
            {
                float theta=angle+i*(Mathf.PI*2/Sectors);
                return new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta));
            }
        }

        public void ClearRightsOfWay(RoadNetwork graph,bool full=false)
        {
            map.Grade(graph,full);
            Shadows.ProjectBridges(map,graph);
            const int ground=RegionMap.Tile*RegionMap.Tile*6, tree=TreeIndices, stride=RegionMap.Tile+1;
            foreach(var tile in woodland)
            {
                V lo=new V(tile.X,tile.Z)*RegionMap.Pitch-new V(RegionMap.Half);
                V hi=lo+new V(RegionMap.Tile*RegionMap.Pitch);
                if(!full && !graph.Affected(lo,hi,24)) continue;
                nearby.Clear();
                foreach(var path in graph.Paths)
                    if(path.Max.X>=lo.X-20 && path.Max.Y>=lo.Y-20 && path.Min.X<=hi.X+20 && path.Min.Y<=hi.Y+20)
                        nearby.Add(path);
                indices.Clear(); points.Clear(); points.AddRange(tile.Original);
                tile.Mesh.GetUVs(0,data);
                for(int j=0;j<ground;j++) indices.Add(tile.Indices[j]);
                for(int j=0;j<stride*stride;j++)
                {
                    float h=map.Vertex(tile.X+j%stride,tile.Z+j/stride);
                    Vector3 point=points[j]; point.y=Math.Max(0,h); points[j]=point;
                    float x=point.x,z=point.z;
                    var normal=new Vector3(map.Height(x-8,z)-map.Height(x+8,z),16,
                        map.Height(x,z-8)-map.Height(x,z+8)).normalized;
                    data[j]=new Vector4(h,0,normal.x,normal.z);
                }
                Trees-=tile.Visible; tile.Visible=0;
                for(int i=0;i<tile.Trees.Length;i++)
                {
                    var p=tile.Trees[i].Point;
                    if(Covered(p)) continue;
                    Shadows.Add(tile.Trees[i]);
                    tile.Visible++;
                    for(int j=0;j<tree;j++) indices.Add(tile.Indices[ground+i*tree+j]);
                    float lift=map.Height(p.X,p.Y)-map.NaturalHeight(p.X,p.Y);
                    for(int j=0;j<TreeVertices;j++)
                    {
                        int index=stride*stride+i*TreeVertices+j;
                        var v=points[index];
                        v.y+=lift;
                        points[index]=v;
                    }
                }
                Shadows.FinishTrees(tile.Mesh);
                Trees+=tile.Visible;
                tile.Mesh.SetVertices(points); tile.Mesh.SetUVs(0,data);
                tile.Mesh.SetTriangles(indices,0);
            }
        }

        bool Covered(V point)
        {
            foreach(var road in nearby)
            {
                float r=road.Spec.Width*.5f+3;
                if(V.DistanceSquared(point,V.Clamp(point,road.Min,road.Max))>r*r) continue;
                var pts=road.Points;
                for(int i=1;i<pts.Count;i++)
                    if(V.DistanceSquared(point,RoadNetwork.Project(point,pts[i-1],pts[i]))<=r*r) return true;
            }
            return false;
        }

        public void Animate(double seconds,Daylight light)
        {
            Shadows.Animate(seconds,light);
            material.SetFloat(Phase,(float)(seconds % (Math.PI*20)));
        }
        public void Select(Vector3 point) => material.SetVector("_Point", new Vector4(point.x,point.z,1,0));
        public void Deselect() => material.SetVector("_Point", Vector4.zero);
        public void Contours(bool on) => material.SetFloat("_Contours",on ? 1 : 0);

        public void Dispose()
        {
            UnityEngine.Object.Destroy(parent);
            foreach (var mesh in meshes) UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
            Shadows?.Dispose();
            UnityEngine.Object.Destroy(detail);
            UnityEngine.Object.Destroy(Overview);
        }
    }
}
