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
        [Test] public void SunMovesAcrossTheStreetAndRepeatsAfterMidnight()
        {
            var morning=new Daylight(0);
            var noon=new Daylight(240);
            var evening=new Daylight(480);
            Assert.Greater(morning.Direction.X,0);
            Assert.Less(evening.Direction.X,0);
            Assert.Greater(noon.Direction.Y,morning.Direction.Y);
            Assert.AreEqual(1,noon.Strength);
            Assert.AreEqual(0,new Daylight(780).Strength);
            Assert.AreEqual(morning.Direction,new Daylight(1440).Direction);
            for(int t=0;t<1440;t++)
            {
                var a=new Daylight(t);
                var b=new Daylight(t+1);
                Assert.Greater(a.Direction.Y,.3f);
                Assert.AreEqual(1,a.Direction.Length(),.00001);
                Assert.Less((b.Direction-a.Direction).Length(),.01f);
                Assert.Less(Math.Abs(b.Strength-a.Strength),.012f);
            }
        }

        [Test] public void GoldenLightPeaksOnOppositeSidesOfTheDay()
        {
            Daylight At(int hour,int minute=0) => new Daylight(hour*60+minute-Daylight.StartMinute);
            var dawn=At(6,35);
            var dusk=At(17,25);
            Assert.Greater(dawn.Glow,.99f);
            Assert.AreEqual(dawn.Glow,dusk.Glow,.0001f);
            Assert.Greater(dawn.Direction.X,0);
            Assert.Less(dusk.Direction.X,0);
            Assert.Greater(dusk.Horizon.X,dusk.Horizon.Y);
            Assert.Greater(dusk.Horizon.Y,dusk.Horizon.Z+.20f);
            Assert.Greater(At(5,50).Glow,0);
            Assert.Greater(At(18,10).Glow,0);
            foreach(int hour in new[]{0,5,8,12,16,19,21})
                Assert.AreEqual(0,At(hour).Glow);
            Assert.AreEqual(new System.Numerics.Vector3(.76f,.85f,.87f),At(12).Horizon);
            Assert.AreEqual(new System.Numerics.Vector3(.165f,.243f,.337f),At(21).Horizon);
        }

        [Test] public void TwilightIsContinuousAcrossFramesAndDayBoundaries()
        {
            var previous=new Daylight(0);
            for(int i=1;i<=1440*4;i++)
            {
                var next=new Daylight(i*.25);
                Assert.That(next.Glow,Is.InRange(0f,1f));
                Assert.Less(Math.Abs(next.Glow-previous.Glow),.006f);
                Assert.Less((next.Horizon-previous.Horizon).Length(),.009f);
                previous=next;
            }
            var morning=new Daylight(1355);
            Assert.AreEqual(morning.Horizon,new Daylight(1355+1440).Horizon);
            Assert.AreEqual(morning.Glow,new Daylight(1355+1440).Glow);
        }

        [TestCase(RoadKind.Street,2)]
        [TestCase(RoadKind.Boulevard,3)]
        public void StreetTreesAndShadowsRebuildWithTheirOriginalRows(RoadKind kind,int rows)
        {
            var g=Flat();
            Add(g,kind,new V(150,-130),new V(433,-130));
            var mesh=new RoadGeometry(new RegionMap());
            mesh.Render(g,false);
            var trees=mesh.Canopies.ToArray();
            var leaves=mesh.Vertices.Where(v=>v.Foliage).ToArray();
            Assert.AreEqual(20*rows,trees.Length);
            Assert.AreEqual(20*(rows-2),trees.Count(t=>Math.Abs(t.Point.Y+130)<.1f));
            Assert.Greater(trees.Max(t=>t.Height)-trees.Min(t=>t.Height),1);
            Assert.IsTrue(trees.All(t=>t.Radius>2 && t.Radius<2.7f));
            Assert.Greater(leaves.Length,trees.Length*30);
            Assert.IsTrue(leaves.All(v=>v.Finish==5 && v.LeafDirection.LengthSquared()<=1));
            Assert.IsTrue(mesh.Indices.All(i=>i>=0 && i<mesh.Vertices.Count));
            Assert.IsTrue(g.Remove(g.Edges.Single()));
            mesh.Clear();
            mesh.Render(g,false);
            Assert.AreEqual(0,mesh.Canopies.Count);
            Assert.IsTrue(g.Undo());
            mesh.Clear();
            mesh.Render(g,false);
            CollectionAssert.AreEqual(trees,mesh.Canopies);
            CollectionAssert.AreEqual(leaves,mesh.Vertices.Where(v=>v.Foliage).ToArray());
            Assert.IsTrue(g.Redo());
            mesh.Clear();
            mesh.Render(g,false);
            Assert.AreEqual(0,mesh.Canopies.Count);
        }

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
            // Match the mixed-width T in the Player review, including the
            // absence of markings on the west side where no road exists.
            var stripes=Crosswalks(mesh,map).Select(q=>q-new V(240,-120)).ToArray();
            Assert.IsTrue(stripes.Any(q=>q.Y>16));
            Assert.IsTrue(stripes.Any(q=>q.Y< -16));
            Assert.IsTrue(stripes.Any(q=>q.X>16));
            Assert.IsFalse(stripes.Any(q=>q.X< -16));
            Assert.IsTrue(g.Undo() && g.Undo());
            mesh.Render(g,false);
            Assert.IsEmpty(mesh.Vertices);
            Assert.IsEmpty(mesh.Indices);
        }

        static void Add(RoadNetwork graph,RoadKind kind,V a,V b,V? control=null,int level=0)
        {
            var path=new RoadPath();
            path.Trace(a,control,b,kind,level);
            Assert.AreEqual(RoadError.None,graph.Build(path));
        }

        static readonly RoadKind[] Kinds={RoadKind.Alley,RoadKind.Street,RoadKind.Avenue,RoadKind.Boulevard};

        [TestCaseSource(nameof(Kinds))]
        public void ThreeSeparateBuildsMatchOneContinuousRoad(RoadKind kind)
        {
            // Construct the middle first, reversed, so iteration order and
            // drawing direction cannot accidentally define the stripe phase.
            var g=Flat();
            V a=new V(-100,0), b=new V(-28,0), c=new V(38,0), d=new V(100,0);
            Add(g,kind,c,b,level:3);
            Add(g,kind,a,b,level:3);
            Add(g,kind,d,c,level:3);
            var single=Flat();
            Add(single,kind,a,d,level:3);
            var terrain=new RegionMap();
            var expected=new RoadGeometry(terrain);
            var actual=new RoadGeometry(terrain);
            expected.Render(single,false);
            actual.Render(g,false);
            Assert.AreEqual(3,g.Edges.Count);
            Assert.AreEqual(single.Funds,g.Funds);
            Assert.IsTrue(expected.Indices.SequenceEqual(actual.Indices));
            Assert.AreEqual(expected.Vertices.Count,actual.Vertices.Count);
            for(int i=0;i<expected.Vertices.Count;i++)
            {
                var x=expected.Vertices[i];
                var y=actual.Vertices[i];
                if(x.Rgb!=y.Rgb || V.Distance(x.Point,y.Point)>.001f || Math.Abs(x.Y-y.Y)>.001f)
                    Assert.Fail("Mismatch at vertex "+i);
            }
            Assert.IsTrue(g.Undo());
            Assert.AreEqual(2,g.Edges.Count);
            actual.Render(g,false);
            Assert.IsTrue(actual.Vertices.All(v=>v.Point.X<=c.X+2));
        }

        // A seam is shared when triangles on both sides reference the same
        // vertex. Coincident end caps would leave two separate sets of indices.
        static void AssertSharedProfile(RoadGeometry mesh,RoadKind kind,V direction)
        {
            var sides=new int[mesh.Vertices.Count];
            for(int j=0;j<mesh.Indices.Count;j+=3)
            {
                int mask=0;
                for(int k=0;k<3;k++)
                {
                    float along=V.Dot(mesh.Vertices[mesh.Indices[j+k]].Point,direction);
                    if(along<-.05f) mask|=1;
                    if(along>.05f) mask|=2;
                }
                for(int k=0;k<3;k++) sides[mesh.Indices[j+k]]|=mask;
            }
            bool Shared(int color,int side=0) =>
                mesh.Vertices.Where((v,i)=>sides[i]==3 && v.Rgb==color &&
                    (side==0 || V.Dot(v.Point,new V(-direction.Y,direction.X))*side>0)).Any();
            Assert.IsTrue(Shared(0x555e63),"asphalt");
            foreach(int side in new[]{-1,1})
            {
                Assert.IsTrue(Shared(0xc9c8bb,side),"sidewalk "+side);
                Assert.IsTrue(Shared(0xf5f2df,side),"edge stripe "+side);
            }
            if(kind==RoadKind.Boulevard) Assert.IsTrue(Shared(0x80a361),"median");
            if(kind==RoadKind.Avenue) Assert.IsTrue(Shared(0xf5cd80),"centre line");
        }

        [TestCaseSource(nameof(Kinds))]
        public void CurveExtensionSharesPavementAndCurbs(RoadKind kind)
        {
            var g=Flat();
            Add(g,kind,new V(-90,-30),V.Zero,new V(-40,0));
            Add(g,kind,new V(75,78),V.Zero,new V(34,45));
            var mesh=new RoadGeometry(new RegionMap());
            mesh.Render(g,false);
            V incoming=g.Paths[0].Tangent(g.Paths[0].Length);
            V outgoing=-g.Paths[1].Tangent(g.Paths[1].Length);
            AssertSharedProfile(mesh,kind,V.Normalize(incoming+outgoing));
            AssertPavementFaces(mesh);
        }

        [TestCaseSource(nameof(Kinds))]
        public void ReversedRightAngleHasContinuousInsideAndOutsideEdges(RoadKind kind)
        {
            var terrain=new RegionMap();
            var mesh=new RoadGeometry(terrain);
            foreach(int turn in new[]{-1,1})
            {
                foreach(float length in new[]{80f,(float)RoadSpec.Get(kind).Width})
                {
                    var g=Flat();
                    Add(g,kind,new V(-length,0),V.Zero);
                    Add(g,kind,new V(0,turn*length),V.Zero);
                    mesh.Render(g,false);
                    AssertSharedProfile(mesh,kind,V.Normalize(new V(1,turn)));
                    float w=RoadSpec.Get(kind).Width*.5f;
                    foreach(int side in new[]{-1,1})
                    {
                        V corner=new V(-turn*side*w,side*w);
                        Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0xc9c8bb && V.Distance(v.Point,corner)<.001f));
                    }
                    Assert.IsEmpty(Crosswalks(mesh,terrain));
                    AssertPavementFaces(mesh);
                }

                // Even a short return bend needs consistently wound faces.
                float leg=RoadSpec.Get(kind).Width+1;
                var tight=Flat();
                Add(tight,kind,new V(-leg,0),V.Zero);
                Add(tight,kind,V.Zero,V.Normalize(new V(-1,turn))*leg);
                mesh.Render(tight,false);
                AssertPavementFaces(mesh);
            }
        }

        [TestCaseSource(nameof(Kinds))]
        public void AcuteReturnKeepsOuterCurbWithinOneHalfWidth(RoadKind kind)
        {
            var terrain=new RegionMap();
            var mesh=new RoadGeometry(terrain);
            float w=RoadSpec.Get(kind).Width*.5f;
            foreach(int sign in new[]{-1,1})
            foreach(bool curved in new[]{false,true})
            {
                var g=Flat();
                Add(g,kind,new V(-150,0),V.Zero);
                V direction=V.Normalize(new V(-100,sign*70));
                V end=direction*130-new V(direction.Y*sign,-direction.X*sign)*(curved?40:0);
                Add(g,kind,end,V.Zero,curved ? direction*60 : (V?)null);
                mesh.Render(g,false);
                AssertPavementFaces(mesh);
                Assert.IsEmpty(Crosswalks(mesh,terrain));
                Assert.IsTrue(mesh.Vertices.Where(v=>v.Rgb==0xc9c8bb).All(v=>v.Point.X<=w+.001f));
                Assert.AreEqual(2,g.Edges.Count);
                Assert.AreEqual(V.Zero,g.Paths[1].At(g.Paths[1].Length));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ObliqueBranchMovesOnlyConflictingCrossings(bool reversed)
        {
            var g=Flat();
            Add(g,RoadKind.Boulevard,new V(-120,0),new V(120,0));
            Add(g,RoadKind.Avenue,new V(0,-120),V.Zero);
            V branch=new V(-100,66);
            Add(g,RoadKind.Avenue,reversed?branch:V.Zero,reversed?V.Zero:branch);
            var map=new RegionMap();
            var mesh=new RoadGeometry(map);
            mesh.Render(g,false);
            AssertPavementFaces(mesh);
            var paint=Crosswalks(mesh,map);
            Assert.IsTrue(paint.Any(p=>p.X< -45 && Math.Abs(p.Y)<1));
            Assert.IsTrue(paint.Any(p=>p.Y>24));
            Assert.IsTrue(paint.Any(p=>p.X>20 && p.X<24 && Math.Abs(p.Y)<1));
            Assert.IsTrue(paint.Any(p=>p.Y< -20 && p.Y> -24));
            var prior=mesh.Vertices.ToArray();
            var budget=g.Funds;
            // A second split must also leave the previous intersection enough room.
            Assert.AreEqual(RoadError.Junction,g.Build(Line(-75,-110,-75,0)));
            Assert.AreEqual(budget,g.Funds);
            Assert.IsTrue(g.Remove(g.Edges.Last()));
            Assert.IsTrue(g.Undo());
            mesh.Render(g,false);
            Assert.IsTrue(prior.SequenceEqual(mesh.Vertices));
            Assert.AreEqual(budget,g.Funds);
        }

        [Test]
        public void WaitingCarStopsBeforeRelocatedCrosswalk()
        {
            var g=Flat();
            V origin=new V(-RegionMap.Limit+120,-RegionMap.Limit+120);
            Add(g,RoadKind.Boulevard,origin-new V(120,0),origin+new V(120,0));
            Add(g,RoadKind.Avenue,origin-new V(0,120),origin);
            Add(g,RoadKind.Avenue,origin,origin+new V(-100,66));
            var map=new RegionMap();
            var mesh=new RoadGeometry(map);
            mesh.Render(g,false);
            float crossing=Crosswalks(mesh,map).Where(p=>Math.Abs(p.Y-origin.Y)<10).Min(p=>p.X);
            Assert.Less(crossing,origin.X-45);
            var flow=new TrafficSimulation(g);
            flow.SetDemand(TrafficDemand.Off);
            // South occupies the junction first. The west vehicle is then
            // the first in its own lane, with no leader setting its headway.
            Assert.IsTrue(flow.Dispatch(3,2));
            for(int i=0;i<120;i++) flow.Step();
            Assert.IsTrue(flow.Dispatch(0,2));
            bool waited=false;
            for(int i=0;i<1800 && flow.Count>0;i++)
            {
                flow.Step();
                if(flow.Queued==0 || !flow.TryPose(1,1,out var car) || car.Speed>.05f) continue;
                waited=true;
                Assert.AreEqual(3,crossing-car.Position.X,.1f);
            }
            Assert.IsTrue(waited);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void ImpossibleStubFailsBeforeChargingOrLosingRedo()
        {
            var g=Flat();
            Add(g,RoadKind.Boulevard,new V(-120,0),new V(120,0));
            Add(g,RoadKind.Avenue,new V(0,-120),V.Zero);
            Add(g,RoadKind.Avenue,V.Zero,new V(-100,66));
            Assert.IsTrue(g.Undo());
            int revision=g.Revision,budget=g.Funds;
            var stub=new RoadPath();
            stub.Trace(V.Zero,null,new V(-17,11.22f),RoadKind.Avenue,0);
            Assert.AreEqual(RoadError.Junction,g.Check(stub));
            Assert.AreEqual(RoadError.Junction,g.Build(stub));
            Assert.AreEqual(revision,g.Revision);
            Assert.AreEqual(budget,g.Funds);
            Assert.AreEqual(3,g.Edges.Count);
            Assert.IsTrue(g.Redo());
            Assert.AreEqual(4,g.Edges.Count);
        }

        static void AssertPavementFaces(RoadGeometry mesh)
        {
            for(int j=0;j<mesh.Indices.Count;j+=3)
            {
                var a=mesh.Vertices[mesh.Indices[j]];
                if(a.Rgb!=0x555e63 && a.Rgb!=0xc9c8bb && a.Rgb!=0x80a361) continue;
                V b=mesh.Vertices[mesh.Indices[j+1]].Point-a.Point;
                V c=mesh.Vertices[mesh.Indices[j+2]].Point-a.Point;
                // Upward-facing triangles wind clockwise in the XZ projection.
                if(!(b.X*c.Y-b.Y*c.X<0)) Assert.Fail("Collapsed or folded triangle "+j/3);
            }
        }

        [TestCaseSource(nameof(Kinds))]
        public void ClosedLoopHasNoCapsOrMedianBreaks(RoadKind kind)
        {
            var g=Flat();
            var corners=new[]{V.Zero,new V(100,0),new V(100,100),new V(0,100)};
            for(int i=0;i<4;i++)
            {
                V a=corners[i], b=corners[(i+1)%4];
                if(i%2==0) Add(g,kind,a,b,level:3);
                else Add(g,kind,b,a,level:3);
            }
            var mesh=new RoadGeometry(new RegionMap());
            mesh.Render(g,false);
            Assert.AreEqual(4,g.Nodes.Count);
            Assert.IsTrue(g.Nodes.All(n=>n.Degree==2));
            float w=RoadSpec.Get(kind).Width*.5f;
            foreach(var corner in corners)
            {
                var normal=new V(corner.X==0 ? -1 : 1,corner.Y==0 ? -1 : 1);
                foreach(int side in new[]{-1,1})
                {
                    V end=corner+normal*(side*w);
                    Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0xc9c8bb && V.Distance(v.Point,end)<.001f));
                }
                if(kind==RoadKind.Boulevard)
                    Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0x80a361 && V.Distance(v.Point,corner)<3));
                if(kind==RoadKind.Avenue)
                    Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0xf5cd80 && V.Distance(v.Point,corner)<.3f));
            }
            // A 400 m raised ring has two outer side walls per 2 m step and no end walls.
            Assert.AreEqual(2*200*2,mesh.Vertices.Count(v=>v.Rgb==0x585447));
            Assert.IsTrue(mesh.Vertices.All(v=>Math.Abs(v.Y)<500));
            Assert.IsTrue(mesh.Indices.All(i=>i>=0 && i<mesh.Vertices.Count));
            AssertPavementFaces(mesh);

            // Two bends compete for the same short leg on a compact loop.
            var compact=Flat();
            for(int i=0;i<4;i++)
                Add(compact,kind,corners[i]*(2*w/100),corners[(i+1)%4]*(2*w/100));
            mesh.Render(compact,false);
            AssertPavementFaces(mesh);
        }

        // Crosswalk paint sits 0.21 m above the road surface, distinct from
        // the lower lane and edge markings that share the same colour.
        static V[] Crosswalks(RoadGeometry mesh,RegionMap terrain) =>
            mesh.Vertices.Where(v=>v.Rgb==0xf5f2df &&
                Math.Abs(v.Y-terrain.Surface(v.Point.X,v.Point.Y)-.49f)<.001f)
                .Select(v=>v.Point).ToArray();

        [Test]
        public void AddingBranchRestoresCrossingsAndUndoRejoins(
            [Values(RoadKind.Alley,RoadKind.Street,RoadKind.Avenue,RoadKind.Boulevard)] RoadKind kind,
            [Values(false,true)] bool through)
        {
            var g=Flat();
            Add(g,kind,new V(-100,0),V.Zero);
            Add(g,kind,V.Zero,new V(100,0));
            var terrain=new RegionMap();
            var mesh=new RoadGeometry(terrain);
            mesh.Render(g,false);
            Assert.IsEmpty(Crosswalks(mesh,terrain));
            var prior=mesh.Vertices.ToArray();
            int budget=g.Funds;
            Add(g,kind,new V(0,through ? -100 : 0),new V(0,100));
            mesh.Render(g,false);
            Assert.AreEqual(through ? 4 : 3,g.Nodes.Single(n=>n.Point==V.Zero).Degree);
            float w=RoadSpec.Get(kind).Width*.5f;
            Assert.IsFalse(mesh.Vertices.Any(v=>(v.Rgb==0xf5cd80 || v.Rgb==0x80a361) && v.Point.Length()<w));
            var stripes=Crosswalks(mesh,terrain);
            foreach(V arm in new[]{V.UnitX,-V.UnitX,V.UnitY,-V.UnitY})
            {
                var paint=stripes.Where(p=>V.Dot(p,arm)>w).ToArray();
                if(!through && arm==-V.UnitY) { Assert.IsEmpty(paint); continue; }
                var lateral=paint.Select(p=>V.Dot(p,new V(-arm.Y,arm.X))).Distinct().ToArray();
                Assert.GreaterOrEqual(lateral.Length,8,"Missing stripes on "+arm);
                Assert.IsTrue(lateral.Min()<-w*.5f && lateral.Max()>w*.5f,"Crosswalk width on "+arm);
            }
            Assert.IsTrue(g.Undo());
            mesh.Render(g,false);
            Assert.IsTrue(prior.SequenceEqual(mesh.Vertices));
            Assert.AreEqual(budget,g.Funds);
        }

        [TestCaseSource(nameof(Kinds))]
        public void DemolishingMiddlePieceKeepsOriginalPathsAndPerBuildPrices(RoadKind kind)
        {
            var g=Flat();
            V a=new V(-91.25f,0), b=V.Zero, c=new V(57.125f,0), d=new V(123.375f,0);
            Add(g,kind,a,b);
            Add(g,kind,c,b);
            Add(g,kind,c,d);
            int rate=RoadSpec.Get(kind).PerMetre;
            int paid=(int)(Math.Ceiling(91.25*rate)+Math.Ceiling(57.125*rate)+Math.Ceiling(66.25*rate));
            var mesh=new RoadGeometry(new RegionMap());
            var originals=g.Paths.ToArray();
            mesh.Render(g,false);
            var joined=mesh.Vertices.ToArray();
            Assert.AreEqual(1000000-paid,g.Funds);
            var middle=g.Nearest(new V(27,0),2,out _,out _,false);
            Assert.AreSame(originals[1],middle);
            Assert.IsTrue(g.Remove(middle));
            mesh.Render(g,false);
            Assert.AreEqual(1000000-paid,g.Funds);
            Assert.AreEqual(2,g.Edges.Count);
            Assert.AreSame(originals[0],g.Paths[0]);
            Assert.AreSame(originals[2],g.Paths[1]);
            Assert.IsFalse(mesh.Vertices.Any(v=>v.Point.X>2 && v.Point.X<55));
            Assert.IsTrue(g.Undo());
            mesh.Render(g,false);
            Assert.IsTrue(originals.SequenceEqual(g.Paths));
            Assert.IsTrue(joined.SequenceEqual(mesh.Vertices));
            Assert.AreEqual(1000000-paid,g.Funds);
            Assert.IsTrue(g.Undo());
            Assert.AreEqual(1000000-paid+originals[2].Cost,g.Funds);
        }

        [TestCaseSource(nameof(Kinds))]
        public void RemoveBetweenTwoCrossingsAndReplay(RoadKind kind)
        {
            var g=Flat();
            Add(g,kind,new V(-160,0),new V(160,0));
            Add(g,kind,new V(-60,-100),new V(-60,100));
            Add(g,kind,new V(60,-100),new V(60,100));
            var original=g.Paths[0];
            int funds=g.Funds;
            Assert.IsTrue(g.PickEdge(V.Zero,out var middle));
            Assert.AreEqual(120,middle.Length,.01f);
            Assert.IsTrue(g.Remove(middle));
            Assert.AreEqual(6,g.Edges.Count);
            Assert.AreEqual(2,g.Nodes.Count(n=>n.Degree==3));
            Assert.IsFalse(g.PickEdge(V.Zero,out _));
            Assert.IsTrue(g.PickEdge(new V(90,0),out _));
            Assert.IsTrue(g.PickEdge(new V(-90,0),out _));
            Assert.AreEqual(funds,g.Funds);
            Assert.IsTrue(g.Undo());
            Assert.AreSame(original,g.Paths[0]);
            Assert.AreEqual(7,g.Edges.Count);
            Assert.IsTrue(g.Redo());
            Assert.IsFalse(g.PickEdge(V.Zero,out _));
            Assert.AreEqual(funds,g.Funds);
            Assert.IsFalse(g.Remove(middle),"stale edge");
        }

        [Test] public void UpgradeOneArcPreservesSamplesLevelAndBudget()
        {
            var g=Flat();
            Add(g,RoadKind.Alley,new V(-160,0),new V(160,0),new V(0,80),3);
            Assert.AreEqual(1<<3,g.RaisedLevels);
            Assert.IsTrue(g.Undo());
            Assert.AreEqual(0,g.RaisedLevels);
            Assert.IsTrue(g.Redo());
            Assert.AreEqual(1<<3,g.RaisedLevels);
            g.Nearest(new V(0,40),3,out V junction,out _);
            Add(g,RoadKind.Street,junction,new V(0,150),level:3);
            Assert.IsTrue(g.PickEdge(new V(-80,30),out var edge));
            int funds=g.Funds,revision=g.Revision;
            int cost=(int)Math.Ceiling(edge.Length*10);
            var before=edge.Segment;
            Assert.AreEqual(RoadError.None,g.Upgrade(edge,RoadKind.Avenue,false));
            Assert.AreEqual(funds,g.Funds);
            Assert.AreEqual(revision,g.Revision);
            Assert.AreEqual(RoadError.None,g.Upgrade(edge,RoadKind.Avenue));
            Assert.AreEqual(funds-cost,g.Funds);
            Assert.IsTrue(g.PickEdge(new V(-80,30),out var edited));
            Assert.AreEqual(3,edited.Path.Level);
            Assert.AreEqual(RoadKind.Avenue,edited.Path.Kind);
            Assert.IsTrue(before.Points.SequenceEqual(edited.Path.Points));
            Assert.AreEqual(edited.Length*1.4f,edited.Monthly,.001f);
            Assert.AreEqual(Math.Ceiling(edited.Length*14),edited.Price);
            Assert.IsTrue(g.PickEdge(new V(80,30),out var other));
            Assert.AreEqual(RoadKind.Alley,other.Path.Kind);
            Assert.IsTrue(g.Undo());
            Assert.AreSame(edge.Path,g.Paths[0]);
            Assert.AreEqual(funds,g.Funds);
            Assert.IsTrue(g.Redo());
            Assert.AreEqual(funds-cost,g.Funds);
            Assert.IsTrue(g.PickEdge(new V(-80,30),out edited));
            Assert.AreEqual(RoadError.None,g.Upgrade(edited,RoadKind.Alley));
            Assert.AreEqual(funds-cost,g.Funds);
        }

        [Test] public void InvalidUpgradeDoesNotSpendOrEraseFuture()
        {
            var g=new RoadNetwork((x,z)=>z>10?0:10,600);
            Add(g,RoadKind.Alley,V.Zero,new V(100,0));
            Add(g,RoadKind.Alley,new V(0,-80),new V(30,-80));
            Assert.IsTrue(g.Undo());
            Assert.IsTrue(g.PickEdge(new V(40,0),out var edge));
            Assert.AreEqual(RoadError.SameKind,g.Upgrade(edge,RoadKind.Alley));
            Assert.AreEqual(RoadError.Water,g.Upgrade(edge,RoadKind.Boulevard));
            Assert.AreEqual(RoadError.Funds,g.Upgrade(edge,RoadKind.Street));
            Assert.AreEqual(200,g.Funds);
            Assert.AreSame(edge.Path,g.Paths.Single());
            Assert.IsTrue(g.CanRedo);
            Assert.IsTrue(g.Redo());
            Assert.AreEqual(80,g.Funds);
            Assert.IsTrue(g.Undo());
            Assert.IsTrue(g.PickEdge(new V(40,0),out edge));
            Assert.IsTrue(g.Remove(edge));
            Assert.IsFalse(g.Redo());
            Assert.IsTrue(g.Undo() && g.Undo());
            Assert.AreEqual(600,g.Funds);
            Assert.IsFalse(g.CanUndo);
        }

        [Test] public void WiderRoadCannotOverlapParallelNeighbour()
        {
            var g=Flat();
            Add(g,RoadKind.Alley,V.Zero,new V(100,0));
            Add(g,RoadKind.Alley,new V(0,15),new V(100,15));
            Assert.IsTrue(g.PickEdge(new V(40,0),out var edge));
            Assert.AreEqual(RoadError.Conflict,g.Upgrade(edge,RoadKind.Boulevard));
            Assert.AreSame(edge.Path,g.Paths[0]);
        }

        [Test] public void GradeLevelsTheRoadAndRestoresOriginalGround()
        {
            var map=new RegionMap();
            var g=new RoadNetwork(map.NaturalHeight);
            Add(g,RoadKind.Boulevard,new V(688,-128),new V(904,-128));
            float original=map.Height(760,-128),far=map.Height(760,-300);
            float Spread() => Math.Abs(map.Height(760,-120)-map.Height(760,-136));
            float before=Spread();
            map.Grade(g);
            float graded=map.Height(760,-128);
            Assert.Less(Spread(),before);
            Assert.AreNotEqual(original,graded);
            Assert.AreEqual(original,map.NaturalHeight(760,-128));
            Assert.AreEqual(far,map.Height(760,-300));
            Assert.IsTrue(g.Undo()); map.Grade(g);
            Assert.AreEqual(original,map.Height(760,-128));
            Assert.IsTrue(g.Redo()); map.Grade(g);
            Assert.AreEqual(graded,map.Height(760,-128));
            Assert.IsTrue(g.Remove(g.Edges[0])); map.Grade(g);
            Assert.AreEqual(original,map.Height(760,-128));
        }

        [Test] public void DirtyDistrictsFollowLongChainsAndSkipDistantRoads()
        {
            var g=Flat();
            var map=new RegionMap();
            var renderer=new RoadGeometry(map);
            var full=new RoadGeometry(map);
            var batches=new System.Collections.Generic.Dictionary<int,RoadGeometry>();
            void Update()
            {
                map.Grade(g);
                foreach(var pair in batches) if(g.DirtyBatches.Contains(pair.Key)) pair.Value.Clear();
                renderer.RenderBatches(g,true,key=>{
                    if(!g.DirtyBatches.Contains(key)) return null;
                    if(!batches.TryGetValue(key,out var batch)) batches.Add(key,batch=new RoadGeometry(map));
                    return batch;
                });
                full.Render(g,true);
                Assert.AreEqual(full.Indices.Count,batches.Values.Sum(b=>b.Indices.Count));
                var expected=full.Vertices.GroupBy(v=>v).ToDictionary(group=>group.Key,group=>group.Count());
                foreach(var v in batches.Values.SelectMany(b=>b.Vertices))
                {
                    if(!expected.TryGetValue(v,out int count) || count<1) Assert.Fail("Stale batch vertex");
                    expected[v]=count-1;
                }
                Assert.IsTrue(expected.Values.All(n=>n==0));
            }
            Add(g,RoadKind.Street,new V(-900,600),new V(-800,600)); Update();
            for(int i=0;i<5;i++)
            {
                Add(g,RoadKind.Alley,new V(i*150,0),new V((i+1)*150,0)); Update();
            }
            Assert.Less(g.RecutCount,g.Paths.Count);
            Assert.IsFalse(g.DirtyBatches.Contains(RoadNetwork.Batch(new V(-900,600))));
            Assert.IsTrue(g.DirtyBatches.Contains(RoadNetwork.Batch(V.Zero)));
            Add(g,RoadKind.Street,new V(640,-100),new V(640,100)); Update();
            Assert.IsTrue(g.Undo()); Update();
            Assert.IsTrue(g.Redo()); Update();
        }

        [Test] public void MixedWidthTransitionAndJunctionHaveFinishedCorners()
        {
            var g=Flat();
            Add(g,RoadKind.Alley,new V(-100,0),V.Zero);
            Add(g,RoadKind.Boulevard,V.Zero,new V(100,0));
            var map=new RegionMap();
            var mesh=new RoadGeometry(map);
            mesh.Render(g,false);
            Assert.IsEmpty(Crosswalks(mesh,map));
            Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0xc9c8bb && Math.Abs(v.Point.X)<2));
            Assert.IsFalse(mesh.Vertices.Any(v=>v.Rgb==0x555e63 && Math.Abs(v.Point.X)<1 &&
                Math.Abs(v.Point.Y)>12), "Wide pavement must stop at the taper");
            Add(g,RoadKind.Street,V.Zero,new V(0,100));
            mesh.Render(g,false);
            Assert.IsNotEmpty(Crosswalks(mesh,map));
            Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0xc9c8bb && v.Point.X>8 && v.Point.X<20 &&
                v.Point.Y>16 && v.Point.Y<20));
            Assert.IsTrue(mesh.Vertices.All(v=>Math.Abs(v.Y)<500));
        }

        [Test]
        public void CurveHandleAndLongLineStayUnderPointer()
        {
            var g=Flat();
            Add(g,RoadKind.Street,new V(0,0),new V(400,0));
            var raw=new V(300,3);
            var pointer=new RoadPointer(raw,10,0);
            Assert.AreEqual(raw,pointer.Resolve(g,V.Zero,V.UnitX,true,true,false,true,true,
                out _,out _,out bool snapped));
            Assert.IsFalse(snapped);
            raw=new V(300,32);
            pointer=new RoadPointer(raw,10,0);
            Assert.AreEqual(raw,pointer.Resolve(g,V.Zero,V.UnitX,false,true,false,true,true,
                out _,out _,out _));
            Assert.AreEqual(RoadNetwork.Grid(raw),pointer.Resolve(g,V.Zero,V.UnitX,true,true,true,true,true,
                out _,out _,out _));
        }

        [Test]
        public void AngleAndBoundaryRequireScreenProximity()
        {
            var g=Flat();
            var p=new V(200,2);
            V Align(float gap) => new RoadPointer(p,8,0,(q,l)=>gap).Resolve(g,V.Zero,V.UnitX,
                false,false,false,true,false,out _,out _,out _);
            Assert.AreEqual(0,Align(5).Y,.001f);
            Assert.AreEqual(p,Align(5.1f));
            var border=new V(RegionMap.Limit-3,55);
            V Border(float gap) => new RoadPointer(border,8,0,(q,l)=>gap).Resolve(g,null,V.UnitX,
                false,true,false,true,true,out _,out _,out _);
            Assert.AreEqual(RegionMap.Limit,Border(10).X);
            Assert.AreEqual(border,Border(11));
        }

        [Test]
        public void RoadSnapPrefersNearbyCentrelineAndUsesDeckHeight()
        {
            var g=Flat();
            Add(g,RoadKind.Avenue,V.Zero,new V(150,0),level:9);
            V raw=new V(9,1);
            var aim=new RoadPointer(raw,12,0,(q,l)=>l==9?V.Distance(raw,q):100);
            Assert.IsTrue(aim.TryRoad(g,false,out _,out var p,out _));
            Assert.AreEqual(new V(9,0),p);
            Assert.IsFalse(aim.TryRoad(g,true,out _,out _,out _));
            var near=new RoadPointer(new V(2,1),12,9);
            Assert.IsTrue(near.TryRoad(g,true,out _,out p,out _));
            Assert.AreEqual(V.Zero,p);
        }

        [TestCaseSource(nameof(Kinds))]
        public void SlopedCurveHasOnePavedSurfacePerSample(RoadKind kind)
        {
            var map=new RegionMap();
            var g=new RoadNetwork(map.NaturalHeight);
            Add(g,kind,new V(705,-565),new V(895,-388),new V(755,-415));
            map.Grade(g);
            var mesh=new RoadGeometry(map);
            mesh.Render(g,false);
            AssertPavementFaces(mesh);
            // Sample the hillside where the terrain mesh changes planes.
            const int size=160;
            var samples=new byte[size*size];
            int walks=0,asphalt=0;
            for(int j=0;j<mesh.Indices.Count;j+=3)
            {
                var a=mesh.Vertices[mesh.Indices[j]];
                if(a.Rgb!=0x555e63 && a.Rgb!=0xc9c8bb) continue;
                var b=mesh.Vertices[mesh.Indices[j+1]];
                var c=mesh.Vertices[mesh.Indices[j+2]];
                V origin=new V(720,-495);
                V low=(V.Min(a.Point,V.Min(b.Point,c.Point))-origin)*4;
                V high=(V.Max(a.Point,V.Max(b.Point,c.Point))-origin)*4;
                V u=b.Point-a.Point,v=c.Point-a.Point;
                float det=u.X*v.Y-u.Y*v.X;
                for(int y=Math.Max(0,(int)low.Y);y<size && y<=high.Y;y++)
                for(int x=Math.Max(0,(int)low.X);x<size && x<=high.X;x++)
                {
                    V p=origin+new V(x,y)*.25f,r=p-a.Point;
                    float s=(r.X*v.Y-r.Y*v.X)/det,t=(u.X*r.Y-u.Y*r.X)/det;
                    if(s<=.0001f || t<=.0001f || s+t>=.9999f) continue;
                    int i=y*size+x;
                    if(samples[i]!=0) Assert.Fail("Overlapping pavement at "+p);
                    samples[i]=1;
                    if(a.Rgb==0x555e63) asphalt++;
                    else
                    {
                        walks++;
                        float surface=a.Y+s*(b.Y-a.Y)+t*(c.Y-a.Y);
                        if(surface<=map.Surface(p.X,p.Y)) Assert.Fail("Buried sidewalk at "+p);
                    }
                }
            }
            Assert.Greater(walks,100);
            Assert.Greater(asphalt,100);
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

        [TestCase(RoadKind.Alley)]
        [TestCase(RoadKind.Street)]
        [TestCase(RoadKind.Avenue)]
        [TestCase(RoadKind.Boulevard)]
        public void BridgeQuoteDeckAndRiverbedSurviveEdits(RoadKind kind)
        {
            var map=new RegionMap();
            var g=new RoadNetwork(map.NaturalHeight);
            var p=new RoadPath();
            p.Trace(new V(380,0),null,new V(-400,0),kind,0);
            Assert.AreEqual(RoadError.None,g.Check(p));
            Assert.Greater(p.BridgeMetres,100);
            int cost=p.Cost;
            Assert.AreEqual(Math.Ceiling((p.Length+2*p.BridgeMetres)*p.Spec.PerMetre),cost);
            Assert.AreEqual(RoadError.None,g.Build(p));
            map.Grade(g);
            Assert.AreEqual(1000000-cost,g.Funds);
            var edge=g.Edges.Single();
            Assert.AreEqual(cost,edge.Price);
            Assert.IsTrue(g.HasBridges);
            var mesh=new RoadGeometry(map);
            mesh.Render(g,false);
            var water=mesh.Vertices.Where(v=>v.Rgb==0x555e63 && map.NaturalHeight(v.Point.X,v.Point.Y)<0).ToArray();
            Assert.Greater(water.Length,100);
            foreach(var v in water)
            {
                Assert.AreEqual(map.NaturalHeight(v.Point.X,v.Point.Y),map.Height(v.Point.X,v.Point.Y),.001);
                Assert.AreEqual(p.DeckAt(380-v.Point.X).Height+.28f,v.Y,.01);
                Assert.Greater(v.Y,6);
            }
            Assert.IsTrue(mesh.Indices.All(i=>i>=0 && i<mesh.Vertices.Count));
            Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0x767d7b && v.Y<0));
            Assert.IsFalse(mesh.Canopies.Any(c=>map.Height(c.Point.X,c.Point.Y)<0));
            foreach(var tree in mesh.Canopies)
                Assert.AreEqual(0,p.DeckAt(380-tree.Point.X).Weight,.001);
            Assert.IsTrue(g.Remove(edge));
            Assert.IsFalse(g.HasBridges);
            Assert.IsTrue(g.Undo() && g.HasBridges && g.Undo());
            Assert.AreEqual(1000000,g.Funds);
            Assert.IsTrue(g.Redo() && g.HasBridges);
            Assert.AreEqual(cost,g.Edges.Single().Price);
        }

        [Test]
        public void RejectShortApproachAndUnaffordableBridgeWithoutEditing()
        {
            var g=new RoadNetwork((x,z)=>Math.Abs(x)<=20?-15:1,2400);
            Assert.AreEqual(RoadError.Water,g.Build(Line(0,0,120,0)));
            Assert.AreEqual(RoadError.Approach,g.Build(Line(-26,0,120,0)));
            var p=Line(-120,0,120,0);
            Assert.AreEqual(RoadError.Funds,g.Build(p));
            Assert.Greater(p.Cost,2400);
            Assert.AreEqual(0,g.Revision);
            Assert.AreEqual(2400,g.Funds);
            p.Trace(new V(50,0),null,new V(120,0),RoadKind.Street,0);
            Assert.AreEqual(560,p.Cost);
            Assert.AreEqual(RoadError.None,g.Build(p));
            Assert.IsFalse(g.HasBridges);
        }

        [Test]
        public void BridgeCanSplitOnLandAndUpgradeWithoutLosingSpanOrCreatingWaterJunction()
        {
            var g=new RoadNetwork((x,z)=>Math.Abs(x)<=20 && Math.Abs(z)<=20?-3:5);
            var p=Line(-250,0,250,0);
            Assert.AreEqual(RoadError.None,g.Build(p));
            Assert.AreEqual(RoadError.BridgeJunction,g.Build(Line(0,-120,0,120)));
            Assert.AreEqual(RoadError.None,g.Build(Line(-170,0,-170,80)));
            Assert.IsTrue(g.PickEdge(V.Zero,out var bridge));
            Assert.AreEqual(p.BridgeMetres,bridge.BridgeMetres);
            int budget=g.Funds;
            Assert.AreEqual(RoadError.None,g.Upgrade(bridge,RoadKind.Avenue,false,out var preview,out var quote));
            Assert.AreEqual(preview.Cost-bridge.Price,quote);
            Assert.AreEqual(budget,g.Funds);
            Assert.AreEqual(RoadError.None,g.Upgrade(bridge,RoadKind.Avenue));
            Assert.AreEqual(budget-quote,g.Funds);
            Assert.IsTrue(g.PickEdge(V.Zero,out bridge));
            Assert.AreEqual(preview.Cost,bridge.Price);
            Assert.IsTrue(g.Remove(bridge));
            Assert.IsFalse(g.HasBridges);
            Assert.IsTrue(g.PickEdge(new V(-200,0),out _));
            Assert.IsTrue(g.Undo() && g.HasBridges);
        }

        [Test]
        public void ReverseTrafficUsesCurvedDeckAcrossTwoChannels()
        {
            var g=new RoadNetwork((x,z)=>Math.Abs(Math.Abs(x)-160)<40?-15:3);
            var p=new RoadPath();
            p.Trace(new V(420,0),new V(0,160),new V(-420,0),RoadKind.Street,3);
            Assert.AreEqual(RoadError.None,g.Build(p));
            Assert.AreEqual(2,p.Bridges.Count);
            Assert.AreEqual(RoadError.None,g.Build(Line(-1024,0,-420,0,3)));
            var sim=new TrafficSimulation(g);
            sim.SetDemand(TrafficDemand.Off);
            Assert.IsTrue(sim.Dispatch(2,0));
            int samples=0;
            for(int i=0;i<6500 && sim.Count>0;i++)
            {
                sim.Step();
                if(!sim.TryPose(0,.5f,out var car) || Math.Abs(Math.Abs(car.Position.X)-160)>30) continue;
                Assert.AreEqual(3,car.Level);
                Assert.GreaterOrEqual(car.Deck.Surface(0),5.99f);
                Assert.LessOrEqual(Math.Abs(car.Front.Height-car.Rear.Height),.65f);
                samples++;
            }
            Assert.Greater(samples,250);
            Assert.AreEqual(1,sim.Completed);
        }
    }
}
