using System;
using System.Collections.Generic;
using V=System.Numerics.Vector2;
using P=System.Numerics.Vector3;

namespace Metropolis.Foundation
{
    // Local metres, +Z forward, +X right. The traffic solver reserves 4.2 m per body.
    public static class VehicleModels
    {
        enum Body { Sedan, Hatch, Crossover, Taxi }
        static readonly (Body Style,int Paint)[] Fleet = {
            (Body.Sedan,0xe9e9e0), (Body.Crossover,0x547f97), (Body.Hatch,0xe46248),
            (Body.Taxi,0xffbd24), (Body.Sedan,0x607283), (Body.Hatch,0x89c7be),
            (Body.Crossover,0xe1e0d6), (Body.Sedan,0xa53743), (Body.Crossover,0x537b71)
        };
        public static int Count => Fleet.Length;
        public static int Style(int id) => (int)Fleet[id%Count].Style;
        public static int Paint(int id) => Fleet[id%Count].Paint;
        const int Tail=0xc92b36;
        static readonly Model[] near=Build(true), far=Build(false);

        static Model[] Build(bool detailed)
        {
            var models=new Model[Count];
            for(int i=0;i<Count;i++) models[i]=new Model(Fleet[i].Style,Fleet[i].Paint,detailed);
            return models;
        }

        public static void Append(RoadGeometry batch,int id,bool detailed,in VehiclePose car,float ground,float slope,bool shadowOnly=false)
        {
            var model=(detailed?near:far)[id%Count];
            int start=batch.Vertices.Count;
            V f=car.Forward, r=new V(f.Y,-f.X);
            // Road surface lift is .28 m. Keep a small clearance on sampled slopes.
            float y=ground+car.Level+.31f;
            // The first quad is the contact shadow, shared with the Blender close-up.
            int count=shadowOnly?4:model.Vertices.Length;
            for(int i=0;i<count;i++)
            {
                var v=model.Vertices[i];
                V pos=car.Position+r*v.Point.X+f*v.Point.Y;
                int color=v.Rgb==Tail && car.Speed<.5f ? 0xff4537 : v.Rgb;
                batch.Vertices.Add(new RoadGeometry.Vertex(pos,y+v.Y+v.Point.Y*slope,color,v.Alpha));
            }
            int size=shadowOnly?6:model.Indices.Length;
            for(int i=0;i<size;i++) batch.Indices.Add(start+model.Indices[i]);
        }

        // Bake bevels, window trim and face lighting once, outside the rendering loop.
        sealed class Model
        {
            public readonly RoadGeometry.Vertex[] Vertices;
            public readonly int[] Indices;
            readonly List<RoadGeometry.Vertex> points=new List<RoadGeometry.Vertex>();
            readonly List<int> faces=new List<int>();
            const int Trim=0x222d36, Tyre=0x192128, Alloy=0xc5d0d1, Glass=0x233d50;
            readonly bool detailed;
            readonly float width,length,belt;
            readonly int paint;
            readonly bool suv,hatch,taxi;

            public Model(Body style,int color,bool close)
            {
                detailed=close; paint=color;
                suv=style==Body.Crossover; hatch=style==Body.Hatch; taxi=style==Body.Taxi;
                width=suv?.92f:hatch?.838f:.89f;
                length=hatch?1.87f:2.1f;
                belt=suv?1.09f:hatch?.99f:.94f;
                float roof=suv?1.72f:hatch?1.52f:1.43f;
                float w=width,l=length;
                int shade=Shade(color,78);
                Quad(new P(-w-.065f,0,-l),new P(w+.065f,0,-l),new P(w+.065f,0,l),new P(-w-.065f,0,l),0x182830,160);

                // Continuous shoulder and chamfered front and rear corners.
                var low=Ring(w-.05f,-l+.06f,l-.06f,.18f,.16f);
                var waist=Ring(w,-l,l,belt-.22f,.16f);
                var deck=Ring(w-.047f,-l+.11f,l-.16f,belt,.16f);
                if(close)
                {
                    var bumper=Ring(w,-l,l,.34f,.16f);
                    Join(low,bumper,Trim,52);
                    Join(bumper,waist,shade,92);
                }
                else Join(low,waist,shade,85);
                Join(waist,deck,color,99);
                Cap(deck,color);
                Cabin(roof);
                Fascia(1);
                Fascia(-1);
                if(close)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        float axle=l*.63f;
                        Wheel(side,-axle); Wheel(side,axle);
                        Box(side*(w+.048f),belt+.035f,.80f,.108f,.065f,.092f,Trim);
                        Box(side*(w+.053f),belt+.075f,.81f,.108f,.042f,.088f,color);
                        for(int door=0;door<2;door++)
                            Box(side*(w-.003f),belt-.171f,.03f-door*.99f,.012f,.018f,.082f,Alloy);
                        float seam=suv?-.11f:hatch?-.03f:-.08f;
                        float edge=side*(w+.003f);
                        Quad(new P(edge,.345f,seam),new P(edge,.345f,seam+.014f),
                            new P(edge,belt-.22f,seam+.014f),new P(edge,belt-.22f,seam),Shade(color,49));
                        if(suv) Box(side*.56f,roof+.03f,-.36f,.036f,.035f,.83f,Trim);
                    }
                }
                if(taxi)
                {
                    Box(0,roof+.073f,.12f,.34f,.08f,.124f,0xfff3ca);
                    if(close)
                    {
                        for(int i=-1;i<=1;i++) Box(i*.125f,roof+.08f,.246f,.042f,.037f,.005f,Trim);
                        for(int s=-1;s<=1;s+=2)
                            for(int i=0;i<10;i++)
                            {
                                float x=s*(w+.007f),y=.524f+(i%2)*.093f,z=.548f-i*.096f;
                                Quad(new P(x,y,z),new P(x,y,z-.094f),new P(x,y+.09f,z-.094f),new P(x,y+.09f,z),Trim);
                            }
                    }
                }
                Vertices=points.ToArray(); Indices=faces.ToArray();
                points=null; faces=null; lookup=null;
            }

            void Cabin(float roof)
            {
                float back=suv?-1.87f:hatch?-1.68f:-1.53f;
                float front=suv?1.22f:hatch?1.10f:1.18f;
                float end=suv?-1.57f:hatch?-1.33f:-.89f;
                float nose=suv?.57f:hatch?.44f:.43f;
                int top=hatch?Trim:paint;
                var lower=Ring(width-.06f,back,front,belt,.13f);
                var upper=Ring(width-.20f,end,nose,roof-.052f,.105f);
                var crown=Ring(width-.251f,end+.051f,nose-.05f,roof,.098f);
                for(int i=0;i<8;i++)
                {
                    int j=(i+1)%8;
                    bool pane=i==0 || i==4 || i==2 || i==6;
                    int tint=i==4 ? 0x527990 : i==0 ? 0x38576a : Glass;
                    Quad(lower[i],lower[j],upper[j],upper[i],pane?tint:Shade(paint,85));
                    if(!detailed || !pane) continue;
                    // A soft sky reflection across each window, with vertical door posts.
                    P lift=i==4?P.UnitZ:i==0?-P.UnitZ:i==2?P.UnitX:-P.UnitX;
                    P a=lower[i]+lift*.008f,b=lower[j]+lift*.008f;
                    P c=upper[j]+lift*.008f,d=upper[i]+lift*.008f;
                    Quad(P.Lerp(a,d,.49f),P.Lerp(b,c,.68f),c,d,i==4?0x7fa6b7:i==0?0x496c80:0x345568);
                    if(i==2 || i==6)
                    {
                        void Post(float t,float size,int color)
                        {
                            P x=P.Lerp(a,b,t)+lift*.008f,y=P.Lerp(d,c,t)+lift*.008f;
                            P dz=P.UnitZ*size;
                            Quad(x-dz,x+dz,y+dz,y-dz,color);
                        }
                        Post(i==2?.57f:.43f,.054f,Trim);
                        if(suv || hatch) Post(i==2?.21f:.79f,.039f,Trim);
                        Quad(a,b,P.Lerp(b,c,.053f),P.Lerp(a,d,.053f),Trim);
                    }
                }
                if(detailed) { Join(upper,crown,top,95); Cap(crown,top); }
                else Cap(upper,top);
                if(suv) Box(0,roof+.008f,-.31f,.467f,.009f,.655f,0x324653);
                if(hatch || suv) Box(0,roof-.028f,end-.008f,width-.22f,.034f,.092f,top);
            }

            void Fascia(int dir)
            {
                bool front=dir>0;
                float z=dir*length, h=belt-.22f;
                float setback=front?.16f:.11f;
                int lamp=front?0xfff6cf:Tail;
                // Lamps wrap onto the sloped hood or boot so they read from above.
                P Face(float x,float y)=>new P(x,y,z+dir*.008f);
                P Upper(float x,float t)=>new P(x,h+.22f*t+.008f,z-dir*(t*setback-.009f));
                for(int s=-1;s<=1;s+=2)
                {
                    float a=s*(width-.48f), b=s*(width-.17f);
                    if(detailed)
                        Quad(Face(a-.032f*s,h-.107f),Face(b+.012f*s,h-.142f),
                            Face(b+.012f*s,h+.01f),Face(a-.032f*s,h+.01f),Trim);
                    P lift=P.UnitZ*dir*.006f;
                    Quad(Face(a,h-.062f)+lift,Face(b,h-.086f)+lift,Face(b,h+.01f)+lift,Face(a,h+.01f)+lift,lamp);
                    Quad(Upper(a,0),Upper(b,0),Upper(b-.023f*s,.71f),Upper(a+.064f*s,.32f),lamp);
                    if(detailed)
                        Quad(Face(b,h-.108f),new P(s*width,h-.068f,z-dir*.149f),
                            new P(s*width,h,z-dir*.149f),Face(b,h+.01f),lamp);
                }
                if(!detailed) return;
                void Panel(float a,float b,float y,float height,int color,float depth)
                {
                    P offset=P.UnitZ*dir*depth;
                    Quad(Face(-a,y)+offset,Face(a,y)+offset,Face(b,y+height)+offset,Face(-b,y+height)+offset,color);
                }
                if(front)
                {
                    Panel(.62f,.53f,.37f,.151f,Trim,0);
                    Panel(suv?.41f:.30f,width-.459f,h-(suv?.191f:.123f),suv?.195f:.126f,Trim,.004f);
                    Panel(.358f,.364f,h-.037f,.015f,Alloy,.009f);
                    if(suv)
                        for(int i=-3;i<=3;i++)
                            Box(i*.09f,h-.109f,z+.018f,.01f,.054f,.008f,0x829199);
                    Panel(.053f,.053f,h-.086f,.054f,Alloy,.012f);
                }
                Panel(.18f,.18f,.435f,.092f,0xf4f2e1,.012f);
            }

            void Wheel(int side,float z)
            {
                float radius=suv?.353f:.306f;
                const int n=12;
                P At(int i,float r,float x)
                {
                    float angle=(i%n)*(MathF.PI*2/n);
                    return new P(side*(width+x),radius+MathF.Sin(angle)*r,z+MathF.Cos(angle)*r);
                }
                for(int i=0;i<n;i++)
                {
                    int j=i+1;
                    if(i<n/2)
                        Quad(At(i,radius,.019f),At(j,radius,.019f),At(j,radius+.032f,.019f),At(i,radius+.032f,.019f),Trim);
                    Quad(At(i,radius,-.167f),At(i,radius,.032f),At(j,radius,.032f),At(j,radius,-.167f),Tyre);
                    Quad(At(i,radius,.032f),At(i,radius*.62f,.038f),At(j,radius*.62f,.038f),At(j,radius,.032f),0x242a32);
                    Quad(At(i,radius*.62f,.038f),At(j,radius*.62f,.038f),At(j,radius*.53f,.041f),At(i,radius*.53f,.041f),Alloy);
                    Triangle(At(i,radius*.53f,.041f),At(j,radius*.53f,.041f),At(0,0,.048f),i%2==0?Alloy:Trim);
                }
            }

            static P[] Ring(float w,float rear,float front,float y,float cut) => new[]{
                new P(-w+cut,y,rear), new P(w-cut,y,rear), new P(w,y,rear+cut), new P(w,y,front-cut),
                new P(w-cut,y,front), new P(-w+cut,y,front), new P(-w,y,front-cut), new P(-w,y,rear+cut)
            };
            void Join(P[] a,P[] b,int rgb,int light)
            {
                for(int i=0;i<8;i++)
                {
                    int j=(i+1)%8;
                    int k=i==0 ? -12 : i==4 ? 0 : i%2==1 ? -4 : -9;
                    Quad(a[i],a[j],b[j],b[i],Shade(rgb,light+k));
                }
            }
            void Cap(P[] p,int color)
            {
                Quad(p[0],p[1],p[2],p[7],color);
                Quad(p[7],p[2],p[3],p[6],color);
                Quad(p[6],p[3],p[4],p[5],color);
            }
            void Box(float x,float h,float z,float w,float y,float d,int rgb)
            {
                var a=new P(x-w,h-y,z-d); var b=new P(x+w,h-y,z-d);
                var c=new P(x+w,h-y,z+d); var e=new P(x-w,h-y,z+d);
                var up=new P(0,2*y,0);
                int dark=Shade(rgb,72);
                Quad(a,b,b+up,a+up,dark); Quad(b,c,c+up,b+up,Shade(rgb,83));
                Quad(c,e,e+up,c+up,dark); Quad(e,a,a+up,e+up,Shade(rgb,83));
                Quad(a+up,b+up,c+up,e+up,rgb);
            }
            static int Shade(int rgb,int percent) =>
                (((rgb>>16)*percent/100)<<16) | ((((rgb>>8)&255)*percent/100)<<8) | ((rgb&255)*percent/100);

            // Only the cached template builder needs a lookup. Shared vertices reduce uploads.
            readonly Dictionary<(P,int,byte),int> lookup=new Dictionary<(P,int,byte),int>();
            int Index(P p,int rgb,byte alpha=255)
            {
                if(lookup.TryGetValue((p,rgb,alpha),out int i)) return i;
                i=points.Count;
                points.Add(new RoadGeometry.Vertex(new V(p.X,p.Z),p.Y,rgb,alpha));
                lookup.Add((p,rgb,alpha),i);
                return i;
            }
            void Triangle(P a,P b,P c,int rgb)
            {
                faces.Add(Index(a,rgb)); faces.Add(Index(b,rgb)); faces.Add(Index(c,rgb));
            }
            void Quad(P a,P b,P c,P d,int rgb,byte alpha=255)
            {
                int i=Index(a,rgb,alpha),k=Index(c,rgb,alpha);
                faces.Add(i); faces.Add(Index(b,rgb,alpha)); faces.Add(k);
                faces.Add(i); faces.Add(k); faces.Add(Index(d,rgb,alpha));
            }
        }
    }
}
