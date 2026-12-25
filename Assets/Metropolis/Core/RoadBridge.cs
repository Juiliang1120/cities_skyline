using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Stations are measured on the original centreline, independent of draw direction.
    public readonly struct BridgeSpan
    {
        public readonly float Start, End;
        readonly float from, to, rise;
        internal BridgeSpan(float start,float end,float from,float to,float rise)
        { Start=start; End=end; this.from=from; this.to=to; this.rise=rise; }

        internal BridgeSpan Shift(float d) => new BridgeSpan(Start+d,End+d,from,to,rise);
        internal DeckSample Sample(float s)
        {
            float t=(s-Start)/(End-Start);
            float y=from+(to-from)*t+4*rise*t*(1-t);
            // Blend the transverse slope into the graded road at each abutment.
            return new DeckSample(y,Math.Min(1,Math.Min(s-Start,End-s)/10));
        }
    }

    public readonly struct DeckSample
    {
        public readonly float Height, Weight;
        internal DeckSample(float height,float weight) { Height=height; Weight=weight; }
        public float Surface(float ground) => ground+(Height-ground)*Weight;
        internal static DeckSample Lerp(DeckSample a,DeckSample b,float t) =>
            new DeckSample(a.Weight==0 ? b.Height : b.Weight==0 ? a.Height : a.Height+(b.Height-a.Height)*t,
                a.Weight+(b.Weight-a.Weight)*t);
    }

    // Scratch space is shared by successive previews, never by committed paths.
    internal sealed class BridgePlanner
    {
        readonly List<(float first,float last)> channels=new List<(float,float)>();
        readonly List<float> peaks=new List<float>();
        const float Approach=60, Clearance=6, MaxSlope=.16f;

        internal RoadError Plan(RoadPath path,Func<float,float,float> height)
        {
            channels.Clear();
            peaks.Clear();
            float half=path.Spec.Width*.5f;
            var pts=path.Points;
            V last=V.Zero;
            float previous=0;
            bool steep=false;
            for(int i=0;i<pts.Count;i++)
            {
                V p=pts[i], step=i==0?pts[1]-p:p-pts[i-1];
                V dir=V.Normalize(step);
                if(i>1 && (dir-last).Length()*half>step.Length()*.85f) return RoadError.Bend;
                last=dir;
                V right=new V(dir.Y,-dir.X);
                float peak=float.MinValue;
                bool wet=false;
                for(float offset=-half;offset<=half;offset+=2)
                {
                    V q=p+offset*right;
                    if(!(Math.Abs(q.X)<=RegionMap.Limit && Math.Abs(q.Y)<=RegionMap.Limit)) return RoadError.Bounds;
                    float h=height(q.X,q.Y);
                    wet|=h<=0;
                    peak=Math.Max(peak,h);
                }
                peaks.Add(peak);
                float y=height(p.X,p.Y);
                steep|=i>0 && Math.Abs(y-previous)>step.Length()*.35f;
                previous=y;
                if(!wet) continue;
                if(i==0 || i==pts.Count-1) return RoadError.Water;
                float s=path.Metres[i];
                int n=channels.Count;
                if(n>0 && s-channels[n-1].last<=2*Approach)
                    channels[n-1]=(channels[n-1].first,s);
                else channels.Add((s,s));
            }
            if(channels.Count==0) return steep ? RoadError.Grade : RoadError.None;

            foreach(var channel in channels)
            {
                // A fixed setback can put one abutment behind a levee. Try
                // nearer anchor rows on either bank before rejecting the span.
                bool fit=false;
                for(int total=0;total<=6 && !fit;total++)
                    for(int left=Math.Max(0,total-3);left<=Math.Min(3,total);left++)
                    {
                        float start=Math.Max(0,channel.first-Approach+left*12);
                        float end=Math.Min(path.Length,channel.last+Approach-(total-left)*12);
                        if(channel.first-start<12 || end-channel.last<12) continue;
                        if(!TrySpan(path,height,start,end,channel)) continue;
                        fit=true;
                        break;
                    }
                if(!fit) return RoadError.Approach;
            }
            if(steep)
                for(int i=1;i<pts.Count;i++)
                {
                    V a=pts[i-1],b=pts[i];
                    if(path.BridgeLength(path.Metres[i-1],path.Metres[i])>0) continue;
                    if(Math.Abs(height(a.X,a.Y)-height(b.X,b.Y))>V.Distance(a,b)*.35f) return RoadError.Grade;
                }
            return RoadError.None;
        }

        bool TrySpan(RoadPath path,Func<float,float,float> height,float start,float end,
            (float first,float last) channel)
        {
            V a=path.At(start), b=path.At(end);
            float from=height(a.X,a.Y), to=height(b.X,b.Y);
            if(from<=0 || to<=0) return false;
            // Fit the shallowest parabolic arch over the sampled water and banks.
            // Its steepest grade is at one of the two ends.
            float rise=0;
            for(int i=0;i<peaks.Count;i++)
            {
                float s=path.Metres[i];
                if(s<start+10) continue;
                if(s>end-10) break;
                float floor=peaks[i];
                if(s>=channel.first && s<=channel.last) floor=Math.Max(floor,Clearance);
                float t=(s-start)/(end-start);
                rise=Math.Max(rise,(floor-(from+(to-from)*t))/(4*t*(1-t)));
            }
            if(Math.Abs(to-from)+4*rise>MaxSlope*(end-start)) return false;
            path.Spans.Add(new BridgeSpan(start,end,from,to,rise));
            return true;
        }
    }
}
