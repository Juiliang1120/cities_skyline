using System;
using UnityEngine;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // One dynamic mesh, one material, no per-vehicle Unity objects.
    internal sealed class TrafficMesh : IDisposable
    {
        readonly RegionMap map;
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
            if(simulation.Count==0 && shape.Vertices.Count==0) return;
            shape.Clear();
            V camera=new V(eye.x,eye.z);
            for(int i=0;i<TrafficSimulation.Capacity;i++)
            {
                if(!simulation.TryPose(i,alpha,out var pose)) continue;
                V p=pose.Position,front=p+pose.Forward*2,rear=p-pose.Forward*2;
                float ground=map.Surface(p.X,p.Y);
                float slope=(map.Surface(front.X,front.Y)-map.Surface(rear.X,rear.Y))*.25f;
                // Hysteresis avoids flicker while panning around the detail threshold.
                float dy=eye.y-ground-pose.Level;
                float range=detailed[i]?170:145;
                detailed[i]=V.DistanceSquared(p,camera)+dy*dy<range*range;
                VehicleModels.Append(shape,i,detailed[i],pose,ground,slope);
            }
            batch.Upload();
        }

        public void Dispose() => batch.Dispose();
    }
}
