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
