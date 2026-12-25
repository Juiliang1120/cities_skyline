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
        readonly SimulationClock clock = new SimulationClock();
        readonly TickScheduler scheduler = new TickScheduler();
        GameObject rig;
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
                selection = null;
                lines = false;
                frames = 0;
                stepCost = 0;
                history.Clear();
                rig = new GameObject("Survey rig");
                rig.transform.SetParent(transform,false);
                rig.SetActive(false);
                if(taipei)
                {
                    var grid=Resources.Load<TextAsset>("Atlas/Taipei");
                    if(!grid) throw new InvalidOperationException("Taipei elevation grid unavailable.");
                    region=new RegionMap(new TaipeiTerrain(grid.bytes));
                }
                else region = new RegionMap();
                bool editable=construction || traffic;
                land = new Landscape(transform,region,editable);
                if(editable) roads=new RoadTool(transform,region,land,traffic);
                if(traffic)
                {
                    roads.BuildTrafficExample();
                    flow=new TrafficSimulation(roads.Network);
                    vehicles=new TrafficMesh(transform,region);
                    scheduler.EveryTick+=StepTraffic;
                }
                orbit = new SurveyCamera(rig.AddComponent<Camera>(),region);
                // PanelSettings checks its theme during OnEnable, before CreateInstance returns.
                var template = Resources.Load<PanelSettings>("Atlas/WorldPanel");
                if (!template || !template.themeStyleSheet)
                    throw new InvalidOperationException("WorldPanel requires the Atlas runtime theme.");
                panel = Instantiate(template);
                var document = rig.AddComponent<UIDocument>();
                document.panelSettings = panel;
                rig.SetActive(true);
                command = Command;
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
                MacGestures.Start();
#endif
                ui = new AtlasHud(document,orbit,land.Overview,command,Select,roads,roadArt,flow,taipei);
                if(traffic) TrafficView(!taipei);
                else if (construction)
                {
                    orbit.Focus(300,-80);
                    orbit.Zoom(-.28f);
                    orbit.Move(1,true);
                }
                clock.Stepped += scheduler.Dispatch;
                if (typography) ui.Modal("type");
                ui.Buttons(clock,lines);
                ui.Refresh(clock,string.Empty);
                previous = sampleTime = Now;
                sampleTick = clock.Tick;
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

        void StepTraffic(long tick) => flow.Step();

        void TrafficView(bool entrance=false)
        {
            orbit.Reset();
            if(taipei)
            {
                orbit.Focus(0,-200);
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
            if (reviewing) return;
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
            if (reviewing) return;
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
                case "max": clock.SetSpeed(4); break;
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
            long now = Now;
            long elapsed = Math.Max(0,now-previous);
            previous = now;
            history.Record(elapsed);
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            clock.Advance(elapsed);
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
            clock.Stepped -= scheduler.Dispatch;
            if (rig) { rig.SetActive(false); Destroy(rig); }
            if (panel) Destroy(panel);
            scheduler.EveryTick-=StepTraffic;
            vehicles?.Dispose(); vehicles=null; flow=null;
            roads?.Dispose(); roads=null;
            land?.Dispose();
            land = null;
            region = null;
            ui = null;
            orbit = null;
        }
    }
}
