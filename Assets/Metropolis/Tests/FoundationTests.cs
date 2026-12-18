using System;
using NUnit.Framework;

namespace Metropolis.Foundation.Tests
{
    public sealed class FoundationTests
    {
        [Test]
        public void TwoFingerScrollAccumulatesBothAxesWithoutZoom()
        {
            var frame = new MapGestures();
            frame.Scroll(8,0,true,true,false);
            frame.Scroll(0,-6,true,true,false);
            frame.Scroll(-2,3,true,true,false);
            frame.Resolve(false,out var x,out var y,out var zoom,out var pinch);
            Assert.AreEqual(6,x);
            Assert.AreEqual(-3,y);
            Assert.AreEqual(0,zoom);
            Assert.IsFalse(pinch);
        }

        [Test]
        public void SpreadZoomsInAndPinchZoomsOutWithoutMomentum()
        {
            var frame = new MapGestures();
            frame.Scroll(11,-2,true,false,true);
            frame.Magnify(.15);
            frame.Magnify(.05);
            frame.Resolve(false,out var x,out var y,out var zoom,out var pinch);
            Assert.IsTrue(pinch);
            Assert.AreEqual(-.2,zoom,.00001);
            Assert.AreEqual(0,x);
            Assert.AreEqual(0,y);
            frame = default;
            frame.Magnify(-.2);
            frame.Resolve(false,out _,out _,out zoom,out pinch);
            Assert.IsTrue(pinch);
            Assert.AreEqual(.2,zoom,.00001);
        }

        [Test]
        public void MouseWheelChangesRangeOnly()
        {
            var frame = new MapGestures();
            frame.Scroll(3,1,false,false,false);
            frame.Resolve(false,out var x,out var y,out var zoom,out var pinch);
            Assert.AreEqual(0,x);
            Assert.AreEqual(0,y);
            Assert.IsFalse(pinch);
            Assert.AreEqual(-.14,zoom,.00001);
            frame = default;
            frame.Scroll(0,-10,true,false,false);
            frame.Resolve(false,out _,out _,out zoom,out _);
            Assert.Greater(zoom,0);
        }

        [Test]
        public void ReducedMotionIgnoresInertiaButKeepsFingerMovement()
        {
            var frame = new MapGestures();
            frame.Scroll(double.NaN,0,true,true,false);
            frame.Magnify(double.PositiveInfinity);
            Assert.IsFalse(frame.HasInput);
            frame.Scroll(1,2,true,true,false);
            frame.Scroll(3,4,true,false,true);
            frame.Resolve(false,out var x,out var y,out _,out _);
            Assert.AreEqual(4,x);
            Assert.AreEqual(6,y);
            frame.Resolve(true,out x,out y,out _,out _);
            Assert.AreEqual(1,x);
            Assert.AreEqual(2,y);
        }

        [Test]
        public void FramePercentilesUseTheLatestSamplesOnly()
        {
            var history = new FrameTimes();
            history.Record(9000000);
            for (int i = 1; i <= 200; i++) history.Record(1000*i);
            history.Percentiles(out var p95, out var p99);
            Assert.AreEqual(190d,p95);
            Assert.AreEqual(198d,p99);
            history.Clear();
            history.Record(1234);
            history.Percentiles(out p95, out p99);
            Assert.AreEqual(1.234,p95,.00001);
            Assert.AreEqual(p95,p99);
        }

        [TestCase(24)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void SameTenSecondsAtDifferentFrameRates(int fps)
        {
            var c = new SimulationClock();
            long prior = 0;
            for (long i = 1; i <= 10*fps; i++)
            {
                long now = 1000000*i/fps;
                c.Advance(now-prior);
                prior = now;
            }
            Assert.AreEqual(300L,c.Tick);
            Assert.AreEqual(0L,c.Backlog);
            Assert.AreEqual(0d,c.Alpha);
        }

        [Test]
        public void PauseAndSpeedPreserveFractionalProgress()
        {
            var c = new SimulationClock();
            c.Advance(50000);
            Assert.AreEqual(.5,c.Alpha);
            c.TogglePause();
            double render = c.RenderSeconds;
            Assert.AreEqual(0,c.Advance(10000000));
            Assert.AreEqual(render,c.RenderSeconds);
            c.SetSpeed(2);
            c.Advance(25000);
            Assert.AreEqual(3L,c.Tick);
            Assert.AreEqual(0d,c.Alpha);
            c.SetSpeed(4);
            c.Advance(25000);
            Assert.AreEqual(6L,c.Tick);
        }

        [Test]
        public void BacklogIsBoundedPerFrameButNeverDiscarded()
        {
            var c = new SimulationClock();
            c.SetSpeed(4);
            Assert.AreEqual(12,c.Advance(1000000));
            Assert.AreEqual(108L,c.Backlog);
            c.TogglePause();
            Assert.AreEqual(0,c.Advance(1000000));
            Assert.AreEqual(108L,c.Backlog);
            c.TogglePause();
            for (int i = 0; i < 9; ++i) c.Advance(0);
            Assert.AreEqual(120L,c.Tick);
            Assert.AreEqual(0L,c.Backlog);
        }

        [Test]
        public void CadencesMatchSimulationTime()
        {
            var c = new SimulationClock();
            var s = new TickScheduler();
            c.Stepped += s.Dispatch;
            int a=0,b=0,d=0,e=0,f=0;
            s.EveryTick += tick => a++;
            s.EveryThird += tick => b++;
            s.EverySixth += tick => d++;
            s.EachSecond += tick => e++;
            s.EveryFiveSeconds += tick => f++;
            for (int i = 0; i < 100; i++) c.Advance(100000);
            Assert.AreEqual(300,a); Assert.AreEqual(100,b); Assert.AreEqual(50,d);
            Assert.AreEqual(10,e); Assert.AreEqual(2,f);
        }

        [Test]
        public void InvalidCommandsLeaveClockUnchanged()
        {
            var c = new SimulationClock();
            Assert.Throws<ArgumentOutOfRangeException>(() => c.SetSpeed(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Advance(-1));
            Assert.Throws<OverflowException>(() => c.Advance(long.MaxValue));
            Assert.AreEqual(1,c.Speed);
            Assert.AreEqual(0L,c.Tick);
            Assert.AreEqual(0L,c.Backlog);
        }

        [Test]
        public void RebuiltRegionMatchesAcrossAllTileBoundaries()
        {
            var a = new RegionMap();
            var b = new RegionMap();
            int wet = 0, dry = 0;
            for (int j=0; j<=RegionMap.Cells; j++)
            for (int i=0; i<=RegionMap.Cells; i++)
            {
                float h = a.Vertex(i,j);
                if (h != b.Vertex(i,j)) Assert.Fail("Non-repeatable height");
                if (h > 0) dry++; else wet++;
                if (i%RegionMap.Tile == 0 || j%RegionMap.Tile == 0)
                {
                    if (h != a.Height(i*RegionMap.Pitch-RegionMap.Half,j*RegionMap.Pitch-RegionMap.Half))
                        Assert.Fail("Tile boundary mismatch");
                }
            }
            Assert.IsTrue(wet>0 && dry>0);
        }

        [Test]
        public void GroundSamplingUsesBothMeshTriangles()
        {
            var map = new RegionMap();
            int i=150, j=175;
            float x=i*RegionMap.Pitch-RegionMap.Half, z=j*RegionMap.Pitch-RegionMap.Half;
            float shared = .25f*(map.Vertex(i+1,j)+map.Vertex(i,j+1));
            Assert.AreEqual(shared+.5f*map.Vertex(i,j),map.Height(x+2,z+2),.0001);
            Assert.AreEqual(shared+.5f*map.Vertex(i+1,j+1),map.Height(x+6,z+6),.0001);
            Assert.AreEqual(0f,map.Surface(-2000,-2000));
        }

        [Test]
        public void MinimapRoundTripsAndCameraStaysInsideSurvey()
        {
            for (int x=-1536; x<=1536; x+=8)
                Assert.AreEqual(x,RegionMap.ToWorld(RegionMap.ToMap(x)),.001);
            Assert.AreEqual(1024f,RegionMap.Bound(2400));
            Assert.AreEqual(-1024f,RegionMap.Bound(-2500));
        }
    }
}
