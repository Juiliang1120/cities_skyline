using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Project small, batched silhouettes in map space. Terrain and asphalt
    // sample the same mask, so a shadow cannot float above a graded slope.
    // The bridge mask is separate: a deck must not shade itself.
    internal sealed class SunShadows : IDisposable
    {
        readonly List<Vector3> centres=new List<Vector3>(), corners=new List<Vector3>();
        readonly List<int> triangles=new List<int>();
        readonly Dictionary<Mesh,Mesh> trees=new Dictionary<Mesh,Mesh>();
        readonly Mesh spans;
        readonly Material projector;
        readonly RenderTexture foliage,bridges;
        readonly CommandBuffer commands;
        static readonly int Sun=Shader.PropertyToID("_AtlasSun");
        static readonly int Twilight=Shader.PropertyToID("_AtlasTwilight");
        static readonly int Detail=Shader.PropertyToID("_AtlasDetail");
        static readonly int Shade=Shader.PropertyToID("_AtlasShade");
        bool dirty=true, dark;
        double last=double.NegativeInfinity;

        public SunShadows(Texture2D detail)
        {
            var shader=Resources.Load<Shader>("Atlas/CanopyShadow");
            if(!shader || !shader.isSupported) throw new InvalidOperationException("Canopy projector unavailable");
            projector=new Material(shader);
            commands=new CommandBuffer { name="Metropolis tree and bridge masks" };
            foliage=Target(RegionMap.Half*2);
            bridges=Target(RegionMap.Half);
            spans=Proxy();
            Shader.SetGlobalTexture(Detail,detail);
            Shader.SetGlobalTexture(Shade,foliage);
        }

        static RenderTexture Target(int size) =>
            new RenderTexture(size,size,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear)
                { wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
        static Mesh Proxy() => new Mesh { name="Solar projection", indexFormat=IndexFormat.UInt32 };
        public RenderTexture BridgeMask => bridges;

        public void Add(RoadGeometry.Canopy crown) =>
            Quad(crown.Point,crown.Height,crown.Radius);

        void Quad(V p,float h,float radius)
        {
            int k=centres.Count;
            for(int i=0;i<4;i++)
            {
                centres.Add(new Vector3(p.X,h,p.Y));
                corners.Add(new Vector3(i<2 ? -1 : 1,i==1 || i==2 ? 1 : -1,radius));
            }
            triangles.Add(k); triangles.Add(k+1); triangles.Add(k+2);
            triangles.Add(k); triangles.Add(k+2); triangles.Add(k+3);
        }

        public void FinishTrees(Mesh owner)
        {
            if(!trees.TryGetValue(owner,out var proxy))
            {
                if(centres.Count==0) return;
                trees.Add(owner,proxy=Proxy());
            }
            Upload(proxy);
        }

        public void ProjectBridges(RegionMap map,RoadNetwork graph)
        {
            var paths=graph.Paths;
            for(int i=0;i<paths.Count;i++)
            {
                var path=paths[i];
                var bridges=path.Bridges;
                for(int j=0;j<bridges.Count;j++)
                {
                    var span=bridges[j];
                    for(float s=span.Start;s<span.End;s+=2)
                    {
                        V p=path.At(s);
                        var deck=path.DeckAt(s);
                        float height=(deck.Height-map.Surface(p.X,p.Y))*deck.Weight+path.Level;
                        if(height>.2f) Quad(p,height,-path.Spec.Width*.5f);
                    }
                }
            }
            Upload(spans);
        }

        void Upload(Mesh mesh)
        {
            mesh.Clear();
            if(centres.Count>0)
            {
                mesh.SetVertices(centres); mesh.SetUVs(0,corners); mesh.SetTriangles(triangles,0);
                centres.Clear(); corners.Clear(); triangles.Clear();
            }
            dirty=true;
        }

        public void Animate(double seconds,Daylight light)
        {
            var d=light.Direction;
            Shader.SetGlobalVector(Sun,new Vector4(d.X,d.Y,d.Z,light.Strength));
            var sky=light.Horizon;
            Shader.SetGlobalVector(Twilight,new Vector4(sky.X,sky.Y,sky.Z,light.Glow));
            // Half a game minute moves an average crown a few centimetres.
            bool night=light.Strength==0;
            if(!dirty && night==dark && (night || (seconds>=last && seconds-last<.5)) &&
               foliage.IsCreated() && bridges.IsCreated()) return;
            dark=night;
            last=seconds;
            dirty=false;
            commands.Clear();
            ClearTarget(foliage);
            if(!night)
                foreach(var mesh in trees.Values) Draw(mesh);
            ClearTarget(bridges);
            if(!night) Draw(spans);
            Graphics.ExecuteCommandBuffer(commands);
        }

        void ClearTarget(RenderTexture target)
        {
            if(!target.IsCreated()) target.Create();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(false,true,Color.black);
        }

        void Draw(Mesh mesh)
        {
            if(mesh.vertexCount>0) commands.DrawMesh(mesh,Matrix4x4.identity,projector,0,0);
        }

        public void Dispose()
        {
            Shader.SetGlobalTexture(Shade,Texture2D.blackTexture);
            Shader.SetGlobalTexture(Detail,Texture2D.grayTexture);
            commands.Release();
            foreach(var mesh in trees.Values) UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(spans);
            UnityEngine.Object.Destroy(projector);
            UnityEngine.Object.Destroy(foliage);
            UnityEngine.Object.Destroy(bridges);
        }
    }
}
