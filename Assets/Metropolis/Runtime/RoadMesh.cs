using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Metropolis.Foundation
{
    internal sealed class RoadMesh : IDisposable
    {
        readonly Mesh mesh;
        readonly Material material;
        readonly GameObject root;
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector3> surface=new List<Vector3>();
        readonly bool preview,traffic;
        readonly List<Color32> colors=new List<Color32>();
        public readonly RoadGeometry Shape;

        public RoadMesh(Transform host, RegionMap map, bool preview, bool traffic=false)
        {
            var shader=Resources.Load<Shader>("Atlas/Road");
            if(!shader || !shader.isSupported) throw new InvalidOperationException("Road shader unavailable");
            this.preview=preview;
            this.traffic=traffic;
            Shape=new RoadGeometry(map);
            material=new Material(shader) { renderQueue=traffic?3002:preview?3001:3000 };
            root=new GameObject(traffic?"Traffic":preview?"Road preview":"Road network");
            root.transform.SetParent(host,false);
            mesh=new Mesh { name=root.name, indexFormat=IndexFormat.UInt32 };
            if(preview || traffic) mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        public void Clear() { Shape.Clear(); mesh.Clear(); }
        // Keep the geometry's surface identifiers independent of the display palette.
        static int SurfaceColor(int rgb) => rgb switch
        {
            0x555e63 => 0x4f575c,
            0xc9c8bb => 0xbdbaae,
            0xabb0ad => 0x9ea3a0,
            0xf5cd80 => 0xedc36a,
            0x80a361 => 0x6f9455,
            0xc6cecd => 0xb8bcb8,
            _ => rgb
        };

        public void Upload()
        {
            vertices.Clear(); colors.Clear(); surface.Clear();
            foreach(var v in Shape.Vertices)
            {
                vertices.Add(new Vector3(v.Point.X,v.Y,v.Point.Y));
                int finish=preview ? 0 : traffic ? (v.Alpha==255 ? 7 : 0) : v.Finish;
                surface.Add(new Vector3(finish,v.LeafDirection.X,v.LeafDirection.Y));
                int rgb=preview || traffic || v.Foliage ? v.Rgb : SurfaceColor(v.Rgb);
                colors.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,v.Alpha));
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,surface);
            mesh.SetTriangles(Shape.Indices,0);
        }

        public void CastShadows(SunShadows shadows)
        {
            foreach(var crown in Shape.Canopies) shadows.Add(crown);
            shadows.FinishTrees(mesh);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
        }
    }
}
