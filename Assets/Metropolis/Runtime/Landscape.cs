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
        readonly List<(Mesh mesh,int[] triangles,V[] positions)> woodland = new List<(Mesh,int[],V[])>();
        readonly List<V> locations = new List<V>();
        readonly bool roads;
        readonly GameObject parent;
        readonly Material material;
        public Texture2D Overview { get; }
        public int Trees { get; private set; }

        public Landscape(Transform host, RegionMap region, bool editable=false)
        {
            map = region; roads = editable;
            var shader = Resources.Load<Shader>("Atlas/Coast");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Coast shader unavailable");
            parent = new GameObject("Jade Inlet");
            parent.transform.SetParent(host, false);
            material = new Material(shader);
            Overview = new Texture2D(192, 192, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            try
            {
                for (int j = 0; j < RegionMap.Cells; j += RegionMap.Tile)
                for (int i = 0; i < RegionMap.Cells; i += RegionMap.Tile)
                    MakeTile(i, j);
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
                float meadow = .5f + .32f * RegionMap.Noise(x/123, z/123) + .17f * RegionMap.Noise(x/38, z/38);
                Color ground = Color.Lerp(Rgb(0x62966d), Rgb(0xc6c676), meadow);
                float stone = Mathf.Max((h-112)/89, (1-n.y)*4.8f);
                ground = Color.Lerp(ground, Rgb(0xa89f89), stone);
                ground = Color.Lerp(Rgb(0xe6d39f), ground, Mathf.SmoothStep(0, 1, Mathf.Clamp01((h-1)/4)));
                ground = Tint(ground, .56f + .59f * Mathf.Max(0, Vector3.Dot(n, Sun)));
                if (i % 2 == 0 && j % 2 == 0 && u < side && v < side)
                    Overview.SetPixel(i/2, j/2, h <= 0 ? Color.Lerp(Rgb(0x25758a), Rgb(0x75c9be), 1+h/18) : ground);
                // The boundary lies below sea level. Extend only the outer water strip.
                if (i == 0 || i == RegionMap.Cells) x *= 5;
                if (j == 0 || j == RegionMap.Cells) z *= 5;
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
                if (y < 4 || y > 168) continue;
                float density = RegionMap.Noise(x/159, z/159) + .38f*RegionMap.Noise(x/38,z/38);
                if (density + y*.004f < .38f && Random01() > .035f) continue;
                if (roads) locations.Add(new V(x,z));
                Plant(new Vector3(x,y,z));
            }

            var mesh = new Mesh { name = $"Region {left} {bottom}", indexFormat = IndexFormat.UInt32 };
            meshes.Add(mesh);
            mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetUVs(0, data);
            mesh.SetTriangles(indices, 0);
            if (roads) woodland.Add((mesh,indices.ToArray(),locations.ToArray()));
            else mesh.UploadMeshData(true);
            var tile = new GameObject(mesh.name);
            tile.transform.SetParent(parent.transform, false);
            tile.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = tile.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void Plant(Vector3 p)
        {
            Trees++;
            float h = 7 + 13*Random01();
            bool pine = p.y > 64 || Random01() < .55f;
            float radius = h*(pine ? .21f : .31f);
            Color crown = Color.Lerp(Rgb(0x17493e), pine ? Rgb(0x53845c) : Rgb(0x98ac50), Random01());
            float angle = Random01()*6.283185f;
            int start = points.Count;
            Add(p + Vector3.up*h, Tint(crown, 1.35f), p.y, 1);
            Add(p - Vector3.up*2, Rgb(0x253c32), p.y, 1);
            for (int i = 0; i < 5; i++)
            {
                float theta = angle + i*1.256637f;
                var dir = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
                var basePoint = p + radius*dir;
                float lit = Vector3.Dot(Sun,dir);
                Add(basePoint + Vector3.up*(h*(pine ? .18f : .46f)), Tint(crown,.8f+.52f*lit),p.y,1);
                Vector3 shadow = basePoint - Sun*h*.46f + dir*radius*.28f;
                shadow.y = map.Surface(shadow.x,shadow.z)+.22f;
                Add(shadow,Rgb(0x5d774d),p.y,1);
                int a = start+2+i*2, b = start+2+(i+1)%5*2;
                Triangle(start,b,a); Triangle(start+1,a,b);
                if (i >= 2) Triangle(start+3, a+1, a-1);
            }
        }

        // The first indices are terrain. Each tree adds ten crown and three shadow triangles.
        public void ClearRightsOfWay(RoadNetwork graph)
        {
            Trees=0;
            const int ground=RegionMap.Tile*RegionMap.Tile*6, tree=39;
            foreach(var tile in woodland)
            {
                indices.Clear();
                for(int j=0;j<ground;j++) indices.Add(tile.triangles[j]);
                int offset=ground;
                foreach(V p in tile.positions)
                {
                    var path=graph.Nearest(p,19,out V near,out _,false);
                    if (path==null || V.Distance(p,near)>path.Spec.Width*.5f+3)
                    {
                        Trees++;
                        for(int k=0;k<tree;k++) indices.Add(tile.triangles[offset+k]);
                    }
                    offset+=tree;
                }
                tile.mesh.SetTriangles(indices,0,false);
            }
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
            UnityEngine.Object.Destroy(Overview);
        }
    }
}
