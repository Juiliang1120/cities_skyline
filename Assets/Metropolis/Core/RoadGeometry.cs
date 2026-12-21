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

        // The terrain continues beyond the playable area. Mark buildable shores on the ground.
        public void MapBoundary()
        {
            const int limit=RegionMap.Limit;
            for(int side=-1;side<=1;side+=2)
                for(int d=-limit;d<limit;d+=16)
                {
                    Dash(new V(side*limit,d),V.UnitY);
                    Dash(new V(d,side*limit),V.UnitX);
                }

            void Dash(V p,V along)
            {
                V mid=p+along*8;
                if(map.Surface(mid.X,mid.Y)>0) Guide(mid-along*4,mid+along*4,0,0xbce4e8,.8f);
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

        readonly RoadRibbon ribbon=new RoadRibbon();
        int level;

        // Include every station, even when a dash starts or ends part way
        // through a sample. Pavement and markings then share the same bends.
        void Strip(float start,float end,float left,float right,int rgb,float lift,byte alpha=255)
        {
            if(end<=start) return;
            int across=Math.Max(1,(int)Math.Ceiling((right-left)/2));
            int first=Vertices.Count;
            Row(ribbon.At(start));
            for(int i=ribbon.Next(start);i<ribbon.Count && ribbon.Distance(i)<end;i++)
                Row(ribbon[i]);
            Row(ribbon.At(end));

            void Row(RoadRibbon.Section section)
            {
                for(int j=0;j<=across;j++)
                {
                    int k=Vertices.Count;
                    Add(section.Offset(left+(right-left)*j/across),level+lift,rgb,alpha);
                    if(k-first<=across || j==0) continue;
                    int prev=k-across-1;
                    Face(prev-1,prev,k); Face(k,k-1,prev-1);
                }
            }
        }

        public void Preview(RoadPath path,bool bad,bool editing=false)
        {
            if (path.Points.Count<2) return;
            level=path.Level;
            ribbon.Clear();
            ribbon.Append(path,0,path.Length);
            float w=path.Spec.Width*.5f;
            int edge=bad?0xffb3a7:Sky;
            Strip(0,path.Length,-w,w,bad?0xd23139:0x267e9e,editing?.39f:.25f,201);
            Strip(0,path.Length,-.14f,.14f,edge,.34f);
            foreach(int s in Sides)
            {
                float a=s*w;
                Strip(0,path.Length,a-.2f,a+.2f,edge,.33f);
                Strip(0,path.Length,a*.74f-.1f,a*.74f+.1f,edge,.33f);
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

        void Surface(RoadKind kind,RoadNode from,RoadNode to,bool closed,bool overlay)
        {
            var spec=RoadSpec.Get(kind);
            float w=spec.Width*.5f;
            bool median=kind==RoadKind.Boulevard;
            float a=closed ? 0 : Setback(from,firstLegLength);
            float b=ribbon.Length-(closed ? 0 : Setback(to,lastLegLength));
            Strip(a,b,-w,w,Asphalt,0);
            if(level>0 && !closed)
            {
                var first=ribbon[0];
                var last=ribbon[ribbon.Count-1];
                if(from.Degree==1) Wall(first.Offset(-w),first.Offset(w),level);
                if(to.Degree==1) Wall(last.Offset(-w),last.Offset(w),level);
            }

            // On closed loops, distribute the remainder instead of leaving
            // an extra gap or a double tree at the arbitrary start station.
            float dash=closed ? Interval(7) : 7;
            float spacing=closed ? Interval(14) : 14;
            foreach(int s in Sides)
            {
                float side=w*s, margin=w*.74f*s;
                if(level>0)
                {
                    V last=ribbon.At(a).Offset(side);
                    for(int i=ribbon.Next(a);i<ribbon.Count && ribbon.Distance(i)<b;i++)
                    {
                        V next=ribbon[i].Offset(side);
                        Wall(last,next,level);
                        last=next;
                    }
                    Wall(last,ribbon.At(b).Offset(side),level);
                }
                Strip(a,b,Math.Min(side,margin),Math.Max(side,margin),0xc9c8bb,.11f);
                Strip(a,b,margin*.91f-.115f,margin*.91f+.115f,Stripe,.1f);
                if(spec.Lanes==4) Dashes(side*(median?.44f:.37f),.12f);
                if(kind==RoadKind.Street||median)
                    PlantRow(a,b,side*.87f,closed);
            }
            if(median)
            {
                float inset=closed ? 0 : 4;
                Strip(a+inset,b-inset,-2,2,0x80a361,.12f);
                for(float d=a+(closed ? spacing*.5f : 9);d<b-(closed ? 0 : 6);d+=spacing)
                    Tree(ribbon.At(d).Centre,level);
            }
            else if(spec.Lanes==4)
            {
                float inset=closed ? 0 : 3;
                Strip(a+inset,b-inset,-.15f,.15f,0xf5cd80,.12f);
            }
            else Dashes(0,.115f);
            if(b-a>8)
            {
                if(from.Degree>=3) Crossing(a+.6f,w);
                if(to.Degree>=3) Crossing(b-3,w);
            }
            if(overlay) Strip(0,ribbon.Length,-.5f,.5f,0x9fffe0,.67f);

            float Interval(float step) => ribbon.Length/Math.Max(1,MathF.Round(ribbon.Length/step));
            void Dashes(float lane,float half)
            {
                for(float d=a+(closed ? (dash-3)*.5f : 4);d<b;d+=dash)
                    Strip(d,Math.Min(d+3,b),lane-half,lane+half,Stripe,.12f);
            }
        }

        // Measure tree spacing along the sidewalk itself: the inside of a
        // turn is shorter than its centreline, especially on boulevards.
        void PlantRow(float start,float end,float offset,bool closed)
        {
            if(end<=start) return;
            float total=0;
            V previous=ribbon.At(start).Offset(offset);
            int first=ribbon.Next(start);
            for(int i=first;i<ribbon.Count;i++)
            {
                V p=ribbon.Distance(i)>=end ? ribbon.At(end).Offset(offset) : ribbon[i].Offset(offset);
                total+=V.Distance(previous,p);
                previous=p;
                if(ribbon.Distance(i)>=end) break;
            }
            float spacing=closed ? total/Math.Max(1,MathF.Round(total/14)) : 14;
            float next=closed ? spacing*.5f : 8;
            float travelled=0;
            previous=ribbon.At(start).Offset(offset);
            for(int i=first;i<ribbon.Count && next<total-3;i++)
            {
                V p=ribbon.Distance(i)>=end ? ribbon.At(end).Offset(offset) : ribbon[i].Offset(offset);
                float step=V.Distance(previous,p);
                while(next<travelled+step && next<total-3)
                {
                    Tree(V.Lerp(previous,p,(next-travelled)/step),level);
                    next+=spacing;
                }
                travelled+=step;
                previous=p;
                if(ribbon.Distance(i)>=end) break;
            }
        }

        void Crossing(float d,float half)
        {
            for(float x=-half*.68f;x<half*.68f;x+=1.15f)
                Strip(d,d+2.4f,x,x+.59f,Stripe,.21f);
        }

        void Wall(V p,V q,float level)
        {
            int k=Vertices.Count;
            Add(p,-.5f,0x585447); Add(q,-.5f,0x585447);
            Add(q,level,0x99978c); Add(p,level,0x99978c);
            Face(k,k+1,k+2); Face(k,k+2,k+3);
        }

        float firstLegLength,lastLegLength;
        static float Setback(RoadNode node,float length) =>
            node.Degree<2 ? 0 : Math.Min(node.Radius+4,length*.45f);

        readonly struct Arm
        {
            public readonly V End, Direction;
            public readonly float Angle, Half;
            public Arm(RoadEdge edge,RoadNode node)
            {
                bool forward=edge.From==node;
                float trim=Setback(node,edge.Length);
                // Match the interpolated strip section, including on curves.
                int steps=Math.Max(4,(int)Math.Ceiling(edge.Length/2));
                float sample=trim*steps/edge.Length;
                int row=(int)sample;
                float origin=forward?edge.Start:edge.End, step=(forward?1:-1)*edge.Length/steps;
                float d0=origin+step*row,d1=origin+step*(row+1);
                End=V.Lerp(edge.Path.At(d0),edge.Path.At(d1),sample-row);
                Direction=V.Lerp(edge.Path.Tangent(d0),edge.Path.Tangent(d1),sample-row)*(forward?1:-1);
                Angle=MathF.Atan2(Direction.Y,Direction.X);
                Half=edge.Path.Spec.Width*.5f;
            }
            public V Side(float side) => End+Normal(Direction)*(side*Half);
        }

        static V Corner(Arm a,Arm b,float side,float t)
        {
            V first=a.Side(side),last=b.Side(-side);
            // Keep both handles tangent to their road. Limit reach on the
            // short side of a junction so the curb cannot turn back on itself.
            V span=last-first;
            float reach=span.Length()*.4f;
            V c1=first-a.Direction*Math.Clamp(-V.Dot(span,a.Direction)*.6f,0,reach);
            V c2=last-b.Direction*Math.Clamp(V.Dot(span,b.Direction)*.6f,0,reach);
            float u=1-t;
            return first*(u*u*u)+c1*(3*u*u*t)+c2*(3*u*t*t)+last*(t*t*t);
        }

        // Sort outgoing arms around the node. Bridge adjacent curbs only,
        // leaving the mouth of every road clear for the zebra crossing.
        readonly List<Arm> arms=new List<Arm>();
        void Junction(RoadNode node,List<int> indices,IReadOnlyList<RoadEdge> edges)
        {
            arms.Clear();
            foreach(int index in indices) arms.Add(new Arm(edges[index],node));
            arms.Sort((a,b)=>a.Angle.CompareTo(b.Angle));
            for(int i=0;i<arms.Count;i++)
            {
                Arm a=arms[i],b=arms[(i+1)%arms.Count];
                // Fill the mouth up to the trimmed asphalt, not beyond the
                // rounded curb (especially noticeable when changing width).
                int across=(int)Math.Ceiling(a.Half);
                for(int j=0;j<across;j++)
                    Fill(node,a.Side(2f*j/across-1),a.Side(2f*(j+1)/across-1));
                V outer=a.Side(1),inner=a.Side(.74f),edge=a.Side(.74f*.91f);
                int steps=Math.Max(6,(int)Math.Ceiling(V.Distance(outer,b.Side(-1))/1.5f));
                for(int k=1;k<=steps;k++)
                {
                    float t=k/(float)steps;
                    V next=Corner(a,b,1,t),curb=Corner(a,b,.74f,t),paint=Corner(a,b,.74f*.91f,t);
                    Fill(node,outer,next);
                    Quad(outer,next,curb,inner,node.Level+.11f,0xc9c8bb);
                    V n=Stroke(inner-edge),m=Stroke(curb-paint);
                    Quad(edge-n,edge+n,paint+m,paint-m,node.Level+.1f,Stripe);
                    if(node.Level>0) Wall(outer,next,node.Level);
                    outer=next; inner=curb; edge=paint;
                }
            }
        }

        static V Stroke(V delta) => delta*(.115f/Math.Max(.001f,delta.Length()));

        void Fill(RoadNode node,V a,V b)
        {
            int rings=(int)Math.Ceiling((node.Radius+6)/2);
            int row=Vertices.Count;
            Add(node.Point,node.Level,Asphalt);
            for(int j=1;j<=rings;j++)
            {
                float t=j/(float)rings;
                int k=Vertices.Count;
                Add(V.Lerp(node.Point,a,t),node.Level,Asphalt);
                Add(V.Lerp(node.Point,b,t),node.Level,Asphalt);
                if(j==1) Face(row,k+1,k);
                else { Face(k-2,k-1,k+1); Face(k-2,k+1,k); }
            }
        }

        readonly Dictionary<RoadNode,(int first,int second)> joins=new Dictionary<RoadNode,(int,int)>();
        readonly HashSet<int> drawn=new HashSet<int>();

        public void Render(RoadNetwork graph,bool overlay) => RenderBatches(graph,overlay,null);

        // A null destination skips geometry and GPU upload for an unchanged district.
        public void RenderBatches(RoadNetwork graph,bool overlay,Func<int,RoadGeometry> destination)
        {
            Clear();
            joins.Clear();
            drawn.Clear();
            var edges=graph.Edges;
            for(int i=0;i<edges.Count;i++)
            {
                Register(edges[i].From,i);
                Register(edges[i].To,i);
            }

            // Start at a terminal or junction, even if the middle piece was built first.
            for(int i=0;i<edges.Count;i++)
            {
                if(drawn.Contains(i)) continue;
                if(!joins.ContainsKey(edges[i].From)) Draw(i,edges[i].From,false);
                else if(!joins.ContainsKey(edges[i].To)) Draw(i,edges[i].To,false);
            }
            for(int i=0;i<edges.Count;i++)
                if(!drawn.Contains(i)) Draw(i,edges[i].From,true);

            void Register(RoadNode node,int index)
            {
                if(node.Degree!=2) return;
                if(!joins.TryGetValue(node,out var pair)) joins.Add(node,(index,-1));
                else if(edges[pair.first].Path.Kind==edges[index].Path.Kind)
                    joins[node]=(pair.first,index);
                else joins.Remove(node);
            }

            void Draw(int index,RoadNode start,bool loop)
            {
                var path=edges[index].Path;
                var target=destination==null?this:destination(RoadNetwork.Batch(start.Point));
                if(target!=null)
                {
                    target.level=path.Level;
                    target.firstLegLength=edges[index].Length;
                    target.ribbon.Clear();
                }
                var node=start;
                while(drawn.Add(index))
                {
                    var edge=edges[index];
                    bool forward=edge.From==node;
                    var next=forward ? edge.To : edge.From;
                    if(target!=null)
                    {
                        target.lastLegLength=edge.Length;
                        target.ribbon.Append(edge.Path,forward ? edge.Start : edge.End,forward ? edge.End : edge.Start,
                            node.Degree==1,next.Degree==1);
                    }
                    node=next;
                    if(!joins.TryGetValue(node,out var pair)) break;
                    index=pair.first==index ? pair.second : pair.first;
                }
                if(target==null) return;
                if(loop) target.ribbon.Close(path.Spec.Width*.5f);
                target.Surface(path.Kind,start,node,loop,overlay);
            }

            foreach(var node in graph.Nodes)
            {
                bool junction=node.Degree>1 && !joins.ContainsKey(node);
                if(!overlay && !junction) continue;
                var target=destination==null?this:destination(RoadNetwork.Batch(node.Point));
                if(target==null) continue;
                if(junction) target.Junction(node,graph.Incident(node),edges);
                if(overlay) target.Ring(node.Point,node.Level+1,4,0x9fffe0);
            }
        }
    }
}
