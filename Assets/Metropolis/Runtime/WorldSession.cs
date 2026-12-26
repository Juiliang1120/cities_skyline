using System;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;

namespace Metropolis.Foundation
{
    [DisallowMultipleComponent]
    public sealed partial class WorldSession : MonoBehaviour
    {
        [SerializeField] bool typography = false;
        [SerializeField] bool construction = false;
        [SerializeField] RoadArt roadArt = new RoadArt();
        [SerializeField] bool traffic = false;
        [SerializeField] bool taipei = false;
        TrafficSimulation flow;
        TrafficMesh vehicles;
        RoadTool roads;
        SimulationClock clock;
        MapMenu maps;
        CityRun city;
        CityMap? pending;
        int requestedFrame;
        GameObject world,rig;
        PanelSettings panel;
        Landscape land;
        RegionMap region;
        SurveyCamera orbit;
        AtlasHud ui;
        Vector3? selection;
        long previous, sampleTime, sampleTick;
        int frames, priorFrameRate;
        readonly FrameTimes history = new FrameTimes();
        long stepCost;
        bool lines;
        Action<string> command;

        static long Now => (long)(Time.realtimeSinceStartupAsDouble * 1000000);

        void OnEnable()
        {
            try
            {
                priorFrameRate = Application.targetFrameRate;
                Application.targetFrameRate = 60;
                command=Command;
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
                MacGestures.Start();
#endif
                if(traffic) maps=new MapMenu();
                Mount(maps?.Atlas.Open(taipei ? CityMap.Keelung : CityMap.JadeInlet));
                if(traffic && Array.IndexOf(Environment.GetCommandLineArgs(),"-trafficReview")>=0)
                    StartCoroutine(ReviewTraffic());
                else if (!traffic && construction && Array.IndexOf(Environment.GetCommandLineArgs(),"-roadsReview")>=0)
                    StartCoroutine(ReviewRoads());
            }
            catch
            {
                enabled = false;
                throw;
            }
        }

        void Mount(CityRun next,AtlasHud prior=null)
        {
            city=next;
            selection=null;
            lines=false;
            frames=0;
            stepCost=0;
            history.Clear();
            region=city?.Terrain ?? new RegionMap();
            clock=city?.Clock ?? new SimulationClock();
            flow=city?.Traffic;
            world=new GameObject("Active city");
            world.transform.SetParent(transform,false);
            rig=new GameObject("Survey rig");
            rig.transform.SetParent(world.transform,false);
            rig.SetActive(false);
            bool editable=construction || traffic;
            land=new Landscape(world.transform,region,editable);
            if(editable) roads=new RoadTool(world.transform,region,land,city?.Roads);
            if(traffic)
            {
                roads.RestoreNetwork();
                vehicles=new TrafficMesh(world.transform,region);
            }
            orbit=new SurveyCamera(rig.AddComponent<Camera>(),region);
            var template=Resources.Load<PanelSettings>("Atlas/WorldPanel");
            if(!template || !template.themeStyleSheet)
                throw new InvalidOperationException("WorldPanel requires the Atlas runtime theme.");
            panel=Instantiate(template);
            var document=rig.AddComponent<UIDocument>();
            document.panelSettings=panel;
            rig.SetActive(true);
            if(traffic && !maps.RestoreView(city.Id,orbit))
                TrafficView(city.Id==CityMap.JadeInlet);
            else if(!traffic && construction)
            {
                orbit.Focus(300,-80);
                orbit.Zoom(-.28f);
                orbit.Move(1,true);
            }
            ui=new AtlasHud(document,orbit,land.Overview,command,Select,roads,roadArt,city,maps,prior);
            if(typography) ui.Modal("type");
            ui.Buttons(clock,lines);
            ui.Refresh(clock,string.Empty);
            vehicles?.Draw(flow,(float)clock.Alpha,orbit.Eye);
            previous=sampleTime=Now;
            sampleTick=clock.Tick;
        }

        // Switch outside the UI Toolkit click callback. Keep the old simulation
        // intact until the requested grid and road example have been validated.
        void SwitchCity(CityMap id)
        {
            pending=null;
            var prior=ui;
            var old=city;
            try
            {
                var next=maps.Atlas.Open(id);
                maps.SaveView(old.Id,orbit);
                Unmount();
                Mount(next,prior);
            }
            catch(Exception error)
            {
                Debug.LogException(error);
                if(ui!=prior)
                {
                    Unmount();
                    Mount(old,prior);
                }
                ui.Modal("maps");
                ui.MapError();
                previous=Now;
            }
        }

        void TrafficView(bool entrance=false)
        {
            orbit.Reset();
            if(city.Id!=CityMap.JadeInlet)
            {
                orbit.Focus(0,city.Id==CityMap.Tamsui ? 0 : -200);
                orbit.Zoom(.42f);
                orbit.Drag(new Vector2(-18/.27f,-12/.22f),Screen.height,true);
                orbit.Move(1,true);
                return;
            }
            if(entrance)
            {
                orbit.Focus(RegionMap.Limit-56,-130);
                orbit.Zoom(-.8f); orbit.Zoom(-.7f);
            }
            else
            {
                orbit.Focus(360,-150);
                orbit.Zoom(-.69f);
            }
            orbit.Drag(new Vector2(-18/.27f,-17/.22f),Screen.height,true);
            orbit.Move(1,true);
        }

        void Select(Vector2 uv)
        {
            if (reviewing || ui.IsModal || pending.HasValue) return;
            if (roads!=null && roads.Active)
            {
                if (!ui.Hidden && !ui.IsModal) ui.PointRoad(uv,true);
                return;
            }
            if (!orbit.Pick(uv,out var point,roads?.Network)) { Command("clear"); return; }
            point.y = region.Height(point.x,point.z);
            selection = point;
            land.Select(point);
            ui.Selection(point);
        }

        void Command(string id)
        {
            if (reviewing || pending.HasValue) return;
            if(ui.ChoosingMap && MapMenu.TryTarget(id,out var destination))
            {
                if(destination!=city.Id)
                {
                    pending=destination;
                    requestedFrame=Time.frameCount;
                    ui.MapLoading(destination);
                }
                return;
            }
            if(id=="maps" || id=="mapSettings")
            {
                if(traffic) ui.Modal("maps");
                return;
            }
            if(ui.ChoosingMap && id!="close" && id!="escape") return;
            if (ui.RoadCommand(id))
            {
                if(roads.Active && selection.HasValue) { selection=null; land.Deselect(); ui.Selection(null); }
                return;
            }
            if (id == "escape")
                id = ui.IsModal ? "close" : ui.Hidden ? "hide" : "clear";
            if (ui.IsModal && id != "close" && id != "type" && id != "motion" &&
                id != "larger" && id != "smaller" && id != "faster" && id != "slower") return;
            switch (id)
            {
                case "pause": clock.TogglePause(); break;
                case "normal": clock.SetSpeed(1); break;
                case "fast": clock.SetSpeed(2); break;
                case "max": clock.SetSpeed(SimulationClock.MaxSpeed); break;
                case "lines": lines = !lines; land.Contours(lines); break;
                case "home": if(traffic) TrafficView(); else orbit.Reset(); break;
                case "focus":
                    if (selection.HasValue) orbit.Focus(selection.Value.x,selection.Value.z);
                    break;
                case "clear": selection = null; land.Deselect(); ui.Selection(null); break;
                default: ui.Handle(id); break;
            }
            ui.Buttons(clock,lines);
        }

        // RenderMesh submissions expire each frame, even while review captures freeze simulation.
        void LateUpdate()
        {
            // Also runs after the automated review advances the clock.
            double seconds=clock.RenderSeconds;
            var light=new Daylight(seconds);
            orbit.SetSky(light);
            land.Animate(seconds,light);
            vehicles?.Submit();
        }

        void Update()
        {
            if (reviewing) { ui.Resize(); return; }
            if(pending.HasValue)
            {
                if(Time.frameCount!=requestedFrame) SwitchCity(pending.Value);
                return;
            }
            long now = Now;
            long elapsed = Math.Max(0,now-previous);
            previous = now;
            history.Record(elapsed);
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            if(!ui.ChoosingMap) clock.Advance(elapsed);
            stepCost += System.Diagnostics.Stopwatch.GetTimestamp() - start;
            ui.Resize();
            float dt = Mathf.Min(.1f,elapsed*.000001f);
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
            ui.ReadMacGestures();
#endif
            if (Application.isFocused) orbit.KeyboardInput(dt,command,ui.IsModal);
            orbit.Move(dt);
            ui.RoadFrame();
            if(flow!=null)
            {
                flow.Synchronize();
                vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
            }
            frames++;
            if (now-sampleTime < 250000) return;
            double seconds = (now-sampleTime)*.000001;
            string stats = string.Empty;
            if (ui.Stats && !ui.Hidden)
            {
                history.Percentiles(out var p95,out var p99);
                var steps = clock.Tick-sampleTick;
                string cost = steps == 0 ? "--" :
                    (1e6*stepCost/System.Diagnostics.Stopwatch.Frequency/steps).ToString("F2");
                stats = $"FPS {frames/seconds,5:F1}   Frame {1000*seconds/frames,5:F1} ms\n" +
                    $"P95 {p95:F1}   P99 {p99:F1} ms\n" +
                    $"Clock {cost} us/tick\n" +
                    $"Tick {clock.Tick}   {(clock.Tick-sampleTick)/seconds:F1} Hz\n" +
                    $"Backlog {clock.Backlog}   Speed { (clock.Paused ? 0 : clock.Speed)}x\n" +
                    $"Unity {Profiler.GetTotalAllocatedMemoryLong()/1048576d:F1} MiB\n" +
                    $"Trees {land.Trees:N0}   Tiles {RegionMap.Cells/RegionMap.Tile * (RegionMap.Cells/RegionMap.Tile)}";
            }
            ui.Refresh(clock,stats);
            frames = 0;
            stepCost = 0;
            sampleTime = now;
            sampleTick = clock.Tick;
        }

        void OnApplicationFocus(bool focus)
        {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
            MacGestures.Drain();
#endif
            if (!focus) ui?.CancelDrag();
        }

        void OnDisable()
        {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
            MacGestures.Stop();
#endif
            StopAllCoroutines();
            reviewing = false;
            Application.targetFrameRate = priorFrameRate;
            pending=null;
            Unmount();
            maps?.Dispose();
            maps=null;
        }

        void Unmount()
        {
            if(world) world.SetActive(false);
            if(panel) Destroy(panel);
            vehicles?.Dispose(); vehicles=null; flow=null;
            roads?.Dispose(); roads=null;
            land?.Dispose();
            land = null;
            region = null;
            ui = null;
            orbit = null;
            if(world) Destroy(world);
            world=rig=null;
            panel=null;
            city=null;
            clock=null;
        }
    }
}
