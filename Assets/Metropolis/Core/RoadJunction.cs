using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Outgoing road, with distances expressed in the original path's coordinates.
    internal readonly struct RoadLeg
    {
        public readonly RoadPath Path;
        public readonly float Start,End;
        public RoadLeg(RoadPath path,float start,float end) { Path=path; Start=start; End=end; }
        public float Length => Math.Abs(End-Start);
        public static float Trim(float setback,float length) => Math.Min(setback,length*.45f);
    }

    // Match the two interpolated rows of the ribbon, even on a reversed curve.
    internal readonly struct RoadMouth
    {
        public readonly V End, Direction;
        public readonly int Index;
        public readonly float Angle, Half;
        public RoadMouth(RoadLeg leg,V centre,float setback,int index=0)
        {
            Index=index;
            int steps=Math.Max(4,(int)Math.Ceiling(leg.Length/2));
            float sample=RoadLeg.Trim(setback,leg.Length)*steps/leg.Length;
            int row=(int)sample;
            float step=(leg.End-leg.Start)/steps;
            float d0=leg.Start+step*row,d1=leg.Start+step*(row+1);
            End=V.Lerp(leg.Path.At(d0),leg.Path.At(d1),sample-row);
            Direction=V.Lerp(leg.Path.Tangent(d0),leg.Path.Tangent(d1),sample-row)*Math.Sign(step);
            Angle=MathF.Atan2(End.Y-centre.Y,End.X-centre.X);
            Half=leg.Path.Spec.Width*.5f;
        }
        public V Side(float side) => End+new V(-Direction.Y,Direction.X)*(side*Half);

        bool Reflex(RoadMouth b)
        {
            float gap=b.Angle-Angle;
            if(gap<0) gap+=2*MathF.PI;
            return gap>MathF.PI+.001f;
        }

        public int Steps(RoadMouth b,V centre) => Reflex(b) ?
            3*Math.Max(6,(int)Math.Ceiling(Math.Max(V.Distance(End,centre),V.Distance(b.End,centre))/1.5f)) :
            Math.Max(6,(int)Math.Ceiling(V.Distance(Side(1),b.Side(-1))/1.5f));

        public V Corner(RoadMouth b,V centre,float side,float t)
        {
            V first=Side(side),last=b.Side(-side);
            // A reflex corner must go around the back of the node. A direct
            // bridge crosses the mouths on a tight mixed-width return.
            if(Reflex(b))
            {
                V p=new V(-Direction.Y,Direction.X),q=new V(b.Direction.Y,-b.Direction.X);
                float f=t*3;
                if(f<=1) return V.Lerp(first,centre+p*(side*Half),f);
                if(f>=2) return V.Lerp(centre+q*(side*b.Half),last,f-2);
                return centre+V.Normalize(V.Lerp(p,q,f-1))*(side*(Half+(b.Half-Half)*(f-1)));
            }
            // Keep both handles tangent to their road. Limit reach on the
            // short side of a junction so the curb cannot turn back on itself.
            V span=last-first;
            float reach=span.Length()*.4f;
            V c1=first-Direction*Math.Clamp(-V.Dot(span,Direction)*.6f,0,reach);
            V c2=last-b.Direction*Math.Clamp(V.Dot(span,b.Direction)*.6f,0,reach);
            float u=1-t;
            return first*(u*u*u)+c1*(3*u*u*t)+c2*(3*u*t*t)+last*(t*t*t);
        }
    }

    // Shared by the build preview, upgrades and committed topology.
    internal sealed class RoadJunction
    {
        readonly List<RoadLeg> legs=new List<RoadLeg>();
        readonly List<RoadMouth> mouths=new List<RoadMouth>();
        readonly List<float> setbacks=new List<float>();
        public float this[int i] => setbacks[i];
        public void Clear() => legs.Clear();
        public void Add(RoadLeg leg) => legs.Add(leg);

        // Viewed from the node, every road must have its own angular interval.
        // Move only a conflicting pair outward. Reserve the opposite end's
        // share even if another junction is added there later.
        public bool Fit(V centre)
        {
            float radius=0;
            foreach(var leg in legs) radius=Math.Max(radius,leg.Path.Spec.Width*.5f);
            setbacks.Clear();
            foreach(var leg in legs) setbacks.Add(RoadLeg.Trim(radius+4,leg.Length));
            if(legs.Count<2 || (legs.Count==2 && legs[0].Path.Kind==legs[1].Path.Kind)) return true;
            while(true)
            {
                mouths.Clear();
                for(int i=0;i<legs.Count;i++)
                    mouths.Add(new RoadMouth(legs[i],centre,setbacks[i],i));
                mouths.Sort((a,b)=>a.Angle.CompareTo(b.Angle));
                bool clear=true;
                for(int i=0;i<mouths.Count;i++)
                {
                    var a=mouths[i];
                    var b=mouths[(i+1)%mouths.Count];
                    if(Clearance(centre,a,b)) continue;
                    if(!(Extend(a.Index) | Extend(b.Index))) return false;
                    clear=false;
                }
                if(clear)
                {
                    for(int i=0;i<legs.Count;i++)
                    {
                        var leg=legs[i];
                        float end=leg.Start+Math.Sign(leg.End-leg.Start)*(setbacks[i]+4);
                        if(leg.Path.BridgeLength(Math.Min(leg.Start,end),Math.Max(leg.Start,end))>0) return false;
                    }
                    return true;
                }
            }

            bool Extend(int index)
            {
                float next=RoadLeg.Trim(Math.Min(radius*4+4,setbacks[index]+2),legs[index].Length);
                if(next<=setbacks[index]) return false;
                setbacks[index]=next;
                return true;
            }
        }

        static float Cross(V a,V b) => a.X*b.Y-a.Y*b.X;

        static bool Clearance(V centre,RoadMouth a,RoadMouth b)
        {
            V p=a.Side(1),inner=a.Side(.74f);
            int steps=a.Steps(b,centre);
            for(int k=1;k<=steps;k++)
            {
                float t=k/(float)steps;
                V q=a.Corner(b,centre,1,t),curb=a.Corner(b,centre,.74f,t);
                if(Cross(p-centre,q-centre)<=.001f || Cross(inner-p,curb-p)>=-.001f ||
                    Cross(curb-p,q-p)>=-.001f) return false;
                p=q;
                inner=curb;
            }
            return true;
        }
    }
}
