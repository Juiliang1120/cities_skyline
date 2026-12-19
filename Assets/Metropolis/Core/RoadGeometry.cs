using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Geometry in map coordinates; shared by the committed and transient mesh.
    public sealed class RoadGeometry
    {
        public readonly struct Vertex
        {
            public readonly V Point;
            public readonly float Y;
            public readonly int Rgb;
            public readonly byte Alpha;
            public Vertex(V point,float y,int rgb,byte alpha)
            { Point=point; Y=y; Rgb=rgb; Alpha=alpha; }
        }
        public readonly List<Vertex> Vertices = new List<Vertex>();
        public readonly List<int> Indices = new List<int>();
        readonly RegionMap map;
        const int Asphalt=0x555e63, Stripe=0xf5f2df, Sky=0xc3f4ff;
        public RoadGeometry(RegionMap terrain) => map=terrain;
        public void Clear() { Vertices.Clear(); Indices.Clear(); }
        static V Normal(V d) => new V(-d.Y,d.X);
        void Add(V p,float lift,int color,byte opacity=255) =>
            Vertices.Add(new Vertex(p,map.Surface(p.X,p.Y)+.28f+lift,color,opacity));

        void Face(int a,int b,int c) { Indices.Add(a); Indices.Add(b); Indices.Add(c); }
        void Quad(V a,V b,V c,V d,float lift,int rgb,byte alpha=255)
        {
            int start=Vertices.Count;
            Add(a,lift,rgb,alpha); Add(b,lift,rgb,alpha); Add(c,lift,rgb,alpha); Add(d,lift,rgb,alpha);
            Face(start,start+1,start+2); Face(start,start+2,start+3);
        }

        public void Guide(V a,V b,float level,int color=Sky,float width=.35f)
        {
            float len=V.Distance(a,b);
            if (len<.01f) return;
            V side=Normal((b-a)/len)*(width*.5f);
            int n=(int)Math.Ceiling(len/3);
            V p=a;
            for(int i=1;i<=n;i++)
            {
                V q=V.Lerp(a,b,i/(float)n);
                Quad(p-side,p+side,q+side,q-side,level+.54f,color,192); p=q;
            }
        }

        static V Unit(float angle) => new V(MathF.Cos(angle),MathF.Sin(angle));
        public void Ring(V p,float level,float radius,int color)
        {
            V u=V.UnitX;
            for (int i=1;i<=32;i++)
            {
                V v=Unit(i*MathF.PI/16);
                Quad(p+u*radius,p+u*radius*.8f,p+v*radius*.8f,p+v*radius,level+.6f,color,224);
                u=v;
            }
        }

        // Sample across as well as along each road to follow the triangular terrain.
        void Strip(RoadPath path,float start,float end,float left,float right,int rgb,float lift,byte alpha=255)
        {
            int across=Math.Max(1,(int)Math.Ceiling((right-left)/2));
            int along=(int)Math.Ceiling((end-start)/2);
            if (along<=0) return;
            for (int i=0;i<=along;i++)
            {
                float d=start+(end-start)*i/along;
                V p=path.At(d), normal=Normal(path.Tangent(d));
                for(int j=0;j<=across;j++)
                {
                    int k=Vertices.Count;
                    Add(p+normal*(left+(right-left)*j/across),path.Level+lift,rgb,alpha);
                    if (i==0||j==0) continue;
                    int prev=k-across-1;
                    Face(prev-1,prev,k); Face(k,k-1,prev-1);
                }
            }
        }

        public void Preview(RoadPath path,bool bad)
        {
            if (path.Points.Count<2) return;
            float w=path.Spec.Width*.5f;
            int edge=bad?0xffb3a7:Sky;
            Strip(path,0,path.Length,-w,w,bad?0xd23139:0x267e9e,.25f,201);
            Strip(path,0,path.Length,-.14f,.14f,edge,.34f);
            foreach(int s in Sides)
            {
                float a=s*w;
                Strip(path,0,path.Length,a-.2f,a+.2f,edge,.33f);
                Strip(path,0,path.Length,a*.74f-.1f,a*.74f+.1f,edge,.33f);
            }
        }

        static readonly int[] Sides={-1,1};
        void Tree(V p,float level)
        {
            float ground=map.Surface(p.X,p.Y)+level+.36f;
            int k=Vertices.Count;
            Vertices.Add(new Vertex(p,ground+6.3f,0xb1c977,255));
            Vertices.Add(new Vertex(p,ground,0x414936,255));
            for(int i=0;i<6;i++)
            {
                V dir=Unit(i*MathF.PI/3);
                Vertices.Add(new Vertex(p+dir*1.8f,ground+3.4f,dir.X<0?0x8db35c:0x3e7447,255));
                int n=k+2+i,m=k+2+(i+1)%6;
                Face(k,n,m); Face(k+1,m,n);
            }
        }

        void Segment(RoadEdge edge)
        {
            var path=edge.Path;
            float w=path.Spec.Width*.5f;
            bool median=path.Kind==RoadKind.Boulevard;
            float a=edge.Start+(edge.From.Degree>1?edge.From.Radius:0);
            float b=edge.End-(edge.To.Degree>1?edge.To.Radius:0);
            Strip(path,edge.Start,edge.End,-w,w,Asphalt,0);
            if(path.Level>0)
            {
                for(int j=0;j<=1;j++)
                {
                    float t=j==0?edge.Start:edge.End;
                    V p=path.At(t),v=Normal(path.Tangent(t))*w;
                    Wall(p-v,p+v,path.Level);
                }
            }
            foreach(int s in Sides)
            {
                float side=w*s, margin=w*.74f*s;
                if(path.Level>0)
                {
                    V p=path.At(edge.Start)+Normal(path.Tangent(edge.Start))*side;
                    for(float d=edge.Start+2;d<edge.End+2;d+=2)
                    {
                        float t=Math.Min(d,edge.End);
                        V q=path.At(t)+Normal(path.Tangent(t))*side;
                        Wall(p,q,path.Level); p=q;
                    }
                }
                Strip(path,a,b,Math.Min(side,margin),Math.Max(side,margin),0xc9c8bb,.11f);
                Strip(path,a,b,margin*.91f-.115f,margin*.91f+.115f,Stripe,.1f);
                if(path.Spec.Lanes==4)
                {
                    float lane=side*(median?.44f:.37f);
                    for(float d=a+4;d<b;d+=7)
                        Strip(path,d,Math.Min(d+3,b),lane-.12f,lane+.12f,Stripe,.12f);
                }
                if(path.Kind==RoadKind.Street||median)
                    for(float d=a+8;d<b-3;d+=14)
                        Tree(path.At(d)+Normal(path.Tangent(d))*side*.87f,path.Level);
            }
            if(median)
            {
                Strip(path,a+4,b-4,-2,2,0x80a361,.12f);
                for(float d=a+9;d<b-6;d+=14) Tree(path.At(d),path.Level);
            }
            else if(path.Spec.Lanes==4) Strip(path,a+3,b-3,-.15f,.15f,0xf5cd80,.12f);
            else for(float d=a+4;d<b;d+=7)
                Strip(path,d,Math.Min(d+3,b),-.115f,.115f,Stripe,.12f);
            if (b-a>8)
            {
                if(edge.From.Degree>=3) Crossing(path,a+.6f,w);
                if(edge.To.Degree>=3) Crossing(path,b-3,w);
            }
        }

        void Crossing(RoadPath path,float d,float half)
        {
            for(float x=-half*.68f;x<half*.68f;x+=1.15f)
                Strip(path,d,d+2.4f,x,x+.59f,Stripe,.21f);
        }

        void Wall(V p,V q,float level)
        {
            int k=Vertices.Count;
            Add(p,-.5f,0x585447); Add(q,-.5f,0x585447);
            Add(q,level,0x99978c); Add(p,level,0x99978c);
            Face(k,k+1,k+2); Face(k,k+2,k+3);
        }

        public void Render(RoadNetwork graph,bool overlay)
        {
            Clear();
            foreach(var e in graph.Edges)
            {
                Segment(e);
                if(overlay) Strip(e.Path,e.Start,e.End,-.5f,.5f,0x9fffe0,.67f);
            }
            foreach(var node in graph.Nodes)
            {
                if(node.Degree>1)
                {
                    // A solid, terrain-following patch fills the gap between sidewalk ends.
                    for(int i=0;i<40;i++)
                    {
                        V u=Unit(i*MathF.PI/20),v=Unit((i+1)*MathF.PI/20);
                        for(float d=0;d<node.InnerRadius;d+=2)
                        {
                            float r=Math.Min(node.InnerRadius,d+2);
                            Quad(node.Point+u*d,node.Point+v*d,node.Point+v*r,node.Point+u*r,
                                node.Level+.07f,Asphalt);
                        }
                    }
                }
                if(overlay) Ring(node.Point,node.Level+1,4,0x9fffe0);
            }
        }
    }
}
