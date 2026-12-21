using System;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public static class TrafficExample
    {
        // The same paid builds and terrain checks run in the Player and the regression suite.
        public static void Build(RoadNetwork network,Action changed=null)
        {
            var path=new RoadPath();
            void Add(RoadKind kind,V start,V end,V? bend=null)
            {
                path.Trace(start,bend,end,kind,0);
                var result=network.Build(path);
                if(result!=RoadError.None) throw new InvalidOperationException($"Traffic example {kind}: {result}");
                changed?.Invoke();
            }
            Add(RoadKind.Boulevard,new V(170,-130),new V(550,-130));
            Add(RoadKind.Street,new V(270,-290),new V(270,30));
            Add(RoadKind.Avenue,new V(440,30),new V(440,-290));
            Add(RoadKind.Alley,new V(270,-224),new V(440,-224),new V(352,-262));
            Add(RoadKind.Boulevard,new V(550,-130),new V(RegionMap.Limit,-130));
            Add(RoadKind.Street,new V(270,30),new V(270,RegionMap.Limit));
            Add(RoadKind.Avenue,new V(440,30),new V(440,RegionMap.Limit));
        }
    }
}
