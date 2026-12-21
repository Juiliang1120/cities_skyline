using System;
using System.Collections.Generic;
using UnityEngine;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    internal sealed class RoadTool : IDisposable
    {
        public readonly RoadNetwork Network;
        public readonly RoadPath Preview=new RoadPath();
        public RoadKind Kind { get; private set; } = RoadKind.Street;
        public bool Active { get; private set; }
        public bool Demolish { get; private set; }
        public bool Curve { get; private set; }
        public bool Snap { get; private set; }=true;
        public bool Grid { get; private set; }
        public bool Angle { get; private set; }=true;
        public bool Overlay { get; private set; }
        public bool Drawing => start.HasValue;
        public bool NeedsHandle => Drawing && Curve && !handle.HasValue;
        public bool Continuous { get; private set; }=true;
        public bool Upgrading { get; private set; }
        public bool HasTarget => target.Path!=null;
        public int Difference => HasTarget ? target.UpgradeCost(Kind) : 0;
        public float TargetLength => target.Length;
        public bool Snapped { get; private set; }
        public RoadError Error { get; private set; }
        public int Level { get; private set; }
        public float Degrees { get; private set; }
        public bool Visible { get; private set; }
        public bool AtStart { get; private set; }
        V? start,handle;
        V axis, current;
        RoadEdge target;
        readonly Transform host;
        readonly RoadGeometry renderer;
        readonly Dictionary<int,RoadMesh> batches=new Dictionary<int,RoadMesh>();
        readonly RoadMesh ghost;
        bool fullDraw;
        readonly Landscape land;
        readonly RegionMap map;
        readonly RoadMesh boundary;
        public RoadTool(Transform parent,RegionMap region,Landscape terrain,bool boundarySnap=false)
        {
            map=region; land=terrain;
            Network=new RoadNetwork(map.NaturalHeight);
            host=parent; renderer=new RoadGeometry(map);
            ghost=new RoadMesh(parent,map,true);
            if(boundarySnap) boundary=new RoadMesh(parent,map,false);
        }

        public void Hide()
        {
            if(Visible) ghost.Clear();
            Visible=false; target=default; Snapped=AtStart=false;
        }

        public void Cancel()
        {
            start=handle=null;
            Hide(); Error=RoadError.None;
        }

        public void BuildTrafficExample() => TrafficExample.Build(Network,Changed);

        void Changed()
        {
            Cancel();
            land.ClearRightsOfWay(Network);
            if(boundary!=null)
            {
                boundary.Shape.Clear();
                boundary.Shape.MapBoundary();
                boundary.Upload();
            }
            Redraw();
        }

        RoadGeometry Destination(int key)
        {
            if(!fullDraw && !Network.DirtyBatches.Contains(key)) return null;
            if(!batches.TryGetValue(key,out var batch))
                batches.Add(key,batch=new RoadMesh(host,map,false));
            return batch.Shape;
        }

        void Redraw(bool all=false)
        {
            fullDraw=all;
            foreach(var pair in batches)
                if(all || Network.DirtyBatches.Contains(pair.Key)) pair.Value.Shape.Clear();
            renderer.RenderBatches(Network,Overlay,Destination);
            foreach(var pair in batches)
                if(all || Network.DirtyBatches.Contains(pair.Key)) pair.Value.Upload();
        }

        public bool Command(string id)
        {
            switch(id)
            {
                case "road":
                    Active=Demolish||!Active; Demolish=Upgrading=false; Cancel(); break;
                case "demo":
                    Upgrading=false; Demolish=!Demolish; Active=Demolish; Cancel(); break;
                case "road0": case "road1": case "road2": case "road3":
                    Kind=(RoadKind)(id[4]-'0'); break;
                case "straight": case "curve": Upgrading=false; Curve=id=="curve"; handle=null; break;
                case "chain": Continuous=!Continuous; if(!Continuous) Cancel(); break;
                case "upgrade": Upgrading=!Upgrading; Cancel(); break;
                case "snap": Snap=!Snap; break;
                case "angle": Angle=!Angle; break;
                case "grid": Grid=!Grid; break;
                case "raise": Level=Math.Min(12,Level+3); break;
                case "lower": Level=Math.Max(0,Level-3); break;
                case "network": Overlay=!Overlay; Redraw(true); break;
                case "undo": if(Network.Undo()) Changed(); else Cancel(); break;
                case "redo": if(Network.Redo()) Changed(); else Cancel(); break;
                case "escape":
                    if(!Active) return false;
                    if(handle.HasValue) handle=null;
                    else if(Drawing) Cancel();
                    else if(Upgrading) { Upgrading=false; Cancel(); }
                    else { Active=Demolish=false; Cancel(); }
                    break;
                default: return false;
            }
            Hide();
            return true;
        }

        public void Point(Vector3 hit,float tolerance,bool click)
        {
            if(!Active) return;
            V raw=new V(hit.x,hit.z);
            if(Demolish || Upgrading)
            {
                bool hitRoad=Network.PickEdge(raw,out var edge);
                if(!click && Visible && edge.Path==target.Path && edge.Start==target.Start) return;
                ghost.Clear(); target=edge; Visible=true; Error=RoadError.None;
                if(!hitRoad) return;
                if(Upgrading) Error=Network.Upgrade(edge,Kind,click);
                if(click && (Demolish ? Network.Remove(edge) : Error==RoadError.None))
                {
                    Changed();
                    return;
                }
                var preview=Upgrading ? edge.Path.Slice(edge.Start,edge.End,Kind) : edge.Segment;
                ghost.Shape.Preview(preview,Demolish || Error!=RoadError.None,true);
                ghost.Upload();
                return;
            }
            var road=Network.Nearest(raw,tolerance,out V nearest,out V tangent);
            bool snapped=Snap && road!=null && !NeedsHandle;
            bool onRoad=snapped;
            V p=snapped?nearest:Grid?RoadNetwork.Grid(raw):raw;
            if (!snapped && start.HasValue && Angle && !handle.HasValue && !Grid)
                p=RoadNetwork.Angle(start.Value,p,axis);
            if(boundary!=null && Snap && !onRoad && !NeedsHandle)
            {
                p=RoadNetwork.SnapBoundary(p);
                snapped=Math.Abs(p.X)==RegionMap.Limit || Math.Abs(p.Y)==RegionMap.Limit;
            }
            if(!click && Visible && Snapped==snapped && V.DistanceSquared(current,p)<.0025f) return;
            current=p; Snapped=snapped; Visible=true;
            var shape=ghost.Shape;
            shape.Clear();
            Error=map.Height(p.X,p.Y)<=0 ? RoadError.Water : RoadError.None;
            // A completed chain rests on its own snapped endpoint. Keep the
            // anchor visible without reporting a zero-length construction error.
            AtStart=Drawing && !handle.HasValue && V.DistanceSquared(start.Value,p)<.0025f;
            if(AtStart)
            {
                Error=RoadError.None;
                shape.Ring(p,Level,tolerance*.72f,0x98ffce);
                ghost.Upload();
                return;
            }
            if(!Drawing)
            {
                if(click && Error==RoadError.None)
                {
                    start=p; axis=onRoad?tangent:V.UnitX;
                    if(onRoad) Level=road.Level;
                    Hide(); return;
                }
            }
            else
            {
                V a=start.Value;
                V direction=(handle??p)-a;
                Degrees=MathF.Abs(MathF.Atan2(axis.X*direction.Y-axis.Y*direction.X,V.Dot(axis,direction))*180/MathF.PI);
                if(NeedsHandle)
                {
                    // A control point can be over water; only the actual carriageway must be legal.
                    Error=V.Distance(a,p)<4?RoadError.Short:RoadError.None;
                    if(click && Error==RoadError.None){ handle=p; Hide(); return; }
                    shape.Guide(a,p,Level);
                }
                else
                {
                    Preview.Trace(a,handle,p,Kind,Level);
                    Error=click?Network.Build(Preview):Network.Check(Preview);
                    if(click && Error==RoadError.None)
                    {
                        Changed();
                        if(Continuous)
                        {
                            start=p;
                            axis=Preview.Tangent(Preview.Length);
                        }
                        return;
                    }
                    shape.Preview(Preview,Error!=RoadError.None);
                    if(handle.HasValue)
                    {
                        shape.Guide(a,handle.Value,Level);
                        shape.Guide(handle.Value,p,Level);
                        shape.Ring(handle.Value,Level,tolerance*.55f,0xffffff);
                    }
                }
                shape.Ring(a,Level,tolerance*.66f,0xc3f4ff);
            }
            shape.Ring(p,Level,tolerance*.72f,Error!=RoadError.None?0xff7769:snapped?0x98ffce:0xc3f4ff);
            if(snapped) shape.Ring(p,Level,tolerance*.45f,0xffffff);
            ghost.Upload();
        }

        public void Dispose()
        {
            foreach(var batch in batches.Values) batch.Dispose();
            batches.Clear(); ghost.Dispose(); boundary?.Dispose();
        }
    }
}
