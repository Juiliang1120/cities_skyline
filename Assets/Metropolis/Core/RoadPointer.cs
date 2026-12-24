using System;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Resolve each candidate against the original cursor. In particular an
    // angle adjustment cannot pull the cursor into another snap zone.
    public readonly struct RoadPointer
    {
        readonly V raw;
        readonly float radius;
        readonly int level;
        readonly Func<V,int,float> pixels;

        public RoadPointer(V raw,float radius,int level,Func<V,int,float> pixels=null)
        {
            this.raw=raw; this.radius=radius; this.level=level; this.pixels=pixels;
        }

        bool Close(V p,int height,float fraction) =>
            V.DistanceSquared(raw,p)<=radius*radius*fraction*fraction &&
            (pixels==null || pixels(p,height)<=10*fraction);

        public bool TryRoad(RoadNetwork network,bool drawing,out RoadPath road,out V hit,out V tangent)
        {
            // Outside the small node zone prefer the centreline under the cursor.
            road=network.Nearest(raw,radius,out hit,out tangent);
            if(road!=null && !Close(hit,drawing?level:road.Level,.7f))
                road=network.Nearest(raw,radius,out hit,out tangent,false);
            if(road!=null && Close(hit,drawing?level:road.Level,1)) return true;
            road=null;
            return false;
        }

        public V Resolve(RoadNetwork network,V? start,V axis,bool control,bool snap,bool grid,
            bool angle,bool boundary,out RoadPath road,out V tangent,out bool snapped)
        {
            road=null; tangent=V.UnitX; snapped=false;
            if(control) return grid ? RoadNetwork.Grid(raw) : raw;
            if(snap && TryRoad(network,start.HasValue,out road,out var hit,out tangent))
            {
                snapped=true;
                return hit;
            }
            V point=grid ? RoadNetwork.Grid(raw) : raw;
            if(snap && boundary)
            {
                V edge=RoadNetwork.SnapBoundary(point);
                if((Math.Abs(edge.X)==RegionMap.Limit || Math.Abs(edge.Y)==RegionMap.Limit)
                    && Close(edge,level,1))
                {
                    snapped=true;
                    return edge;
                }
            }
            if(angle && start.HasValue && !grid)
            {
                V aligned=RoadNetwork.Angle(start.Value,raw,axis);
                if(Close(aligned,level,.5f)) return aligned;
            }
            return point;
        }
    }
}
