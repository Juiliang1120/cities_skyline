using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Render-only strip of consecutive roads. The graph retains its individual
    // edges, centreline samples and costs for snapping, demolition and undo.
    internal sealed class RoadRibbon
    {
        internal readonly struct Section
        {
            public readonly V Centre, Across;
            readonly V negative;
            public readonly DeckSample Deck;
            public Section(V centre,V across,DeckSample deck) : this(centre,across,across,deck) { }
            public Section(V centre,V positive,V negative,DeckSample deck)
            { Centre=centre; Across=positive; this.negative=negative; Deck=deck; }
            public V Offset(float side) => Centre+(side<0 ? negative : Across)*side;
            public static Section Lerp(Section a,Section b,float t) =>
                new Section(V.Lerp(a.Centre,b.Centre,t),V.Lerp(a.Across,b.Across,t),V.Lerp(a.negative,b.negative,t),
                    DeckSample.Lerp(a.Deck,b.Deck,t));
        }

        readonly List<float> distances=new List<float>();
        readonly List<Section> sections=new List<Section>();
        int firstEnd, lastStart;
        bool firstIsTerminal;
        public float Length => distances.Count==0 ? 0 : distances[distances.Count-1];
        public bool HasBridge { get; private set; }
        public int Count => sections.Count;
        public Section this[int index] => sections[index];
        public float Distance(int index) => distances[index];

        public void Clear()
        {
            HasBridge=false;
            sections.Clear();
            distances.Clear();
        }

        public void Append(RoadPath path,float start,float end,bool terminalStart=false,bool terminalEnd=false)
        {
            float length=Math.Abs(end-start), origin=Length;
            HasBridge|=path.Bridges.Count>0;
            int steps=Math.Max(4,(int)Math.Ceiling(length/2));
            int seam=Count-1, previous=lastStart;
            var incoming=seam<0 ? default : sections[seam];
            if(seam>=0)
            {
                // Keep exactly one station at the shared node, even for reversed edges.
                sections.RemoveAt(seam);
                distances.RemoveAt(seam);
            }
            lastStart=Count;
            for(int i=0;i<=steps;i++)
            {
                float d=i==steps ? end : start+(end-start)*i/steps;
                V tangent=path.Tangent(d)*(end>start ? 1 : -1);
                sections.Add(new Section(path.At(d),new V(-tangent.Y,tangent.X),path.DeckAt(d)));
                distances.Add(origin+length*i/steps);
            }
            if(seam<0)
            {
                firstEnd=Count-1;
                firstIsTerminal=terminalStart;
            }
            else
            {
                // Interior legs reserve half their rows for each bend. At
                // a dead end the whole leg can absorb the corner offset.
                int begin=previous==0 && firstIsTerminal ? 0 : seam-(seam-previous)/2;
                Join(begin,seam,incoming,seam,seam+(terminalEnd ? steps : steps/2),path.Spec.Width*.5f);
            }
        }

        public void Close(float halfWidth) =>
            Join(Count-1-(Count-1-lastStart)/2,Count-1,sections[Count-1],0,firstEnd/2,halfWidth);

        // Both sides of a bend use one bisecting cross-section. Spread its
        // longitudinal offset over nearby samples so the inner curb cannot
        // fold back on itself at a short or sharp turn.
        void Join(int begin,int left,Section a,int right,int end,float halfWidth)
        {
            Section b=sections[right];
            V bisector=a.Across+b.Across;
            if(bisector.LengthSquared()<.000001f) bisector=a.Across;
            bisector=V.Normalize(bisector);
            float cos=Math.Clamp(V.Dot(bisector,a.Across),.001f,1);
            float tan=MathF.Sqrt(Math.Max(0,1-cos*cos))/cos;
            float offset=halfWidth*tan;
            float available=Math.Min(distances[left]-distances[begin],distances[end]-distances[right]);
            float reach=Math.Min(Math.Max(halfWidth*1.5f,offset*1.5f),available);
            float width=1;
            if(offset>=.99f*reach)
            {
                // Unwind the shear before widening the curb again. The
                // penultimate row on each leg must already be perpendicular.
                reach=Math.Min(distances[left]-distances[begin+1],distances[end-1]-distances[right]);
                width=.95f*reach/offset;
            }
            V across=bisector*(width/cos);
            // Beyond a right angle the outside miter grows without bound.
            // Sweep only the outer half around the node. The inner half still
            // meets the opposite curb and lane centres stay on the original path.
            int outside=V.Dot(a.Across,b.Across)>=-.001f ? 0 :
                (a.Across.X*b.Across.Y>a.Across.Y*b.Across.X ? -1 : 1);
            V centre=(a.Centre+b.Centre)*.5f;
            if(outside!=0 && width==1)
            {
                float side=-outside*halfWidth;
                V p=At(distances[left]-reach).Offset(side)-centre;
                V q=At(distances[right]+reach).Offset(side)-centre;
                V axis=V.Normalize(p)+V.Normalize(q);
                if(axis.LengthSquared()>.001f) across=V.Normalize(axis)*(Math.Sign(side)/cos);
            }
            sections[left]=sections[right]=Profile(centre,across,bisector,outside,a.Deck);
            Blend(left,begin,-1,a.Across,across,reach,width,outside,halfWidth);
            Blend(right,end,1,b.Across,across,reach,width,outside,halfWidth);
        }

        static Section Profile(V p,V inner,V outer,int outside,DeckSample deck) =>
            new Section(p,outside>0 ? outer : inner,outside<0 ? outer : inner,deck);

        void Blend(int index,int stop,int step,V normal,V across,float reach,float width,int outside,float halfWidth)
        {
            V shear=across-normal*width;
            // A very long opposite leg must recover its full width locally.
            float available=Math.Min(Math.Abs(distances[stop]-distances[index]),reach*2+2);
            V joint=sections[index].Centre;
            float side=-outside*halfWidth;
            var finish=outside==0 ? default : At(distances[index]+step*reach);
            for(int i=index+step;i!=stop;i+=step)
            {
                float d=Math.Abs(distances[index]-distances[i]);
                if(d>=available || (width==1 && d>=reach)) break;
                var row=sections[i];
                float unwind=Math.Max(0,1-d/reach);
                float taper=width==1 ? 0 : (width-1)*Math.Min(1,(available-d)/(available-reach));
                V inner=row.Across+shear*unwind+normal*taper;
                V outer=row.Across;
                if(outside!=0)
                {
                    // Interpolate the curb in world space. Adding the shear
                    // to a rotating normal can reverse a row on a curved leg.
                    if(width==1 && d<reach)
                        inner=(V.Lerp(joint+across*side,finish.Offset(side),d/reach)-row.Centre)/side;
                    if(d<halfWidth)
                    {
                        float t=1-d/halfWidth;
                        outer=V.Normalize(V.Lerp(outer,(sections[index].Offset(outside)-joint)*outside,t))+(row.Centre-joint)*(t/side);
                    }
                }
                sections[i]=Profile(row.Centre,inner,outer,outside,row.Deck);
            }
        }

        public int Next(float d)
        {
            int index=distances.BinarySearch(d);
            return index<0 ? ~index : index+1;
        }

        public Section At(float d)
        {
            if(d<=0) return sections[0];
            if(d>=Length) return sections[Count-1];
            int i=Next(d);
            float t=(d-distances[i-1])/(distances[i]-distances[i-1]);
            return Section.Lerp(sections[i-1],sections[i],t);
        }
    }
}
