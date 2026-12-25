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
            internal readonly int Plane;
            public Vertex(V point,float y,int rgb,byte alpha,int plane=-1)
            { Point=point; Y=y; Rgb=rgb; Alpha=alpha; Plane=plane; }
        }
        public readonly List<Vertex> Vertices = new List<Vertex>();
        public readonly List<int> Indices = new List<int>();
        readonly RegionMap map;
        const int Asphalt=0x555e63, Sidewalk=0xc9c8bb, Stripe=0xf5f2df, Sky=0xc3f4ff;
        public RoadGeometry(RegionMap terrain) => map=terrain;
        public void Clear() { Vertices.Clear(); Indices.Clear(); }
        static V Normal(V d) => new V(-d.Y,d.X);
        void Add(V p,float lift,int color,byte opacity=255,DeckSample deck=default)
        {
            float ground=map.Surface(p.X,p.Y,out int plane);
            Vertices.Add(new Vertex(p,deck.Surface(ground)+.28f+lift,color,opacity,deck.Weight>=1 ? -1 : plane));
        }

        void Face(int a,int b,int c)
        {
            var first=Vertices[a];
            if((first.Rgb==Asphalt || first.Rgb==Sidewalk) &&
                (first.Plane!=Vertices[b].Plane || first.Plane!=Vertices[c].Plane))
                PavementFace(a,b,c,0);
            else Triangle(a,b,c);
        }

        void Triangle(int a,int b,int c) { Indices.Add(a); Indices.Add(b); Indices.Add(c); }

        // A straight edge can dip below a ridge between two terrain planes.
        // Split the same shared edge on both faces, only where clearance is lost.
        void PavementFace(int a,int b,int c,int depth)
        {
            if(depth<4)
            {
                for(int i=0;i<3;i++)
                {
                    var u=Vertices[a];
                    var v=Vertices[b];
                    if(u.Plane!=v.Plane)
                    {
                        V mid=(u.Point+v.Point)*.5f;
                        float floor=map.Surface(mid.X,mid.Y,out int plane)+level+.28f;
                        if(floor>(u.Y+v.Y)*.5f+.12f)
                        {
                            int k=Vertices.Count;
                            Vertices.Add(new Vertex(mid,floor,u.Rgb,255,plane));
                            PavementFace(a,k,c,depth+1);
                            PavementFace(k,b,c,depth+1);
                            return;
                        }
                    }
                    int next=a; a=b; b=c; c=next;
                }
            }
            Triangle(a,b,c);
        }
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
        const float MarkerLift=.6f;
        public const float MarkerHeight=.28f+MarkerLift;
        public void Ring(V p,float level,float radius,int color)
        {
            V u=V.UnitX;
            for (int i=1;i<=32;i++)
            {
                V v=Unit(i*MathF.PI/16);
                Quad(p+u*radius,p+u*radius*.8f,p+v*radius*.8f,p+v*radius,level+MarkerLift,color,224);
                u=v;
            }
        }

        readonly RoadRibbon ribbon=new RoadRibbon();
        int level;

        // Asphalt and paving meet at one edge. Two independent, overlapping
        // height interpolations can cross even with a vertical offset.
        const float Curb=.74f;
        const int WalkBands=3;
        static int AsphaltBands(float half) => 2*(int)Math.Ceiling(half*.5f);

        // Include every station, even when a dash starts or ends part way
        // through a sample. Pavement and markings then share the same bends.
        void Strip(float start,float end,float left,float right,int rgb,float lift,byte alpha=255)
        {
            if(end<=start) return;
            int across=rgb==Asphalt ? AsphaltBands(right) : rgb==Sidewalk ? WalkBands :
                Math.Max(1,(int)Math.Ceiling((right-left)/2));
            int previous=0,segments=0;
            Row(ribbon.At(start));
            for(int i=ribbon.Next(start);i<ribbon.Count && ribbon.Distance(i)<end;i++)
                Row(ribbon[i]);
            Row(ribbon.At(end));

            void Row(RoadRibbon.Section section)
            {
                // A sheared row can span several times its nominal width.
                // Sample it more densely only at the bend so the asphalt
                // and sidewalk track the same terrain under long miters.
                int count=across;
                if(across>1)
                {
                    float length2=V.DistanceSquared(section.Offset(left),section.Offset(right));
                    while(length2>6.25f*count*count) count*=2;
                }
                int row=Vertices.Count;
                for(int j=0;j<=count;j++)
                {
                    float offset=j==count ? right : left+(right-left)*j/count;
                    bool seam=rgb==Sidewalk && j==(left<0 ? count : 0);
                    Add(section.Offset(offset),level+(seam?0:lift),rgb,alpha,section.Deck);
                }
                // Advance whichever row has the next transverse sample.
                if(segments!=0)
                {
                    int p=0,q=0;
                    while(p<segments || q<count)
                    {
                        if((p+1)*count<(q+1)*segments)
                        {
                            Face(previous+p,previous+p+1,row+q);
                            p++;
                        }
                        else
                        {
                            Face(row+q+1,row+q,previous+p);
                            q++;
                        }
                    }
                }
                previous=row;
                segments=count;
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
            Vertices.Add(new Vertex(p,ground+6.3f,0x8c9e59,255));
            Vertices.Add(new Vertex(p,ground+2,0x273f32,255));
            for(int i=0;i<6;i++)
            {
                V dir=Unit(i*MathF.PI/3);
                Vertices.Add(new Vertex(p+dir*1.51f,ground+5.3f,dir.X<0?0x728c4a:0x496d44,255));
                Vertices.Add(new Vertex(p+dir*1.8f,ground+3.4f,dir.X<0?0x4c693c:0x274d3b,255));
                int n=k+2+2*i,m=k+2+2*((i+1)%6);
                Triangle(k,n,m); Triangle(n,m,n+1); Triangle(n+1,m,m+1); Triangle(k+1,m+1,n+1);
            }
            for(int i=0;i<3;i++)
            {
                V q=p+Unit(i*MathF.PI*2/3)*.16f;
                Vertices.Add(new Vertex(q,ground-.12f,0x41382f,255));
                Vertices.Add(new Vertex(q,ground+2.5f,0x594735,255));
                int n=k+14+2*i,m=k+14+2*((i+1)%3);
                Triangle(n,m,n+1); Triangle(n+1,m,m+1);
            }
        }

        void Surface(RoadKind kind,RoadNode from,RoadNode to,bool closed,bool overlay)
        {
            var spec=RoadSpec.Get(kind);
            float w=spec.Width*.5f;
            bool median=kind==RoadKind.Boulevard;
            float a=closed ? 0 : firstTrim;
            float b=ribbon.Length-(closed ? 0 : lastTrim);
            Strip(a,b,-w*Curb,w*Curb,Asphalt,0);
            if(level>0 || ribbon.HasBridge) Structure(a,b,w);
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
                float side=w*s, margin=w*Curb*s;
                Strip(a,b,Math.Min(side,margin),Math.Max(side,margin),Sidewalk,.11f);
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
                    if(ribbon.At(d).Deck.Weight==0) Tree(ribbon.At(d).Centre,level);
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
                    if(ribbon[i].Deck.Weight==0 && ribbon[i-1].Deck.Weight==0)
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

        // The underside, fascia and parapets follow the same rows as the carriageway.
        // Only ordinary raised roads use solid retaining walls down to the ground.
        void Structure(float start,float end,float half)
        {
            var a=ribbon.At(start);
            float run=0;
            for(int i=ribbon.Next(start);i<ribbon.Count;i++)
            {
                float d=Math.Min(end,ribbon.Distance(i));
                var b=d==end ? ribbon.At(d) : ribbon[i];
                if(a.Deck.Weight>0 || b.Deck.Weight>0)
                {
                    if(level>0 && a.Deck.Weight==0) Wall(a.Offset(-half),a.Offset(half),level);
                    if(level>0 && b.Deck.Weight==0) Wall(b.Offset(-half),b.Offset(half),level);
                    Band(a,b,-half,-1.12f,half,-1.12f,0x424947);
                    foreach(int side in Sides)
                    {
                        float edge=side*half, inside=edge-side*.32f;
                        Band(a,b,edge,-1.12f,edge,-.24f,side>0?0x757976:0x606764);
                        Band(a,b,edge,-.24f,edge,.48f,0xabb0ad);
                        Band(a,b,inside,.12f,inside,.48f,0x767d7b);
                        Band(a,b,edge,.48f,inside,.48f,0xd0d1c8);
                        Band(a,b,edge,.94f,inside,.94f,0xc6cecd);
                        Band(a,b,edge,.78f,edge,.94f,0x737d7f);
                        if(i%2==0) Post(b,edge-side*.15f,.46f,.8f,.08f,.08f);
                    }
                    run+=V.Distance(a.Centre,b.Centre);
                    if(run>=32 && b.Deck.Weight>=1)
                    {
                        float floor=map.Height(b.Centre.X,b.Centre.Y)-b.Deck.Height-level;
                        if(floor< -2.8f)
                        {
                            Post(b,0,-2,-1.1f,half*.86f,1.4f);
                            if(half<7) Post(b,0,floor-3,-2,1.25f,1);
                            else foreach(int side in Sides) Post(b,side*half*.53f,floor-4,-2,1.3f,1);
                        }
                        run=0;
                    }
                }
                else
                {
                    run=0;
                    if(level>0) foreach(int side in Sides) Wall(a.Offset(side*half),b.Offset(side*half),level);
                }
                if(d>=end) break;
                a=b;
            }
        }

        void Band(RoadRibbon.Section a,RoadRibbon.Section b,float x,float y,float u,float v,int color)
        {
            int k=Vertices.Count;
            Add(a.Offset(x),level+y,color,255,a.Deck);
            Add(a.Offset(u),level+v,color,255,a.Deck);
            Add(b.Offset(u),level+v,color,255,b.Deck);
            Add(b.Offset(x),level+y,color,255,b.Deck);
            Triangle(k,k+1,k+2); Triangle(k,k+2,k+3);
        }

        void Post(RoadRibbon.Section row,float offset,float bottom,float top,float width,float depth)
        {
            V p=row.Offset(offset), across=V.Normalize(row.Across), along=Normal(across);
            float y=row.Deck.Surface(map.Surface(p.X,p.Y))+level+.28f;
            for(int i=0;i<4;i++)
            {
                V a=p+across*(i<2 ? width : -width)+along*(i==1 || i==2 ? depth : -depth);
                int k=Vertices.Count, color=i%2==0?0x767d7b:0x555e60;
                Vertices.Add(new Vertex(a,y+bottom,color,255));
                Vertices.Add(new Vertex(a,y+top,color,255));
                int next=i==3 ? k-6 : k+2;
                Triangle(k,k+1,next); Triangle(next,k+1,next+1);
            }
        }

        void Wall(V p,V q,float level)
        {
            int k=Vertices.Count;
            Add(p,-.5f,0x585447); Add(q,-.5f,0x585447);
            Add(q,level,0x99978c); Add(p,level,0x99978c);
            Face(k,k+1,k+2); Face(k,k+2,k+3);
        }

        float firstTrim,lastTrim;

        // Sort outgoing arms around the node. Bridge adjacent curbs only,
        // leaving the mouth of every road clear for the zebra crossing.
        readonly List<RoadMouth> arms=new List<RoadMouth>();
        void Junction(RoadNode node,List<int> indices,IReadOnlyList<RoadEdge> edges)
        {
            level=node.Level;
            arms.Clear();
            foreach(int index in indices) arms.Add(new RoadMouth(edges[index].Outgoing(node),node.Point,edges[index].Trim(node)));
            arms.Sort((a,b)=>a.Angle.CompareTo(b.Angle));
            float radius=node.Radius+4;
            foreach(var arm in arms) radius=Math.Max(radius,V.Distance(arm.End,node.Point));
            int rings=(int)Math.Ceiling((radius+2)/2);
            for(int i=0;i<arms.Count;i++)
            {
                RoadMouth a=arms[i],b=arms[(i+1)%arms.Count];
                // Fill the mouth up to the trimmed asphalt, not beyond the
                // rounded curb (especially noticeable when changing width).
                int across=AsphaltBands(a.Half*Curb);
                for(int j=0;j<across;j++)
                    Fill(node,rings,a.Side(Curb*(2f*j/across-1)),a.Side(Curb*(2f*(j+1)/across-1)));
                V outer=a.Side(1),inner=a.Side(.74f),edge=a.Side(.74f*.91f);
                int steps=a.Steps(b,node.Point);
                for(int k=1;k<=steps;k++)
                {
                    float t=k/(float)steps;
                    V next=a.Corner(b,node.Point,1,t),curb=a.Corner(b,node.Point,.74f,t),paint=a.Corner(b,node.Point,.74f*.91f,t);
                    Fill(node,rings,inner,curb);
                    CornerWalk(inner,outer,curb,next,node.Level);
                    V n=Stroke(inner-edge),m=Stroke(curb-paint);
                    Quad(edge-n,edge+n,paint+m,paint-m,node.Level+.1f,Stripe);
                    if(node.Level>0) Wall(outer,next,node.Level);
                    outer=next; inner=curb; edge=paint;
                }
            }
        }

        void CornerWalk(V inner,V outer,V curb,V next,int height)
        {
            // Retain the diagonal tested by RoadJunction.Clearance even
            // when the two ends of a tapered corner differ greatly in width.
            int first=Vertices.Count;
            for(int j=0;j<=WalkBands;j++)
            {
                float fraction=j/(float)WalkBands;
                float lift=height+(j==0 ? 0 : .11f);
                Add(V.Lerp(inner,outer,fraction),lift,Sidewalk);
                Add(V.Lerp(curb,next,fraction),lift,Sidewalk);
            }
            for(int j=0;j<WalkBands;j++)
            {
                int k=first+j*2;
                Face(k+2,k,first+1);
                Face(first+2*WalkBands,k+1,k+3);
            }
        }

        static V Stroke(V delta) => delta*(.115f/Math.Max(.001f,delta.Length()));

        void Fill(RoadNode node,int rings,V a,V b)
        {
            int row=Vertices.Count;
            Add(node.Point,node.Level,Asphalt);
            int previous=row;
            for(int j=1;j<=rings;j++)
            {
                float t=j/(float)rings;
                int k=Vertices.Count;
                Add(V.Lerp(node.Point,a,t),node.Level,Asphalt);
                Add(V.Lerp(node.Point,b,t),node.Level,Asphalt);
                if(j==1) Face(row,k+1,k);
                else { Face(previous,previous+1,k+1); Face(previous,k+1,k); }
                previous=k;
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
                    target.firstTrim=edges[index].Trim(start);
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
                        target.lastTrim=edge.Trim(next);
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
