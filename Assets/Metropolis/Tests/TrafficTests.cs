using NUnit.Framework;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation.Tests
{
    public sealed class TrafficTests
    {
        const int Limit=RegionMap.Limit;
        static RoadNetwork Flat() => new RoadNetwork((x,z)=>10);
        static void Add(RoadNetwork graph,V a,V b,RoadKind kind=RoadKind.Street,V? bend=null,int level=0)
        {
            var path=new RoadPath();
            path.Trace(a,bend,b,kind,level);
            Assert.AreEqual(RoadError.None,graph.Build(path));
        }

        static TrafficSimulation Manual(RoadNetwork graph)
        {
            var flow=new TrafficSimulation(graph);
            flow.SetDemand(TrafficDemand.Off);
            return flow;
        }

        static void Run(TrafficSimulation flow,int ticks)
        {
            for(int i=0;i<ticks;i++) flow.Step();
        }

        [Test]
        public void FasterDetourWinsInBothDirections()
        {
            var net=Flat();
            V a=V.Zero,b=new V(200,0),c=new V(100,80);
            Add(net,a,b,RoadKind.Alley);
            Add(net,a,c,RoadKind.Avenue);
            Add(net,b,c,RoadKind.Avenue);
            var graph=new TrafficRoutes(net);
            var path=new int[3];
            Assert.AreEqual(2,graph.Find(0,1,path));
            Assert.AreEqual(2,path[0]); Assert.AreEqual(5,path[1]);
            Assert.AreEqual(2,graph.Find(1,0,path));
            Assert.AreEqual(4,path[0]); Assert.AreEqual(3,path[1]);
        }

        [Test]
        public void DisconnectedStopsNeverCreateAnInvalidTrip()
        {
            var net=Flat();
            var flow=new TrafficSimulation(net);
            Run(flow,60);
            Assert.IsFalse(flow.HasRoutes);
            Add(net,new V(-Limit,0),new V(-Limit+100,0));
            Add(net,new V(0,200),new V(100,200));
            Assert.IsFalse(flow.Dispatch(0,2));
            Assert.IsFalse(flow.Dispatch(0,0));
            Assert.IsFalse(flow.Dispatch(1,0));
            Assert.IsFalse(flow.Dispatch(2,3));
            Assert.AreEqual(0,flow.Count);
            Assert.AreEqual(1,flow.EntranceCount);
            for(int i=0;i<900;i++)
            {
                flow.Step();
                for(int j=0;j<TrafficSimulation.Capacity;j++)
                    if(flow.TryPose(j,1,out var pose))
                    {
                        Assert.Less(pose.Position.X,-Limit+100);
                        Assert.Greater(pose.Forward.X,0);
                    }
            }
            Assert.GreaterOrEqual(flow.Completed,2);
        }

        [TestCase(1,0,RoadKind.Alley)]
        [TestCase(-1,0,RoadKind.Street)]
        [TestCase(0,1,RoadKind.Avenue)]
        [TestCase(0,-1,RoadKind.Boulevard)]
        public void ReverseDrawnApproachOnlyAdmitsTrafficAtTheBoundary(int x,int z,RoadKind kind)
        {
            var net=Flat();
            V outward=new V(x,z);
            Add(net,outward*(Limit-100),outward*(Limit-1),kind);
            var flow=new TrafficSimulation(net);
            flow.SetDemand(TrafficDemand.Heavy);
            Run(flow,1200);
            Assert.IsFalse(flow.HasRoutes);
            Assert.AreEqual(0,flow.Count+flow.Completed);
            Assert.IsFalse(flow.Dispatch(1,0));
            Assert.AreEqual(outward*(Limit-9),RoadNetwork.SnapBoundary(outward*(Limit-9)));
            V edge=RoadNetwork.SnapBoundary(outward*(Limit-5));
            Assert.AreEqual(outward*Limit,edge);
            Assert.IsTrue(net.Undo());
            Add(net,outward*(Limit-100),edge,kind);
            flow.Step();
            Assert.IsTrue(flow.TryPose(0,0,out var car));
            Assert.AreEqual(Limit-2.3f,V.Dot(car.Position,outward),.001f);
            Assert.AreEqual(-outward,car.Forward);
        }

        [Test]
        public void CardinalSnapsAtFractionalCoordinatesStillRespectTheFullWidth()
        {
            var net=Flat();
            var path=new RoadPath();
            foreach(var axis in new[]{V.UnitX,V.UnitY,-V.UnitX,-V.UnitY})
            {
                V side=new V(axis.Y,-axis.X);
                for(int i=-500;i<500;i++)
                {
                    V a=axis*850+side*(i*1.7613f);
                    V b=RoadNetwork.SnapBoundary(RoadNetwork.Angle(a,a+axis*171,V.UnitX));
                    path.Trace(a,null,b,RoadKind.Boulevard,0);
                    Assert.AreEqual(RoadError.None,net.Check(path));
                    path.Trace(a,null,b+side*20,RoadKind.Boulevard,0);
                    Assert.AreEqual(RoadError.Bounds,net.Check(path));
                }
            }
        }

        [Test]
        public void RemovingLastEntranceStopsInlandTrafficUntilReconnected()
        {
            var net=Flat();
            Add(net,new V(800,0),new V(900,0));
            Add(net,new V(900,0),new V(Limit,0));
            var flow=new TrafficSimulation(net);
            flow.Step();
            Assert.AreEqual(1,flow.Count);
            Assert.IsTrue(net.Remove(net.Edges[1]));
            Run(flow,1800);
            Assert.AreEqual(1,net.Edges.Count);
            Assert.AreEqual(0,flow.EntranceCount);
            Assert.AreEqual(0,flow.Count+flow.Completed);
            Assert.IsTrue(net.Undo());
            flow.Step();
            Assert.IsTrue(flow.TryPose(0,0,out var car));
            Assert.Greater(car.Position.X,Limit-3);
            Assert.Less(car.Forward.X,0);
            Assert.IsTrue(net.Redo());
            Run(flow,1800);
            Assert.AreEqual(0,flow.Count+flow.Completed);
        }

        [TestCase(RoadKind.Alley)]
        [TestCase(RoadKind.Street)]
        [TestCase(RoadKind.Avenue)]
        [TestCase(RoadKind.Boulevard)]
        public void RightHandTrafficHonoursSpeedAndElevation(RoadKind kind)
        {
            var net=Flat();
            Add(net,new V(-Limit,0),new V(Limit,0),kind,null,6);
            var sim=Manual(net);
            Assert.IsTrue(sim.Dispatch(0,1)); Assert.IsTrue(sim.Dispatch(1,0));
            Run(sim,200);
            Assert.IsTrue(sim.TryPose(0,1,out var east));
            Assert.IsTrue(sim.TryPose(1,1,out var west));
            Assert.AreEqual(6,east.Level);
            Assert.AreEqual(RoadSpec.Get(kind).Speed,east.Speed*3.6f,.001);
            Assert.Less(east.Position.Y,0); Assert.Greater(west.Position.Y,0);
            Assert.AreEqual(-east.Position.Y,west.Position.Y,.001);
            Assert.Greater(east.Forward.X,0); Assert.Less(west.Forward.X,0);
        }

        [Test]
        public void FollowingDistanceSurvivesReuseOfDepartedSlot()
        {
            var net=Flat();
            Add(net,new V(-Limit,0),new V(-Limit+80,0));
            var sim=Manual(net);
            int launched=0;
            for(int i=0;i<1200;i++)
            {
                if(i%5==0 && sim.Dispatch(0,1)) launched++;
                sim.Step();
                for(int j=0;j<TrafficSimulation.Capacity;j++)
                {
                    if(!sim.TryPose(j,1,out var first)) continue;
                    for(int k=0;k<j;k++)
                        if(sim.TryPose(k,1,out var other))
                            Assert.GreaterOrEqual(V.Distance(first.Position,other.Position),TrafficSimulation.Spacing-.001f);
                }
            }
            Assert.Greater(launched,10);
            Run(sim,3000);
            Assert.AreEqual(launched,sim.Completed);
        }

        [Test]
        public void CrossingHoldsOneApproachThenReleasesBoth()
        {
            var net=Flat();
            V center=new V(80-Limit,80-Limit);
            Add(net,center-new V(80,0),center+new V(80,0));
            Add(net,center-new V(0,80),center+new V(0,80));
            var flow=Manual(net);
            Assert.IsTrue(flow.Dispatch(0,2)); Assert.IsTrue(flow.Dispatch(3,4));
            bool waited=false;
            for(int i=0;i<1200;i++)
            {
                flow.Step();
                if(flow.Queued>0)
                {
                    waited=true;
                    for(int id=0;id<2;id++)
                        if(flow.TryPose(id,1,out var car) && car.Speed<.5f)
                            Assert.Greater(System.Math.Max(System.Math.Abs(car.Position.X-center.X),System.Math.Abs(car.Position.Y-center.Y))-2.1f,
                                8+4+3,"Front bumper blocks crossing");
                }
                if(flow.TryPose(0,1,out var a) && flow.TryPose(1,1,out var b))
                    Assert.IsFalse(V.Distance(a.Position,center)<10 && V.Distance(b.Position,center)<10);
            }
            Assert.IsTrue(waited);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void ClosedLoopStaysEmptyAndCanBeReachedFromAnExternalRoad()
        {
            var net=Flat();
            V a=V.Zero,b=new V(100,0),c=new V(100,100),d=new V(0,100);
            Add(net,a,b); Add(net,c,b); Add(net,c,d); Add(net,d,a);
            var flow=new TrafficSimulation(net);
            Assert.IsFalse(flow.Dispatch(0,2));
            Run(flow,1500);
            Assert.IsFalse(flow.HasRoutes);
            Assert.AreEqual(0,flow.Completed+flow.Count);
            Add(net,new V(-Limit,0),a);
            flow.SetDemand(TrafficDemand.Off);
            Assert.IsTrue(flow.Dispatch(4,2));
            for(int i=0;i<4500;i++)
            {
                flow.Step();
                if(!flow.TryPose(0,0,out var p)) continue;
                flow.TryPose(0,1,out var q);
                Assert.Less(V.Distance(p.Position,q.Position),.55f);
                Assert.AreEqual(1,q.Forward.Length(),.001);
            }
            Assert.AreEqual(1,flow.Completed);
        }

        [Test]
        public void ReverseCurveFollowsSampledPath()
        {
            var net=Flat();
            V origin=new V(0,Limit-120);
            Add(net,origin,origin+new V(100,100),RoadKind.Street,origin+new V(100,0));
            Add(net,new V(100,Limit-20),new V(100,Limit));
            var flow=Manual(net);
            Assert.IsTrue(flow.Dispatch(2,0));
            for(int i=0;i<900;i++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var pose)) continue;
                net.Nearest(pose.Position,8,out var hit,out _,false);
                Assert.AreEqual(2.8f,V.Distance(hit,pose.Position),.03);
            }
            Assert.AreEqual(1,flow.Completed);
        }

        [Test]
        public void RevisionsInvalidateTripsButDoNotTouchRoadHistory()
        {
            var net=Flat();
            Add(net,new V(-Limit,0),new V(-Limit+100,0));
            var flow=Manual(net);
            int balance=net.Funds;
            Assert.IsTrue(flow.Dispatch(0,1));
            Assert.AreEqual(RoadError.SameKind,net.Upgrade(net.Edges[0],RoadKind.Street));
            flow.Synchronize();
            Assert.AreEqual(1,flow.Count);
            Assert.AreEqual(RoadError.None,net.Upgrade(net.Edges[0],RoadKind.Avenue));
            flow.Synchronize();
            Assert.AreEqual(0,flow.Count);
            Assert.AreEqual(balance-600,net.Funds);
            Assert.IsTrue(flow.Dispatch(0,1));
            Assert.IsTrue(net.Remove(net.Edges[0]));
            flow.Synchronize();
            Assert.IsFalse(flow.HasRoutes); Assert.AreEqual(0,flow.Count);
            Assert.IsTrue(net.Undo()); Assert.IsTrue(net.Undo());
            Assert.IsTrue(flow.Dispatch(0,1));
            Assert.AreEqual(balance,net.Funds);
            Assert.IsTrue(net.Redo()); Assert.IsTrue(net.Redo());
            flow.Step();
            Assert.IsFalse(flow.HasRoutes); Assert.AreEqual(0,flow.Count);
            Assert.AreEqual(balance-600,net.Funds);
        }

        [Test]
        public void PauseAndFourTimesSpeedPreserveDeterministicState()
        {
            var net=Flat();
            TrafficExample.Build(net);
            var a=new TrafficSimulation(net);
            var b=new TrafficSimulation(net);
            var clock=new SimulationClock();
            clock.Stepped+=_=>a.Step();
            clock.TogglePause();
            clock.Advance(5000000);
            Assert.AreEqual(0,a.Count);
            clock.SetSpeed(4);
            for(int i=0;i<300;i++) clock.Advance(50000);
            Run(b,1800);
            Assert.AreEqual(a.Count,b.Count); Assert.AreEqual(a.Completed,b.Completed);
            for(int i=0;i<TrafficSimulation.Capacity;i++)
            {
                Assert.AreEqual(a.TryPose(i,.5f,out var p),b.TryPose(i,.5f,out var q));
                Assert.AreEqual(p.Position,q.Position);
            }
        }

        [Test]
        public void ThroughTrafficUsesAllThreeBoundaryRoadsAndNeverTheInlandEnds()
        {
            var map=new RegionMap();
            var net=new RoadNetwork(map.NaturalHeight);
            TrafficExample.Build(net);
            var sim=new TrafficSimulation(net);
            int east=0,northStreet=0,northAvenue=0;
            for(int i=0;i<30*60;i++)
            {
                int before=sim.Count;
                sim.Step();
                if(sim.Count==before) continue;
                // In the first minute no vehicle can finish a trip, so new slots are sequential.
                Assert.IsTrue(sim.TryPose(before,0,out var car));
                if(car.Forward.X<-.99f)
                {
                    Assert.AreEqual(Limit-2.3f,car.Position.X,.001);
                    Assert.AreEqual(-125.5f,car.Position.Y,.001);
                    east++;
                }
                else
                {
                    Assert.Less(car.Forward.Y,-.99f);
                    Assert.AreEqual(Limit-2.3f,car.Position.Y,.001);
                    if(car.Position.X<350)
                    {
                        Assert.AreEqual(267.2f,car.Position.X,.001);
                        northStreet++;
                    }
                    else
                    {
                        Assert.AreEqual(437.8f,car.Position.X,.001);
                        northAvenue++;
                    }
                }
            }
            Assert.Greater(east,0); Assert.Greater(northStreet,0); Assert.Greater(northAvenue,0);
            Assert.AreEqual(0,sim.Completed);
            Assert.AreEqual(east+northStreet+northAvenue,sim.Count);
        }

        [Test]
        public void PlayerReviewBuildsOnRealTerrainAndDrainsHeavyDemand()
        {
            var map=new RegionMap();
            var net=new RoadNetwork(map.NaturalHeight);
            TrafficExample.Build(net,()=>map.Grade(net));
            Assert.AreEqual(13,net.Edges.Count);
            var sim=new TrafficSimulation(net);
            Assert.AreEqual(3,sim.EntranceCount);
            Run(sim,210*30);
            Assert.Greater(sim.Count,0); Assert.Greater(sim.Completed,0);
            sim.SetDemand(TrafficDemand.Heavy);
            Run(sim,73*30);
            Assert.Greater(sim.Queued,0);
            long trips=sim.Count+sim.Completed;
            sim.SetDemand(TrafficDemand.Off);
            for(int i=0;i<1200*30 && sim.Count>0;i++) sim.Step();
            Assert.AreEqual(0,sim.Count); Assert.AreEqual(0,sim.Queued);
            Assert.AreEqual(trips,sim.Completed); Assert.AreEqual(0,sim.MeanKph);
            Assert.AreEqual(951601,net.Funds);
        }
    }
}
