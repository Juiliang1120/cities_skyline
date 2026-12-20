using System;
using UnityEngine;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // One dynamic mesh, one material, no per-vehicle Unity objects.
    internal sealed class TrafficMesh : IDisposable
    {
        static readonly int[] Paint={0xfff2d5,0x61bad9,0xee955f,0xe8dbc4,0x9dcaaf,0xd75b4d,0xebc269};
        readonly RegionMap map;
        readonly RoadMesh batch;
        readonly RoadGeometry shape;

        public TrafficMesh(Transform host,RegionMap region)
        {
            map=region;
            batch=new RoadMesh(host,map,false,true);
            shape=batch.Shape;
        }

        public void Draw(TrafficSimulation simulation,float alpha)
        {
            if(simulation.Count==0 && shape.Vertices.Count==0) return;
            shape.Clear();
            for(int i=0;i<TrafficSimulation.Capacity;i++)
                if(simulation.TryPose(i,alpha,out var pose)) Vehicle(pose,Paint[i%Paint.Length]);
            batch.Upload();
        }

        void Vehicle(VehiclePose pose,int paint)
        {
            V p=pose.Position,f=pose.Forward,r=new V(f.Y,-f.X);
            float Ground(V v) => map.Surface(v.X,v.Y);
            float baseY=Ground(p)+pose.Level+.46f;
            float slope=(Ground(p+f*2)-Ground(p-f*2))*.25f;
            int body=Shade(paint,75), glass=0x304b5a;
            // Rings are ordered left rear, right rear, right front, left front.
            int shadow=Ring(1.02f,-2.3f,2.06f,0,0x273239);
            Quad(shadow,shadow+1,shadow+2,shadow+3);
            int sill=Ring(.88f,-2.1f,2.1f,.19f,body);
            int deck=Ring(.91f,-2.04f,2.04f,.83f,paint);
            Join(sill,deck);
            Quad(deck,deck+1,deck+2,deck+3);
            int glassBase=Ring(.84f,-1.69f,1.24f,.85f,glass);
            int roof=Ring(.72f,-1.10f,.59f,1.43f,0x577582);
            Join(glassBase,roof);
            int top=Ring(.73f,-1.11f,.60f,1.44f,paint);
            Quad(top,top+1,top+2,top+3);
            Lights(-2.09f,pose.Speed<.5f?0xff3829:0x9d3433);
            Lights(2.09f,0xfff4c5);

            void Vertex(float x,float z,float h,int color) =>
                shape.Vertices.Add(new RoadGeometry.Vertex(p+r*x+f*z,baseY+z*slope+h,color,255));
            int Ring(float w,float rear,float front,float h,int rgb)
            {
                int i=shape.Vertices.Count;
                Vertex(-w,rear,h,rgb); Vertex(w,rear,h,rgb);
                Vertex(w,front,h,rgb); Vertex(-w,front,h,rgb);
                return i;
            }
            void Join(int low,int high)
            {
                for(int j=0;j<4;j++)
                {
                    int k=(j+1)%4;
                    Quad(low+j,low+k,high+k,high+j);
                }
            }
            void Lights(float z,int rgb)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    int i=shape.Vertices.Count;
                    Vertex(.42f*side,z,.54f,rgb); Vertex(.83f*side,z,.54f,rgb);
                    Vertex(.83f*side,z,.86f,rgb); Vertex(.42f*side,z,.86f,rgb);
                    Quad(i,i+1,i+2,i+3);
                }
            }
        }

        static int Shade(int rgb,int percent) =>
            (((rgb>>16)*percent/100)<<16) | ((((rgb>>8)&255)*percent/100)<<8) | ((rgb&255)*percent/100);

        void Quad(int a,int b,int c,int d)
        {
            var list=shape.Indices;
            list.Add(a); list.Add(b); list.Add(c); list.Add(a); list.Add(c); list.Add(d);
        }

        public void Dispose() => batch.Dispose();
    }
}
