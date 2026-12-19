using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public enum RoadKind { Alley, Street, Avenue, Boulevard }
    public enum RoadError { None, Short, Bounds, Water, Grade, Bend, Conflict, Level, Funds }
    public readonly struct RoadSpec
    {
        public readonly int Width, Lanes, Speed, PerMetre;
        RoadSpec(int width, int lanes, int speed, int cost)
        { Width = width; Lanes = lanes; Speed = speed; PerMetre = cost; }

        static readonly RoadSpec[] Catalog = {
            new RoadSpec(8,2,20,4), new RoadSpec(16,2,40,8),
            new RoadSpec(24,4,50,14), new RoadSpec(32,4,50,22)
        };
        public static RoadSpec Get(RoadKind kind) => Catalog[(int)kind];
    }

    // A curve and its length table are sampled once. Drawing, snap and topology
    // all use the same centreline, including the endpoints of split sections.
    public sealed class RoadPath
    {
        public RoadKind Kind { get; private set; }
        public RoadSpec Spec => RoadSpec.Get(Kind);
        public int Level { get; private set; }
        public readonly List<V> Points = new List<V>();
        public readonly List<float> Metres = new List<float>();
        public float Length => Metres.Count==0 ? 0 : Metres[Metres.Count-1];
        public int Cost => (int)Math.Ceiling(Length * Spec.PerMetre);
        public V Min { get; private set; }
        public V Max { get; private set; }

        public void Trace(V a, V? handle, V b, RoadKind kind, int level)
        {
            Points.Clear(); Metres.Clear();
            Min = Max = a; Kind = kind; Level = level;
            V c = handle ?? (a+b)*.5f;
            int steps = handle.HasValue ?
                Math.Clamp((int)Math.Ceiling(Math.Max(V.Distance(a,c),V.Distance(c,b))),2,4096) :
                Math.Clamp((int)Math.Ceiling(V.Distance(a,b)/2),1,2048);
            Points.Add(a); Metres.Add(0);
            for (int i=1; i<=steps; i++)
            {
                float t = i/(float)steps;
                V p = handle.HasValue ? V.Lerp(V.Lerp(a,c,t),V.Lerp(c,b,t),t) : V.Lerp(a,b,t);
                float d = V.Distance(p,Points[Points.Count-1]);
                if (d < .0001f) continue;
                Metres.Add(handle.HasValue ? Length+d : V.Distance(a,b)*t); Points.Add(p);
                Min = V.Min(Min,p); Max = V.Max(Max,p);
            }
        }

        public V At(float distance)
        {
            int k = Metres.BinarySearch(distance);
            if (k>=0) return Points[k];
            k = ~k;
            if (k==0 || k==Points.Count) return k==0 ? Points[0] : Points[k-1];
            return V.Lerp(Points[k-1],Points[k],(distance-Metres[k-1])/(Metres[k]-Metres[k-1]));
        }

        public V Tangent(float d) => V.Normalize(At(d+.5f)-At(d-.5f));

        internal RoadPath Copy()
        {
            var r = new RoadPath { Kind=Kind, Level=Level, Min=Min, Max=Max };
            r.Points.AddRange(Points); r.Metres.AddRange(Metres);
            return r;
        }
    }

    public sealed class RoadNode
    {
        public readonly V Point;
        public readonly int Level;
        public int Degree { get; internal set; }
        public float Radius { get; internal set; }
        internal float InnerRadius = float.MaxValue;
        internal RoadNode(V point, int level) { Point=point; Level=level; }
    }

    public readonly struct RoadEdge
    {
        public readonly RoadNode From, To;
        public readonly RoadPath Path;
        public readonly float Start, End;
        internal RoadEdge(RoadNode from, RoadNode to, RoadPath path, float start, float end)
        {
            From=from; To=to; Path=path; Start=start; End=end;
            from.Degree++; to.Degree++;
            from.InnerRadius=Math.Min(from.InnerRadius,path.Spec.Width*.5f);
            to.InnerRadius=Math.Min(to.InnerRadius,path.Spec.Width*.5f);
            from.Radius=Math.Max(from.Radius,path.Spec.Width*.5f);
            to.Radius=Math.Max(to.Radius,path.Spec.Width*.5f);
        }
    }

    public sealed class RoadNetwork
    {
        readonly Func<float,float,float> height;
        readonly List<RoadPath> paths = new List<RoadPath>();
        readonly List<RoadNode> nodes = new List<RoadNode>();
        readonly List<RoadEdge> edges = new List<RoadEdge>();
        readonly List<float> cuts = new List<float>();
        readonly Stack<(int index,RoadPath removed,int funds)> history = new Stack<(int,RoadPath,int)>();
        public IReadOnlyList<RoadPath> Paths => paths;
        public IReadOnlyList<RoadEdge> Edges => edges;
        public IReadOnlyList<RoadNode> Nodes => nodes;
        public int Funds { get; private set; }
        public int Revision { get; private set; }

        public RoadNetwork(Func<float,float,float> terrain, int budget=1000000)
        {
            height=terrain ?? throw new ArgumentNullException(nameof(terrain));
            Funds=budget;
        }

        public static V Grid(V p) => new V(MathF.Round(p.X/8)*8,MathF.Round(p.Y/8)*8);
        public static V Angle(V start, V end, V axis)
        {
            V v=end-start;
            float a=MathF.Atan2(axis.Y,axis.X);
            const float step=MathF.PI/12;
            a+=MathF.Round((MathF.Atan2(v.Y,v.X)-a)/step)*step;
            return start+v.Length()*new V(MathF.Cos(a),MathF.Sin(a));
        }

        public static V Project(V p,V a,V b)
        {
            V d=b-a;
            return a+d*Math.Clamp(V.Dot(p-a,d)/Math.Max(.00000001f,d.LengthSquared()),0,1);
        }

        public RoadPath Nearest(V p,float radius,out V hit,out V axis,bool preferNode=true)
        {
            float best=radius*radius;
            hit=p; axis=V.UnitX;
            RoadPath found=null;
            if (preferNode)
            {
                foreach (var edge in edges)
                {
                    float a=V.DistanceSquared(p,edge.From.Point), b=V.DistanceSquared(p,edge.To.Point);
                    if (Math.Min(a,b)>best) continue;
                    found=edge.Path; best=Math.Min(a,b);
                    hit=a<b?edge.From.Point:edge.To.Point;
                    axis=found.Tangent(a<b?edge.Start:edge.End);
                }
                if (found!=null) return found;
            }
            foreach (var road in paths)
            {
                if (V.DistanceSquared(V.Clamp(p,road.Min,road.Max),p)>best) continue;
                var pts=road.Points;
                for (int i=1;i<pts.Count;i++)
                {
                    V q=Project(p,pts[i-1],pts[i]);
                    float d=V.DistanceSquared(p,q);
                    if (d>best) continue;
                    best=d; found=road; hit=q; axis=V.Normalize(pts[i]-pts[i-1]);
                }
            }
            return found;
        }

        static float Cross(V a,V b) => a.X*b.Y-a.Y*b.X;
        static bool Outside(V p) => !(Math.Abs(p.X)<=RegionMap.Limit && Math.Abs(p.Y)<=RegionMap.Limit);
        public RoadError Check(RoadPath path)
        {
            float half=path.Spec.Width*.5f;
            if (path.Length<Math.Max(8,half*1.5f)) return RoadError.Short;
            if (path.Level<0 || path.Level>12) return RoadError.Level;
            var pts=path.Points;
            float previous=0;
            V last=V.Zero;
            for (int i=0;i<pts.Count;i++)
            {
                V p=pts[i], step=i==0?pts[1]-p:p-pts[i-1];
                V dir=V.Normalize(step);
                if (i>1 && (dir-last).Length()*half > step.Length()*.85f) return RoadError.Bend;
                last=dir;
                V right=new V(dir.Y,-dir.X);
                for (float offset=-half;offset<=half;offset+=2)
                {
                    V q=p+offset*right;
                    if (Outside(q)) return RoadError.Bounds;
                    if (height(q.X,q.Y)<=0) return RoadError.Water;
                }
                float y=height(p.X,p.Y);
                if (i>0 && Math.Abs(y-previous)>step.Length()*.35f) return RoadError.Grade;
                previous=y;
            }
            cuts.Clear();
            foreach (var other in paths)
            {
                RoadError error=Intersect(path,other,cuts,true);
                if (error!=RoadError.None) return error;
            }
            // New intersections must also clear existing junctions along the old road.
            foreach(float cut in cuts)
            {
                V point=path.At(cut);
                foreach(var n in nodes)
                {
                    float d=V.DistanceSquared(point,n.Point);
                    float minimum=Math.Max(5,half+n.Radius);
                    if (d>.0025f && d<minimum*minimum) return RoadError.Conflict;
                }
            }
            cuts.Sort();
            for (int i=1;i<cuts.Count;i++)
            {
                float gap=cuts[i]-cuts[i-1];
                if (gap>.05f && gap<Math.Max(5,half)) return RoadError.Conflict;
            }
            return path.Cost>Funds ? RoadError.Funds : RoadError.None;
        }

        // Return distances along A. Collinear links may meet, but never share a span.
        static RoadError Intersect(RoadPath a,RoadPath b,List<float> output,bool validate)
        {
            float clearance=(a.Spec.Width+b.Spec.Width)*.5f;
            V gap=V.Max(a.Min-b.Max,b.Min-a.Max);
            if (gap.X>clearance || gap.Y>clearance) return RoadError.None;
            int before=output.Count;
            for(int i=1;i<a.Points.Count;i++)
            {
                V p=a.Points[i-1], d=a.Points[i]-p;
                if (V.DistanceSquared(V.Clamp(p,b.Min,b.Max),p)>4.01f) continue;
                for(int j=1;j<b.Points.Count;j++)
                {
                    V q=b.Points[j-1], f=b.Points[j]-q;
                    if (V.DistanceSquared(p,q)>16.1f) continue;
                    float det=Cross(d,f);
                    if (Math.Abs(det)<.00001f)
                    {
                        if (!validate || Math.Abs(Cross(q-p,d))>.001f) continue;
                        float l=V.Dot(q-p,d), r=V.Dot(q+f-p,d);
                        if (Math.Min(Math.Max(l,r),d.LengthSquared())-Math.Max(Math.Min(l,r),0)>.001f)
                            return RoadError.Conflict;
                        continue;
                    }
                    float t=Cross(q-p,f)/det, u=Cross(q-p,d)/det;
                    if (t<-.0001f||t>1.0001f||u<-.0001f||u>1.0001f) continue;
                    float x=a.Metres[i-1]+Math.Clamp(t,0,1)*d.Length();
                    float y=b.Metres[j-1]+Math.Clamp(u,0,1)*f.Length();
                    if (validate)
                    {
                        if (a.Level!=b.Level) return RoadError.Level;
                        float ax=Math.Min(x,a.Length-x), by=Math.Min(y,b.Length-y);
                        if (ax>.05f && ax<clearance*.55f || by>.05f && by<clearance*.55f)
                            return RoadError.Conflict;
                        float cos=V.Dot(V.Normalize(d),V.Normalize(f));
                        if (ax<=.05f && by<=.05f)
                        {
                            if ((x<a.Length*.5f)==(y<b.Length*.5f)?cos>.85f:cos<-.85f)
                                return RoadError.Conflict;
                        }
                        else if (Math.Abs(cos)>.85f) return RoadError.Conflict;
                    }
                    output.Add(x);
                }
            }
            if (validate && output.Count==before)
            {
                bool joined=false;
                for(int i=0;i<2;i++) for(int j=0;j<2;j++)
                {
                    V p=a.At(a.Length*i), q=b.At(b.Length*j);
                    if (V.DistanceSquared(p,q)>.0025f) continue;
                    if (a.Level!=b.Level) return RoadError.Level;
                    if (V.Dot(a.Tangent(i*a.Length),b.Tangent(j*b.Length))*(i==j?1:-1)>.85f)
                        return RoadError.Conflict;
                    joined=true;
                }
                if (!joined && (TooClose(a,b,clearance)||TooClose(b,a,clearance))) return RoadError.Conflict;
            }
            return RoadError.None;
        }

        static bool TooClose(RoadPath a,RoadPath b,float width)
        {
            foreach (V p in a.Points)
            {
                if (V.DistanceSquared(V.Clamp(p,b.Min,b.Max),p)>=width*width) continue;
                for(int j=1;j<b.Points.Count;j++)
                    if (V.DistanceSquared(p,Project(p,b.Points[j-1],b.Points[j]))<width*width)
                        return true;
            }
            return false;
        }

        public RoadError Build(RoadPath path)
        {
            RoadError e=Check(path);
            if (e!=RoadError.None) return e;
            history.Push((paths.Count,null,Funds));
            paths.Add(path.Copy()); Funds-=path.Cost;
            Rebuild(); return e;
        }

        public bool Remove(RoadPath path)
        {
            int index=paths.IndexOf(path);
            if (index<0) return false;
            history.Push((index,path,Funds));
            paths.RemoveAt(index); Rebuild(); return true;
        }

        public bool Undo()
        {
            if (history.Count==0) return false;
            var state=history.Pop();
            if (state.removed==null) paths.RemoveAt(state.index);
            else paths.Insert(state.index,state.removed);
            Funds=state.funds;
            Rebuild(); return true;
        }

        RoadNode Node(V point,int level)
        {
            foreach(var n in nodes) if (n.Level==level && V.DistanceSquared(n.Point,point)<.0025f) return n;
            var result=new RoadNode(point,level);
            nodes.Add(result); return result;
        }

        void Rebuild()
        {
            nodes.Clear(); edges.Clear();
            foreach(var path in paths)
            {
                cuts.Clear(); cuts.Add(path.Length);
                foreach(var other in paths) if (other!=path) Intersect(path,other,cuts,false);
                cuts.Sort();
                float start=0;
                RoadNode from=Node(path.Points[0],path.Level);
                foreach(float end in cuts)
                {
                    if (end-start<.05f) continue;
                    RoadNode to=Node(path.At(end),path.Level);
                    edges.Add(new RoadEdge(from,to,path,start,end));
                    start=end; from=to;
                }
            }
            Revision++;
        }
    }
}
