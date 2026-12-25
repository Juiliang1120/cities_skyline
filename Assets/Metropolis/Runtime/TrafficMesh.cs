using System;
using UnityEngine;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Batched distant models and contact shadows, instanced Blender close-ups.
    internal sealed class TrafficMesh : IDisposable
    {
        readonly RegionMap map;
        readonly BlenderFleet fleet=new BlenderFleet();
        readonly bool[] near=new bool[TrafficSimulation.Capacity];
        readonly RoadMesh batch;
        readonly RoadGeometry shape;
        readonly bool[] detailed=new bool[TrafficSimulation.Capacity];

        public TrafficMesh(Transform host,RegionMap region)
        {
            map=region;
            batch=new RoadMesh(host,map,false,true);
            shape=batch.Shape;
        }

        public void Draw(TrafficSimulation simulation,float alpha,Vector3 eye)
        {
            fleet.Clear();
            if(simulation.Count==0 && shape.Vertices.Count==0) return;
            shape.Clear();
            V camera=new V(eye.x,eye.z);
            for(int i=0;i<TrafficSimulation.Capacity;i++)
            {
                if(!simulation.TryPose(i,alpha,out var pose)) continue;
                V p=pose.Position,front=p+pose.Forward*2,rear=p-pose.Forward*2;
                float ground=pose.Deck.Surface(map.Surface(p.X,p.Y));
                float slope=(pose.Front.Surface(map.Surface(front.X,front.Y))-
                    pose.Rear.Surface(map.Surface(rear.X,rear.Y)))*.25f;
                // Hysteresis avoids flicker while panning around the detail threshold.
                float dy=eye.y-ground-pose.Level;
                float range=detailed[i]?170:145;
                float distance=V.DistanceSquared(p,camera)+dy*dy;
                detailed[i]=distance<range*range;
                float close=near[i]?105:90;
                near[i]=distance<close*close;
                if(near[i]) fleet.Add(i,pose,ground,slope);
                VehicleModels.Append(shape,i,detailed[i],pose,ground,slope,near[i]);
            }
            batch.Upload();
        }

        public void Submit() => fleet.Submit();

        public void Dispose() { fleet.Dispose(); batch.Dispose(); }
    }
}
