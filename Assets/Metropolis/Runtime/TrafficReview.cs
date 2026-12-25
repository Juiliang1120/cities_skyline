using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Metropolis.Foundation
{
    public sealed partial class WorldSession
    {
        IEnumerator ReviewTraffic()
        {
            reviewing=true;
            try
            {
                string folder=Path.Combine(Application.persistentDataPath,"TrafficReviews",
                    DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(folder);
                void Run(int seconds)
                {
                    for(int i=0;i<seconds*10;i++) clock.Advance(100000);
                    vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
                    ui.Refresh(clock,string.Empty);
                }
                yield return null;
                Run(3);
                if(!flow.TryPose(0,1,out var first) || first.Position.X<RegionMap.Limit-20 || first.Forward.X>=0)
                    throw new InvalidOperationException("Missing inbound traffic at east boundary");
                yield return Capture(folder,"00-entry");
                TrafficView();
                Run(207);
                if(flow.Completed==0 || flow.Count==0) throw new InvalidOperationException("No test traffic");
                yield return Capture(folder,"01-traffic");
                ui.RoadCommand("flowHeavy");
                ui.Handle("language");
                orbit.Focus(440,-130);
                orbit.Zoom(-.8f); orbit.Zoom(-.46f); orbit.Move(1,true);
                Run(73);
                if(flow.Queued==0) throw new InvalidOperationException("No traffic queue");
                yield return Capture(folder,"02-junction");
                // Same simulation tick, now close enough to inspect the high-detail models.
                orbit.Focus(482,-126);
                orbit.Zoom(-.8f);
                orbit.Drag(new Vector2(36/.27f,32/.22f),Screen.height,true);
                orbit.Move(1,true);
                vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
                yield return Capture(folder,"02b-fleet");
                // At 330 seconds the northern extension and the original avenue share a queue.
                orbit.Focus(437.8f,30);
                orbit.Drag(new Vector2(-36/.27f,-39/.22f),Screen.height,true);
                orbit.Move(1,true);
                Run(47);
                yield return Capture(folder,"02c-queue-seam");
                ui.Handle("language");
                TrafficView();
                ui.RoadCommand("flowOff");
                for(int i=0;i<120 && flow.Count>0;i++)
                {
                    Run(10);
                    if(i%10==0) yield return null;
                }
                if(flow.Count!=0) throw new InvalidOperationException("Queue did not drain");
                yield return Capture(folder,"03-drained");
                ui.RoadCommand("flowNormal");
                var jade=city;
                long tick=clock.Tick;
                var view=orbit.View;
                ui.Modal("maps");
                yield return Capture(folder,"04-maps");
                SwitchCity(CityMap.Tamsui);
                if(city.Id!=CityMap.Tamsui || flow.EntranceCount!=4)
                    throw new InvalidOperationException("Missing Tamsui crossing");
                yield return Capture(folder,"05-tamsui");
                SwitchCity(CityMap.Keelung);
                if(city.Id!=CityMap.Keelung || flow.EntranceCount!=3)
                    throw new InvalidOperationException("Missing Keelung network");
                yield return Capture(folder,"06-keelung");
                SwitchCity(CityMap.JadeInlet);
                if(city!=jade || clock.Tick!=tick || !orbit.View.Equals(view))
                    throw new InvalidOperationException("Failed to resume Jade Inlet");
                yield return Capture(folder,"07-resumed");
                Debug.Log("Traffic review captured: "+folder);
                Application.OpenURL(new Uri(folder+Path.DirectorySeparatorChar).AbsoluteUri);
            }
            finally
            {
                previous=sampleTime=Now;
                sampleTick=clock.Tick;
                reviewing=false;
            }
        }
    }
}
