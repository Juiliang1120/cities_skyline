using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Arc 2*i follows edge i, 2*i+1 runs against the original drawing direction.
    public sealed class TrafficRoutes
    {
        internal readonly struct Lane
        {
            public readonly RoadEdge Edge;
            public readonly int From, To, Next;
            public readonly float Speed, Entry, Exit;
            public bool Continuous => Exit==Edge.Length;
            readonly bool reversed;

            public Lane(RoadEdge edge, bool reverse, int from, int to, int next, bool[] seamless)
            {
                Edge=edge; reversed=reverse; From=from; To=to; Next=next;
                Speed=edge.Path.Spec.Speed/3.6f;
                Entry=seamless[from]?0:Trim(edge,reverse?edge.To:edge.From);
                Exit=seamless[to]?edge.Length:edge.Length-Trim(edge,reverse?edge.From:edge.To);
            }

            // Setback + crossing + half the body + clearance before the stop.
            static float Trim(RoadEdge edge,RoadNode node)
            {
                if(node.Degree<3) return Math.Min(edge.Length*.42f,node.Degree==1 ? 2.3f : node.Radius+4);
                float available=edge.Length-edge.Trim(edge.From)-edge.Trim(edge.To);
                return edge.Trim(node)+Math.Min(6,available*.42f);
            }

            public float Station(float distance) => reversed ? Edge.End-distance : Edge.Start+distance;

            public V Sample(float distance,out V forward)
            {
                var path=Edge.Path;
                float s=Station(distance);
                forward=path.Tangent(s)*(reversed?-1:1);
                float offset=path.Kind switch {
                    RoadKind.Alley=>1.4f, RoadKind.Street=>2.8f,
                    RoadKind.Avenue=>2.2f, _=>4.5f
                };
                return path.At(s)+new V(forward.Y,-forward.X)*offset;
            }
        }

        internal readonly Lane[] Lanes;
        readonly int[] first, previous, heap, slot;
        readonly float[] time;
        int count;
        public int NodeCount => first.Length;

        public TrafficRoutes(RoadNetwork network)
        {
            int n=network.Nodes.Count;
            first=new int[n]; previous=new int[n]; heap=new int[n]; slot=new int[n];
            time=new float[n];
            var ids=new Dictionary<RoadNode,int>(n);
            for(int i=0;i<n;i++) { ids.Add(network.Nodes[i],i); first[i]=-1; }
            var seamless=new bool[n];
            for(int i=0;i<n;i++)
            {
                var node=network.Nodes[i];
                if(node.Degree!=2) continue;
                var links=network.Incident(node);
                var a=network.Edges[links[0]];
                var b=network.Edges[links[1]];
                // Two nearly collinear pieces share a lane, even when drawn backwards.
                V Outward(RoadEdge edge) => edge.From==node ? edge.Path.Tangent(edge.Start) : -edge.Path.Tangent(edge.End);
                seamless[i]=a.Path.Kind==b.Path.Kind && V.Dot(Outward(a),Outward(b))<-.9999f;
            }
            Lanes=new Lane[network.Edges.Count*2];
            for(int i=0;i<Lanes.Length;i++)
            {
                var edge=network.Edges[i/2];
                bool reverse=(i&1)!=0;
                int from=ids[reverse?edge.To:edge.From], to=ids[reverse?edge.From:edge.To];
                Lanes[i]=new Lane(edge,reverse,from,to,first[from],seamless);
                first[from]=i;
            }
        }

        // Indexed min heap. Equal travel times retain a deterministic node order.
        bool Less(int a,int b) => time[a]<time[b] || (time[a]==time[b] && a<b);
        void Put(int at,int node) { heap[at]=node; slot[node]=at; }
        void Offer(int node)
        {
            int i=slot[node]<0 ? count++ : slot[node];
            while(i>0 && Less(node,heap[(i-1)/2]))
            {
                Put(i,heap[(i-1)/2]); i=(i-1)/2;
            }
            Put(i,node);
        }
        int Take()
        {
            int top=heap[0], last=heap[--count], i=0;
            while(i*2+1<count)
            {
                int k=i*2+1;
                if(k+1<count && Less(heap[k+1],heap[k])) k++;
                if(!Less(heap[k],last)) break;
                Put(i,heap[k]); i=k;
            }
            if(count>0) Put(i,last);
            slot[top]=-1;
            return top;
        }

        // Returns a count, zero for no trip. Caller owns the route buffer.
        public int Find(int from,int to,Span<int> route)
        {
            if((uint)from>=NodeCount || (uint)to>=NodeCount || from==to) return 0;
            count=0;
            for(int i=0;i<NodeCount;i++) { slot[i]=-1; time[i]=float.PositiveInfinity; }
            time[from]=0;
            Offer(from);
            while(count>0)
            {
                int node=Take();
                if(node==to)
                {
                    int length=0;
                    while(node!=from)
                    {
                        int arc=previous[node];
                        route[length++]=arc;
                        node=Lanes[arc].From;
                    }
                    route.Slice(0,length).Reverse();
                    return length;
                }
                for(int i=first[node];i>=0;i=Lanes[i].Next)
                {
                    ref readonly var lane=ref Lanes[i];
                    float arrival=time[node]+lane.Edge.Length/lane.Speed;
                    if(arrival>=time[lane.To]) continue;
                    time[lane.To]=arrival;
                    previous[lane.To]=i;
                    Offer(lane.To);
                }
            }
            return 0;
        }

        // Only a road terminating on the playable boundary can admit outside traffic.
        public static bool IsEntrance(RoadNode node) => node.Degree==1 &&
            (Math.Abs(node.Point.X)==RegionMap.Limit || Math.Abs(node.Point.Y)==RegionMap.Limit);

        internal readonly struct TripGroup
        {
            public readonly int[] Entrances, Destinations;
            public TripGroup(List<int> entrances,List<int> inland)
            {
                Entrances=entrances.ToArray();
                // Until buildings provide destinations, allow a lone entrance to serve inland ends.
                Destinations=Entrances.Length==1 ? inland.ToArray() : Entrances;
            }
        }

        // Group reachable terminals once per road edit. Never fall back to junctions or loops.
        internal TripGroup[] TripStops(RoadNetwork network)
        {
            var groups=new List<TripGroup>();
            var seen=new bool[NodeCount];
            for(int i=0;i<NodeCount;i++)
            {
                if(seen[i]) continue;
                int end=1; heap[0]=i; seen[i]=true;
                var entrances=new List<int>();
                var inland=new List<int>();
                for(int j=0;j<end;j++)
                {
                    int node=heap[j];
                    if(IsEntrance(network.Nodes[node])) entrances.Add(node);
                    else if(network.Nodes[node].Degree==1) inland.Add(node);
                    for(int arc=first[node];arc>=0;arc=Lanes[arc].Next)
                    {
                        int next=Lanes[arc].To;
                        if(seen[next]) continue;
                        seen[next]=true; heap[end++]=next;
                    }
                }
                if(entrances.Count==0 || entrances.Count+inland.Count<2) continue;
                entrances.Sort();
                groups.Add(new TripGroup(entrances,inland));
            }
            return groups.ToArray();
        }
    }
}
