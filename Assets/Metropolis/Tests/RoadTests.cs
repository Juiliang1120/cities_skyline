using System;
using System.Linq;
using NUnit.Framework;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation.Tests
{
    public sealed class RoadTests
    {
        static RoadPath Line(float x,float y,float u,float v,int level=0)
        {
            var p=new RoadPath();
            p.Trace(new V(x,y),null,new V(u,v),RoadKind.Street,level);
            return p;
        }
        static RoadNetwork Flat() => new RoadNetwork((x,z)=>10);
        [Test] public void ConstructionCopiesPreviewAndUndoRestoresBudget()
        {
            var g=Flat();
            var p=Line(0,0,250,0);
            p.Trace(V.Zero,null,new V(250,0),RoadKind.Boulevard,0);
            Assert.AreEqual(RoadError.None,g.Build(p));
            p.Trace(V.Zero,null,new V(100,0),RoadKind.Alley,0);
            Assert.AreEqual(994500,g.Funds);
            Assert.AreEqual(250,g.Edges.Single().End);
            Assert.IsTrue(g.Remove(g.Paths[0]));
            Assert.AreEqual(0,g.Nodes.Count);
            Assert.IsTrue(g.Undo());
            Assert.AreEqual(1,g.Edges.Count);
            Assert.IsTrue(g.Undo());
            Assert.AreEqual(1000000,g.Funds);
            Assert.IsFalse(g.Undo());
        }
        [TestCase(0,3)]
        [TestCase(-80,4)]
        public void JunctionSharesOneNode(float start,int degree)
        {
            var g=Flat();
            g.Build(Line(-100,0,100,0));
            Assert.AreEqual(RoadError.None,g.Build(Line(0,start,0,80)));
            Assert.AreEqual(degree,g.Nodes.Single(n=>n.Point==V.Zero).Degree);
            Assert.AreEqual(degree,g.Edges.Count);
            Assert.AreEqual(degree+1,g.Nodes.Count);
            Assert.AreEqual(280-start,g.Edges.Sum(e=>e.End-e.Start),.01);
            g.Remove(g.Paths[1]);
            Assert.AreEqual(1,g.Edges.Count);
        }
        [Test] public void CurvedMidpointSnapsAndSplits()
        {
            var g=Flat();
            var p=new RoadPath();
            p.Trace(new V(-100,0),new V(0,100),new V(100,0),RoadKind.Street,0);
            Assert.AreEqual(RoadError.None,g.Build(p));
            Assert.IsNotNull(g.Nearest(new V(2,51),5,out V hit,out V axis));
            Assert.AreEqual(50,hit.Y,.2);
            Assert.AreEqual(1,axis.X,.01);
            p.Trace(hit,null,hit+V.UnitY*80,RoadKind.Street,0);
            Assert.AreEqual(RoadError.None,g.Build(p));
            Assert.AreEqual(3,g.Edges.Count);
        }
        [Test] public void MultipleCrossingsAreOrdered()
        {
            var g=Flat();
            g.Build(Line(60,0,60,100)); g.Build(Line(0,0,0,100));
            Assert.AreEqual(RoadError.None,g.Build(Line(-50,37,110,37)));
            Assert.AreEqual(7,g.Edges.Count);
            Assert.AreEqual(2,g.Nodes.Count(n=>n.Degree==4));
        }
        [Test] public void InvalidRoadsAreAtomic()
        {
            var g=new RoadNetwork((x,z)=>z>6?0:20);
            Assert.AreEqual(RoadError.Water,g.Build(Line(0,0,100,0)));
            Assert.AreEqual(RoadError.Bounds,g.Build(Line(0,-30,1100,-30)));
            Assert.AreEqual(RoadError.Short,g.Build(Line(1,1,1,1)));
            Assert.AreEqual(0,g.Revision);
            Assert.AreEqual(1000000,g.Funds);
            Assert.AreEqual(RoadError.Funds,new RoadNetwork((x,z)=>10,25).Build(Line(0,0,30,0)));
            Assert.AreEqual(RoadError.Grade,new RoadNetwork((x,z)=>x+12).Build(Line(0,0,30,0)));
        }
        [Test] public void NoParallelOverlapOrFloatingIntersection()
        {
            var g=Flat();
            g.Build(Line(0,0,100,0));
            Assert.AreEqual(RoadError.Conflict,g.Build(Line(120,0,4,0)));
            Assert.AreEqual(RoadError.Conflict,g.Build(Line(0,14,100,14)));
            Assert.AreEqual(RoadError.Level,g.Build(Line(50,-60,50,60,3)));
            Assert.AreEqual(RoadError.None,g.Build(Line(100,0,175,0)));
            Assert.AreEqual(3,g.Nodes.Count);
        }
        [Test] public void NearbyJunctionDoesNotOverwriteExistingCrossing()
        {
            var g=Flat();
            Assert.AreEqual(RoadError.None,g.Build(Line(-100,0,100,0)));
            Assert.AreEqual(RoadError.None,g.Build(Line(0,0,0,100)));
            Assert.AreEqual(RoadError.Conflict,g.Build(Line(8,-100,8,0)));
            Assert.AreEqual(3,g.Edges.Count);
            Assert.AreEqual(RoadError.Short,g.Check(new RoadPath()));
        }

        [Test] public void JadeInletPlayerReviewRoute()
        {
            var map=new RegionMap();
            var g=new RoadNetwork(map.Height);
            var p=Line(240,-310,240,120);
            Assert.AreEqual(430,p.Length);
            Assert.AreEqual(3440,p.Cost);
            Assert.AreEqual(RoadError.None,g.Build(p));
            Assert.AreEqual(RoadError.Water,g.Build(Line(240,-120,0,-120)));
            Assert.AreEqual(996560,g.Funds);
            p.Trace(new V(240,-120),new V(380,-120),new V(480,50),RoadKind.Boulevard,0);
            Assert.AreEqual(RoadError.None,g.Build(p));
            Assert.AreEqual(3,g.Edges.Count);
            var mesh=new RoadGeometry(map);
            mesh.Render(g,true);
            Assert.IsTrue(mesh.Vertices.Count>0 && mesh.Indices.Count%3==0);
            Assert.IsTrue(mesh.Indices.All(i=>i>=0 && i<mesh.Vertices.Count));
            Assert.IsTrue(mesh.Vertices.All(v=>Math.Abs(v.Y)<500 && Math.Abs(v.Point.X)<=1024 && Math.Abs(v.Point.Y)<=1024));
            Assert.IsTrue(g.Undo() && g.Undo());
            mesh.Render(g,false);
            Assert.IsEmpty(mesh.Vertices);
            Assert.IsEmpty(mesh.Indices);
        }

        [Test] public void SnappingRespectsGridAndLocalAxis()
        {
            Assert.AreEqual(new V(-16,8),RoadNetwork.Grid(new V(-17,10)));
            var point=RoadNetwork.Angle(V.Zero,new V(99,1),V.UnitY);
            Assert.AreEqual(0,point.Y,.001);
            var g=Flat(); g.Build(Line(0,0,100,0));
            g.Nearest(new V(2,3),10,out V hit,out _);
            Assert.AreEqual(V.Zero,hit);
        }
    }
}
