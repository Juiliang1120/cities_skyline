using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Metropolis.Foundation
{
    public sealed partial class WorldSession
    {
        bool reviewing;

        // Opt-in, fresh Player session. Exercise the same tool and mesh uploads as a manual build.
        IEnumerator ReviewRoads()
        {
            reviewing=true;
            try
            {
                string folder=Path.Combine(Application.persistentDataPath,"RoadReviews",
                    DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(folder);
                Debug.Log("Road review: "+folder);
                Camera camera=rig.GetComponent<Camera>();
                Vector3 Point(float x,float z) => new Vector3(x,region.Surface(x,z),z);
                void Click(Vector3 p) => roads.Point(p,6,true);
                void Preview(Vector3 p,RoadError expected)
                {
                    roads.Point(p,6,false);
                    if(!roads.Visible || roads.Error!=expected)
                        throw new InvalidOperationException("Road preview: expected "+expected+", got "+roads.Error);
                    ui.ReviewState(camera,p);
                }
                yield return null;
                yield return Capture(folder,"01-town");
                ui.RoadCommand("road");
                yield return null;
                var end=Point(240,120);
                Click(Point(240,-310));
                Preview(end,RoadError.None);
                yield return Capture(folder,"02-street");
                Click(end);
                if(roads.Network.Edges.Count!=1) throw new InvalidOperationException("Street not built");
                roads.Cancel();
                var junction=Point(240,-120);
                Click(junction);
                Preview(Point(0,-120),RoadError.Water);
                yield return Capture(folder,"03-water");
                roads.Cancel();
                ui.RoadCommand("road3");
                ui.RoadCommand("curve");
                ui.ReviewState(camera,tooltip:3);
                yield return Capture(folder,"04-boulevard");
                Click(junction);
                Click(Point(380,-120));
                var tip=Point(480,50);
                Preview(tip,RoadError.None);
                yield return Capture(folder,"05-curve");
                Click(tip);
                if(roads.Network.Edges.Count!=3) throw new InvalidOperationException("Junction not built");
                ui.RoadCommand("road");
                orbit.Focus(262,-120);
                orbit.Zoom(-.8f);
                orbit.Zoom(-.65f);
                orbit.Move(1,true);
                ui.Refresh(clock,string.Empty);
                yield return Capture(folder,"06-junction");
                ui.RoadCommand("network");
                ui.Handle("language");
                ui.Refresh(clock,string.Empty);
                yield return Capture(folder,"07-network");
                ui.Handle("language");
                ui.RoadCommand("network");
                // Independent extensions on the east plateau. Keep the T junction
                // intact and leave the whole route available for manual inspection.
                ui.RoadCommand("road");
                int before=roads.Network.Paths.Count;
                for(int i=0;i<4;i++)
                {
                    float z=-80-52*i;
                    ui.RoadCommand("road"+i);
                    ui.RoadCommand("straight");
                    Click(Point(685,z)); Click(Point(756,z));
                    Click(Point(818,z));
                    ui.RoadCommand("curve");
                    Click(Point(865,z)); Click(Point(910,z+24));
                    roads.Cancel();
                    if(roads.Network.Paths.Count!=before+3*(i+1))
                        throw new InvalidOperationException("Road extension failed: "+roads.Kind+" "+roads.Error);
                }
                ui.RoadCommand("road");
                orbit.Reset();
                orbit.Focus(798,-174);
                orbit.Zoom(-.8f);
                orbit.Zoom(-.35f);
                orbit.Drag(new Vector2(-18/.27f,-28/.22f),Screen.height,true);
                orbit.Move(1,true);
                ui.Refresh(clock,string.Empty);
                yield return Capture(folder,"08-continuations");
                ui.Selection(Point(722,-132));
                yield return Capture(folder,"09-road-details");
                ui.Selection(null);
                ui.RoadCommand("road");
                ui.RoadCommand("upgrade");
                ui.RoadCommand("road2");
                var mid=Point(786,-132);
                Preview(mid,RoadError.None);
                yield return Capture(folder,"10-upgrade-preview");
                int funds=roads.Network.Funds;
                int difference=roads.Difference;
                Click(mid);
                if(difference<=0 || roads.Network.Funds!=funds-difference)
                    throw new InvalidOperationException("Upgrade amount did not match preview");
                ui.RoadCommand("undo");
                if(roads.Network.Funds!=funds) throw new InvalidOperationException("Undo upgrade");
                ui.RoadCommand("redo");
                if(roads.Network.Funds!=funds-difference) throw new InvalidOperationException("Redo upgrade");
                ui.RoadCommand("road");
                yield return Capture(folder,"11-upgraded");
                ui.RoadCommand("undo");
                ui.RoadCommand("demo");
                var south=Point(240,-230);
                Preview(south,RoadError.None);
                if(!roads.HasTarget || Math.Abs(roads.TargetLength-190)>.01f)
                    throw new InvalidOperationException("Expected the 190 m southern segment");
                Click(south);
                bool Exists(float z) => roads.Network.PickEdge(new System.Numerics.Vector2(240,z),out _);
                if(Exists(-230) || !Exists(0) || roads.Network.Funds!=funds)
                    throw new InvalidOperationException("Segment removal changed its neighbour or funds");
                ui.RoadCommand("undo");
                if(!Exists(-230)) throw new InvalidOperationException("Undo removal");
                ui.RoadCommand("redo");
                if(Exists(-230)) throw new InvalidOperationException("Redo removal");
                ui.RoadCommand("undo");
                ui.RoadCommand("demo");
                Debug.Log("Road review captured: "+folder);
                Application.OpenURL(new Uri(folder+Path.DirectorySeparatorChar).AbsoluteUri);
            }
            finally
            {
                previous=sampleTime=Now;
                reviewing=false;
            }
        }

        static IEnumerator Capture(string folder,string name)
        {
            // Let layout and the new mesh reach the display before reading the composited frame.
            yield return null;
            yield return new WaitForEndOfFrame();
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            if (!image) throw new InvalidOperationException("Screen capture failed: "+name);
            try { File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG()); }
            finally { Destroy(image); }
        }
    }
}
