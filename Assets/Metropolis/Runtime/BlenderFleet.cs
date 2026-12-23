using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Metropolis.Foundation
{
    // Static local-space meshes. Group near vehicles by paint and brake state.
    internal sealed class BlenderFleet : IDisposable
    {
        readonly Mesh[] bodies=new Mesh[4];
        readonly Material material;
        readonly Matrix4x4[][] instances=new Matrix4x4[VehicleModels.Count*2][];
        readonly RenderParams[] draws=new RenderParams[VehicleModels.Count*2];
        readonly int[] counts=new int[VehicleModels.Count*2];
        readonly bool instanced=SystemInfo.supportsInstancing;

        public BlenderFleet()
        {
            var template=Resources.Load<Material>("Atlas/FleetPaint");
            var asset=Resources.Load<TextAsset>("Atlas/Fleet");
            if(!asset || !template || !template.shader.isSupported) throw new InvalidOperationException("Fleet resources unavailable");
            material=new Material(template) { enableInstancing=instanced };
            try
            {
                using var input=new BinaryReader(new MemoryStream(asset.bytes,false));
                if(input.ReadUInt32()!=0x31544c46) throw new InvalidDataException("Expected FLT1");
                for(int i=0;i<bodies.Length;i++) bodies[i]=ReadBody(input);
                if(input.BaseStream.Position!=input.BaseStream.Length) throw new InvalidDataException("Unexpected fleet data");
                for(int i=0;i<draws.Length;i++)
                {
                    int rgb=VehicleModels.Paint(i/2);
                    var props=new MaterialPropertyBlock();
                    props.SetVector("_Paint",new Vector4((rgb>>16)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,i%2));
                    draws[i]=new RenderParams(material) { matProps=props, shadowCastingMode=ShadowCastingMode.Off,
                        lightProbeUsage=LightProbeUsage.Off };
                    instances[i]=new Matrix4x4[TrafficSimulation.Capacity];
                }
            }
            catch { Dispose(); throw; }
        }

        static Mesh ReadBody(BinaryReader input)
        {
            int n=input.ReadInt32(), size=input.ReadInt32();
            if(n<3 || n>65535 || size<3 || size%3!=0 || size>300000) throw new InvalidDataException("Invalid body size");
            var positions=new Vector3[n];
            var normals=new Vector3[n];
            var colors=new Color32[n];
            var indices=new int[size];
            for(int i=0;i<n;i++)
            {
                positions[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                normals[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                colors[i]=new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),input.ReadByte());
            }
            for(int i=0;i<size;i++)
            {
                indices[i]=input.ReadUInt16();
                if(indices[i]>=n) throw new InvalidDataException("Invalid fleet index");
            }
            var mesh=new Mesh { name="Fleet body", vertices=positions, normals=normals, colors32=colors, triangles=indices };
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Clear() => Array.Clear(counts,0,counts.Length);

        public void Add(int id,in VehiclePose pose,float ground,float slope)
        {
            int group=(id%VehicleModels.Count)*2+(pose.Speed<.5f?1:0);
            var p=new Vector3(pose.Position.X,ground+pose.Level+.31f,pose.Position.Y);
            var f=new Vector3(pose.Forward.X,slope,pose.Forward.Y);
            instances[group][counts[group]++]=Matrix4x4.TRS(p,Quaternion.LookRotation(f),Vector3.one);
        }

        public void Submit()
        {
            for(int i=0;i<counts.Length;i++)
            {
                if(counts[i]==0) continue;
                var mesh=bodies[VehicleModels.Style(i/2)];
                if(instanced) Graphics.RenderMeshInstanced(draws[i],mesh,0,instances[i],counts[i]);
                else for(int j=0;j<counts[i];j++) Graphics.RenderMesh(draws[i],mesh,0,instances[i][j]);
            }
        }

        public void Dispose()
        {
            foreach(var mesh in bodies) if(mesh) Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
