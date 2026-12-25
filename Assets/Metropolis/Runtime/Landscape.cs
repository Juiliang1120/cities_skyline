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
        static readonly Vector3 Sun = new Vector3(-.58f, .77f, .26f).normalized;
        static readonly int Phase = Shader.PropertyToID("_WavePhase");
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> data = new List<Vector2>();
        readonly List<int> indices = new List<int>();
        readonly System.Random random = new System.Random(4103);
        readonly RegionMap map;
        sealed class TileData
        {
            public Mesh Mesh;
            public int[] Indices;
            public V[] Trees;
            public int X,Z,Visible;
            public Vector3[] Original;
        }
        readonly List<TileData> woodland=new List<TileData>();
        readonly List<RoadPath> nearby=new List<RoadPath>();
        readonly List<V> locations = new List<V>();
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
                material.SetTexture("_Detail",detail);
                material.SetTexture("_BridgeShade",Texture2D.blackTexture);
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

        void Add(Vector3 p, Color c, float height, float feature = 0)
        {
            points.Add(p);
            colors.Add(c);
            data.Add(new Vector2(height, feature));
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
                float h = map.Vertex(i, j);
                var n = new Vector3(map.Height(x-8, z) - map.Height(x+8, z), 16,
                    map.Height(x, z-8) - map.Height(x, z+8)).normalized;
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
                Add(new Vector3(x, Mathf.Max(0, h), z), ground, h);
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
                float y = map.Height(x,z);
                if (y < (map.Survey==null ? 4 : 1.7f) || (map.Survey==null && y > 168)) continue;
                float density=Woodland(x,z);
                if (density + y*.004f < .38f && Random01() > .035f) continue;
                if (roads) locations.Add(new V(x,z));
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
            float sun=Mathf.Max(0,Vector3.Dot(n,Sun));
            return Tint(ground,.49f+.66f*sun);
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
                    Add(new Vector3(x,Mathf.Max(0,h),z),Ground(x,z,h,n),h);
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

        // Two irregular crown rings, a triangular trunk and a soft ground shadow.
        // Keep the stride fixed for fast index-only hiding along edited roads.
        const int Sectors=6, ShadowStart=2+2*Sectors+6;
        const int TreeVertices=ShadowStart+1+Sectors, TreeIndices=(5*Sectors+6)*3;
        void Plant(Vector3 p)
        {
            Trees++;
            float h=6+12*Random01();
            bool pine=Random01()<(p.y>72 ? .7f : .22f);
            float radius=h*(pine ? .19f : .32f);
            Color crown=Color.Lerp(Rgb(0x1b4339),pine ? Rgb(0x507552) : Rgb(0x839343),Random01());
            float angle=Random01()*6.283185f;
            int start=points.Count;
            Add(p+Vector3.up*h,Tint(crown,1.35f),p.y,1);
            Add(p+Vector3.up*(h*.16f),Tint(crown,.39f),p.y,1);
            for(int i=0;i<Sectors;i++)
            {
                Vector3 dir=Direction(i);
                float light=Vector3.Dot(Sun,dir);
                float r=radius*(.82f+.32f*Random01());
                Add(p+dir*r*(pine?.48f:.83f)+Vector3.up*(h*(.68f+.14f*Random01())),
                    Tint(crown,1.03f+.53f*light+.17f*Random01()),p.y,1);
                Add(p+dir*r+Vector3.up*(h*((pine?.21f:.34f)+.13f*Random01())),
                    Tint(crown,.61f+.41f*light),p.y,1);
                int a=start+2+2*i,b=start+2+2*((i+1)%Sectors);
                Triangle(start,b,a); Triangle(a,b,a+1); Triangle(b,b+1,a+1);
                Triangle(start+1,a+1,b+1);
            }
            int trunk=points.Count;
            for(int i=0;i<3;i++)
            {
                Vector3 q=p+Direction(2*i)*(.016f*h);
                Add(q-Vector3.up,Rgb(0x342f26),p.y,1);
                Add(q+Vector3.up*(h*.42f),Rgb(0x655337),p.y,1);
                int a=trunk+i*2,b=trunk+((i+1)%3)*2;
                Triangle(a,a+1,b); Triangle(b,a+1,b+1);
            }
            int shadow=points.Count;
            Vector3 axis=new Vector3(-Sun.x,0,-Sun.z);
            Vector3 centre=p+axis*(h*.66f);
            var baseColor=Ground(p.x,p.z,p.y,Vector3.up);
            Shade(centre,.29f);
            for(int i=0;i<Sectors;i++)
            {
                Vector3 dir=Direction(i);
                Shade(centre+dir*radius+axis*(h*.66f*Vector3.Dot(axis.normalized,dir)),.85f);
                Triangle(shadow,shadow+1+(i+1)%Sectors,shadow+1+i);
            }

            Vector3 Direction(int i)
            {
                float theta=angle+i*(Mathf.PI*2/Sectors);
                return new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta));
            }
            void Shade(Vector3 q,float tint)
            {
                q.y=map.Surface(q.x,q.z)+.13f;
                Add(q,Tint(baseColor,tint),p.y,2);
            }
        }

        public void ClearRightsOfWay(RoadNetwork graph)
        {
            map.Grade(graph);
            ProjectBridges(graph);
            const int ground=RegionMap.Tile*RegionMap.Tile*6, tree=TreeIndices, stride=RegionMap.Tile+1;
            foreach(var tile in woodland)
            {
                V lo=new V(tile.X,tile.Z)*RegionMap.Pitch-new V(RegionMap.Half);
                V hi=lo+new V(RegionMap.Tile*RegionMap.Pitch);
                if(!graph.Affected(lo,hi,24)) continue;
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
                    data[j]=new Vector2(h,0);
                }
                Trees-=tile.Visible; tile.Visible=0;
                for(int i=0;i<tile.Trees.Length;i++)
                {
                    var p=tile.Trees[i];
                    if(Covered(p)) continue;
                    tile.Visible++;
                    for(int j=0;j<tree;j++) indices.Add(tile.Indices[ground+i*tree+j]);
                    float lift=map.Height(p.X,p.Y)-map.NaturalHeight(p.X,p.Y);
                    for(int j=0;j<TreeVertices;j++)
                    {
                        int index=stride*stride+i*TreeVertices+j;
                        var v=points[index];
                        v.y=j>=ShadowStart ? map.Surface(v.x,v.z)+.13f : v.y+lift;
                        points[index]=v;
                    }
                }
                Trees+=tile.Visible;
                tile.Mesh.SetVertices(points); tile.Mesh.SetUVs(0,data);
                tile.Mesh.SetTriangles(indices,0);
            }
        }

        // A two-metre shadow mask avoids coplanar decals on the water. It is
        // only uploaded on road edits and shares the terrain's fixed sun.
        Texture2D shade;
        byte[] shadowPixels;
        void ProjectBridges(RoadNetwork graph)
        {
            if(!graph.HasBridges)
            {
                material.SetTexture("_BridgeShade",Texture2D.blackTexture);
                return;
            }
            const int size=RegionMap.Limit;
            if(shade==null)
            {
                shadowPixels=new byte[size*size];
                shade=new Texture2D(size,size,TextureFormat.R8,false,true) { wrapMode=TextureWrapMode.Clamp };
            }
            else Array.Clear(shadowPixels,0,shadowPixels.Length);
            foreach(var path in graph.Paths)
            {
                float radius=path.Spec.Width*.25f;
                foreach(var span in path.Bridges)
                {
                    for(float s=span.Start;s<span.End;s+=2)
                    {
                        V p=path.At(s);
                        var deck=path.DeckAt(s);
                        float height=(deck.Height-map.Surface(p.X,p.Y))*deck.Weight+path.Level;
                        if(height<.2f) continue;
                        V centre=(p-new V(Sun.x,Sun.z)*(height/Sun.y))*.5f+new V((size-1)*.5f);
                        int reach=(int)radius+2;
                        int x0=Math.Max(0,(int)centre.X-reach),x1=Math.Min(size-1,(int)centre.X+reach);
                        int z0=Math.Max(0,(int)centre.Y-reach),z1=Math.Min(size-1,(int)centre.Y+reach);
                        for(int z=z0;z<=z1;z++)
                        for(int x=x0;x<=x1;x++)
                        {
                            float edge=radius-V.Distance(centre,new V(x,z));
                            byte value=(byte)(255*Mathf.Clamp01(.5f+edge*.6f)*Mathf.Clamp01(height*.5f));
                            int k=z*size+x;
                            if(shadowPixels[k]<value) shadowPixels[k]=value;
                        }
                    }
                }
            }
            shade.SetPixelData(shadowPixels,0);
            shade.Apply(false,false);
            material.SetTexture("_BridgeShade",shade);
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

        public void Animate(double seconds) => material.SetFloat(Phase,(float)(seconds % (Math.PI*20)));
        public void Select(Vector3 point) => material.SetVector("_Point", new Vector4(point.x,point.z,1,0));
        public void Deselect() => material.SetVector("_Point", Vector4.zero);
        public void Contours(bool on) => material.SetFloat("_Contours",on ? 1 : 0);

        public void Dispose()
        {
            UnityEngine.Object.Destroy(parent);
            foreach (var mesh in meshes) UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(shade);
            UnityEngine.Object.Destroy(detail);
            UnityEngine.Object.Destroy(Overview);
        }
    }
}
