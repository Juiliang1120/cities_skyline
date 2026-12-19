using System;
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
        public bool HasTarget => removal!=null;
        public bool Snapped { get; private set; }
        public RoadError Error { get; private set; }
        public int Level { get; private set; }
        public float Degrees { get; private set; }
        public bool Visible { get; private set; }
        V? start,handle;
        V axis, current;
        RoadPath removal;
        readonly RoadMesh committed, ghost;
        readonly Landscape land;
        readonly RegionMap map;
        public RoadTool(Transform parent,RegionMap region,Landscape terrain)
        {
            map=region; land=terrain;
            Network=new RoadNetwork(map.Height);
            committed=new RoadMesh(parent,map,false);
            ghost=new RoadMesh(parent,map,true);
        }

        public void Hide()
        {
            if(Visible) ghost.Clear();
            Visible=false; removal=null; Snapped=false;
        }

        public void Cancel()
        {
            start=handle=null;
            Hide(); Error=RoadError.None;
        }

        void Changed()
        {
            Cancel();
            land.ClearRightsOfWay(Network);
            Redraw();
        }

        void Redraw()
        {
            committed.Shape.Render(Network,Overlay);
            committed.Upload();
        }

        public bool Command(string id)
        {
            switch(id)
            {
                case "road":
                    Active=Demolish||!Active; Demolish=false; Cancel(); break;
                case "demo":
                    Demolish=!Demolish; Active=Demolish; Cancel(); break;
                case "road0": case "road1": case "road2": case "road3":
                    Kind=(RoadKind)(id[4]-'0'); break;
                case "straight": case "curve": Curve=id=="curve"; handle=null; break;
                case "snap": Snap=!Snap; break;
                case "angle": Angle=!Angle; break;
                case "grid": Grid=!Grid; break;
                case "raise": Level=Math.Min(12,Level+3); break;
                case "lower": Level=Math.Max(0,Level-3); break;
                case "network": Overlay=!Overlay; Redraw(); break;
                case "undo": if(Network.Undo()) Changed(); else Cancel(); break;
                case "escape":
                    if(!Active) return false;
                    if(handle.HasValue) handle=null;
                    else if(Drawing) Cancel();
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
            var road=Network.Nearest(raw,Demolish?Math.Max(tolerance,16):tolerance,
                out V nearest,out V tangent,!Demolish);
            if(Demolish)
            {
                if(road!=null && V.Distance(nearest,raw)>road.Spec.Width*.5f+2) road=null;
                if(click && road!=null) { Network.Remove(road); Changed(); return; }
                if(Visible && removal==road) return;
                ghost.Clear(); removal=road; Visible=true;
                if(road!=null) { ghost.Shape.Preview(road,true); ghost.Upload(); }
                return;
            }
            bool snapped=Snap && road!=null && !NeedsHandle;
            V p=snapped?nearest:Grid?RoadNetwork.Grid(raw):raw;
            if (!snapped && start.HasValue && Angle && !handle.HasValue && !Grid)
                p=RoadNetwork.Angle(start.Value,p,axis);
            if(!click && Visible && Snapped==snapped && V.DistanceSquared(current,p)<.0025f) return;
            current=p; Snapped=snapped; Visible=true;
            var shape=ghost.Shape;
            shape.Clear();
            Error=map.Height(p.X,p.Y)<=0 ? RoadError.Water : RoadError.None;
            if(!Drawing)
            {
                if(click && Error==RoadError.None)
                {
                    start=p; axis=snapped?tangent:V.UnitX;
                    if(snapped) Level=road.Level;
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
                    if(click && Error==RoadError.None){ Changed(); return; }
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

        public void Dispose() { committed.Dispose(); ghost.Dispose(); }
    }
}
