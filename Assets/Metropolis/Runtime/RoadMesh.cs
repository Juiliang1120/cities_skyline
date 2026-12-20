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
        readonly List<Color32> colors=new List<Color32>();
        public readonly RoadGeometry Shape;

        public RoadMesh(Transform host, RegionMap map, bool preview, bool traffic=false)
        {
            var shader=Resources.Load<Shader>("Atlas/Road");
            if(!shader || !shader.isSupported) throw new InvalidOperationException("Road shader unavailable");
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
        public void Upload()
        {
            vertices.Clear(); colors.Clear();
            foreach(var v in Shape.Vertices)
            {
                vertices.Add(new Vector3(v.Point.X,v.Y,v.Point.Y));
                colors.Add(new Color32((byte)(v.Rgb>>16),(byte)(v.Rgb>>8),(byte)v.Rgb,v.Alpha));
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetColors(colors);
            mesh.SetTriangles(Shape.Indices,0);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(material);
        }
    }
}
