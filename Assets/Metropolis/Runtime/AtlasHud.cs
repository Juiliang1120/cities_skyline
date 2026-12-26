using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Metropolis.Foundation
{
    internal sealed partial class AtlasHud
    {
        readonly VisualElement root;
        readonly Dictionary<string, Button> tools = new Dictionary<string, Button>();
        readonly Dictionary<string, Label> labels = new Dictionary<string, Label>();
        readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        readonly VisualElement cursor, overview, surface;
        readonly PanelSettings panel;
        readonly Action<string> command;
        readonly SurveyCamera orbit;
        readonly Action<Vector2> pick;
        bool chinese, dragging, rotating;
        Vector2 origin, last;
        int pointer = -1;
        int scale = 100, width, height;
        string modal;
        Vector3? selected;
        long displayedMinute = -1;
        public bool Stats { get; private set; }
        public bool IsModal => modal != null;
        public bool Hidden { get; private set; }

        string L(string en, string tc) => chinese ? tc : en;
        void Text(string id, string en, string tc) => labels[id].text = L(en,tc);
        void Tool(string id, string en, string tc)
        {
            if(roads!=null && tools[id].Q(id+"Art")!=null) tools[id].tooltip=L(en,tc);
            else tools[id].text=L(en,tc);
        }
        void Show(string id, bool visible) => root.Q(id).style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        void Active(string id, bool value) => tools[id].EnableInClassList("chosen",value);

        public AtlasHud(UIDocument doc, SurveyCamera camera, Texture2D mini, Action<string> send, Action<Vector2> select, RoadTool editor, RoadArt icons, CityRun city, MapMenu maps, AtlasHud prior)
        {
            this.city=city; this.maps=maps;
            roads=editor; art=icons; flow=city?.Traffic;
            command = send;
            orbit = camera;
            pick = select;
            panel = doc.panelSettings;
            var tree = doc.rootVisualElement;
            tree.style.flexGrow = 1;
            Resources.Load<VisualTreeAsset>("Atlas/World").CloneTree(tree);
            root = tree.Q("world");
            root.styleSheets.Add(Resources.Load<StyleSheet>("Atlas/Theme"));
            if(roads!=null) InstallDock();
            chinese = Application.systemLanguage == SystemLanguage.ChineseTraditional ||
                Application.systemLanguage == SystemLanguage.Chinese;
            if(prior!=null)
            {
                chinese=prior.chinese;
                scale=prior.scale;
                orbit.Sensitivity=prior.orbit.Sensitivity;
                orbit.ReducedMotion=prior.orbit.ReducedMotion;
            }
            foreach (var label in root.Query<Label>().ToList())
                if (!string.IsNullOrEmpty(label.name)) labels.Add(label.name,label);
            foreach (var button in root.Query<Button>().ToList())
            {
                string id = button.name;
                tools.Add(id,button);
                button.clicked += () => command(id);
                button.focusable = false;
            }
            overview = root.Q("overview");
            overview.style.backgroundImage = new StyleBackground(mini);
            cursor = root.Q("cursor");
            cursor.pickingMode = PickingMode.Ignore;
            overview.RegisterCallback<PointerDownEvent>(e => {
                if (e.button != 0) return;
                Vector2 p = e.localPosition;
                orbit.Focus(RegionMap.ToWorld(p.x/overview.layout.width),RegionMap.ToWorld(1-p.y/overview.layout.height));
            });
            surface = root.Q("surface");
            surface.RegisterCallback<PointerDownEvent>(StartPointer);
            surface.RegisterCallback<PointerMoveEvent>(MovePointer);
            surface.RegisterCallback<PointerUpEvent>(EndPointer);
            surface.RegisterCallback<PointerCaptureOutEvent>(e => pointer = -1);
            surface.RegisterCallback<WheelEvent>(e => {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
                // The AppKit monitor handles both the trackpad and physical wheel.
                if (MacGestures.Active) return;
#endif
                orbit.Zoom(e.delta.y*.047f);
            });
            if(roads==null) root.Q("mark").generateVisualContent += ctx => Glyphs.Draw(ctx,Glyphs.Mark);
            if(roads==null) tools["pause"].generateVisualContent += ctx => Glyphs.Draw(ctx,Glyphs.Pause);
            Show("perf",false);
            Show("inspector",false);
            if(roads==null) Active("map",true);
            else BindRoadControls();
            Modal(null);
            Localize();
            if(prior!=null && prior.Stats) Handle("stats");
            Resize();
        }

#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
        public void ReadMacGestures()
        {
            var frame = MacGestures.Drain();
            if (!frame.HasInput || IsModal || pointer >= 0 || !Application.isFocused || surface.panel == null)
                return;
#if UNITY_EDITOR_OSX
            var view = UnityEditor.EditorWindow.mouseOverWindow;
            if (!view || view != UnityEditor.EditorWindow.focusedWindow || view.GetType().Name != "GameView")
                return;
            float pointHeight = view.position.height;
#else
            // AppKit scrolling deltas are measured in window points.
            float pointHeight = Screen.height / Mathf.Max(1,MacGestures.PointScale);
#endif
#if ENABLE_INPUT_SYSTEM
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            Vector2 pos = mouse.position.ReadValue();
#else
            Vector2 pos = UnityEngine.Input.mousePosition;
#endif
            pos.y = Screen.height-pos.y;
            Vector2 at = RuntimePanelUtils.ScreenToPanel(surface.panel,pos);
            if (surface.panel.Pick(at) != surface) return;
            frame.Resolve(orbit.ReducedMotion,out float x,out float y,out float zoom,out bool pinch);
            if (x != 0 || y != 0) orbit.Drag(new Vector2(x,y),pointHeight,false);
            if (pinch) orbit.Pinch(zoom,new Vector2(pos.x/Screen.width,pos.y/Screen.height));
            else if (zoom != 0) orbit.Zoom(zoom);
        }
#endif

        void StartPointer(PointerDownEvent e)
        {
            if (pointer >= 0 || e.button < 0 || e.button > 2) return;
            pointer = e.pointerId;
            rotating = e.button == 1 || e.altKey;
            dragging = rotating || e.button == 2;
            origin = last = e.localPosition;
            surface.CapturePointer(pointer);
        }

        void MovePointer(PointerMoveEvent e)
        {
            if (pointer != e.pointerId) return;
            Vector2 p = e.localPosition;
            if (!dragging && Vector2.Distance(origin,p) < 4) return;
            dragging = true;
            orbit.Drag(p-last,surface.layout.height,rotating);
            last = p;
        }

        Vector2 SurfaceUV(Vector2 point) => new Vector2(point.x/surface.layout.width,point.y/surface.layout.height);

        void EndPointer(PointerUpEvent e)
        {
            if (e.pointerId != pointer) return;
            CancelDrag();
            if (!dragging && e.button == 0)
                pick(SurfaceUV(e.localPosition));
        }

        public void CancelDrag()
        {
            if (pointer >= 0) surface.ReleasePointer(pointer);
            pointer = -1;
        }

        Font Typeface(string name)
        {
            if (!fonts.TryGetValue(name,out var font))
            {
                font = Resources.Load<Font>("Fonts/"+name);
                if (!font) throw new InvalidOperationException("Missing typeface: "+name);
                fonts.Add(name,font);
            }
            return font;
        }

        void StyleText(TextElement element, string family, int weight)
        {
            element.style.unityFontDefinition = StyleKeyword.None;
            element.style.unityFont = Typeface(family + (weight == 500 ? "" : weight.ToString()));
        }

        void Localize()
        {
            root.EnableInClassList("traditional",chinese);
            LocalizeMaps();
            if(roads==null) Text("mode","Terrain survey","地形勘查");
            Tool("lines","Contours · 10 m","等高線 · 10 m");
            Tool("home","Reset view","重設視角");
            Tool("map","Minimap","小地圖");
            Tool("stats","Performance","效能");
            Tool("type","Typography","字體");
            Tool("language","繁中","EN");
            Tool("options","Settings","設定");
            Tool("focus","Focus  ·  F","定位  ·  F");
            Text("perfTitle","PERFORMANCE   /   REAL TIME","即時效能");
            if(roads==null)
            {
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
            if (MacGestures.Active)
                Text("instructions","Two fingers to pan    ·    Pinch to zoom    ·    Option + drag to orbit","雙指滑動平移    ·    捏合縮放    ·    Option 拖曳旋轉");
            else
#endif
                Text("instructions","Drag to pan    ·    Right drag to orbit    ·    Scroll to zoom","拖曳平移    ·    右鍵旋轉    ·    捲動縮放");
            }
            Text("scaleLabel","Interface scale","介面縮放");
            Text("senseLabel","Camera sensitivity","攝影機靈敏度");
            Text("motionLabel","Reduce motion","減少動態效果");
            Text("keys","WASD  Pan     Q / E  Rotate     R  Reset     F  Focus\nSpace  Pause     G  Contours     P  Performance     H  Hide HUD\nT  Type samples     Esc  Close     Option + drag  Orbit\nSelect a point within the central 2.048 km square.",
                "WASD  平移     Q / E  旋轉     R  重設     F  定位\n空白鍵  暫停     G  等高線     P  效能     H  隱藏介面\nT  字體展示     Esc  關閉     Option + 拖曳  旋轉\n可在中央邊長 2.048 公里的範圍內選取地點。");
            if(roads!=null) LocalizeDock();
            tools["language"].EnableInClassList("number",chinese);
            foreach (var label in root.Query<Label>().ToList()) Apply(label);
            foreach (var button in tools.Values) Apply(button);
            void Apply(TextElement e)
            {
                if (e.ClassListContains("debug") || (roads!=null && e is Label && e.ClassListContains("number")))
                    StyleText(e,"OverpassMono",400);
                else
                {
                    bool tc = e == tools["language"] ? !chinese : chinese && !e.ClassListContains("number");
                    int weight = e.ClassListContains("heading") || e.ClassListContains("title") ? 600 :
                        e is Button || e.ClassListContains("number") ? 500 : 400;
                    StyleText(e,tc ? "NotoSansTC" : "Overpass",roads!=null && tc ? 500 : weight);
                }
            }
            displayedMinute = -1;
            Selection(selected);
            Modal(modal);
            Preferences();
        }

        void Specimen()
        {
            var list = root.Q("specimen");
            list.Clear();
            void Line(string role,string token,string text,string family,int weight)
            {
                var line = new VisualElement();
                line.AddToClassList("row");
                line.AddToClassList("sample");
                var legend = new Label(role+"   /   "+weight);
                legend.AddToClassList("legend");
                StyleText(legend,"Overpass",500);
                var sample = new Label(text);
                sample.AddToClassList(token);
                StyleText(sample,family,weight);
                line.Add(legend); line.Add(sample); list.Add(line);
            }
            Line("Display","display","Jade Inlet","Overpass",700);
            Line("Heading 1","h1","青嶼灣  ·  北岸","NotoSansTC",700);
            Line("Heading 2","h2","Harbour District","Overpass",600);
            Line("Heading 3","h3","地形勘查  ·  Terrain","NotoSansTC",600);
            Line("Body","body","城市規劃與交通運輸  ·  12.8 km","NotoSansTC",400);
            Line("Toolbar","toolbar","Map layers   /   Overview","Overpass",500);
            Line("Caption","caption","觀景台  ·  Elevation 168 m","NotoSansTC",400);
            Line("Numeric","kpi","$1,024,830   +4.8%","Overpass",700);
            Line("Road","road","濱海大道  ·  Coast Avenue","NotoSansTC",500);
            Line("District","district","South Bank","Overpass",600);
            Line("Debug","debug","0123456789   ms   Hz   MiB","OverpassMono",400);
        }

        public void Modal(string id)
        {
            CancelDrag();
            modal = id;
            Show("shade",id != null);
            root.Q("sheet").EnableInClassList("atlas",ChoosingMap);
            Show("mapList",ChoosingMap);
            if (id == null) return;
            bool sample = id == "type";
            Show("specimen",sample);
            Show("preferences",!sample && !ChoosingMap);
            if(ChoosingMap) { ShowMaps(); return; }
            if (sample)
            {
                Text("sheetTitle","Type specimens","字體展示");
                if (root.Q("specimen").childCount == 0) Specimen();
            }
            else Text("sheetTitle","View & controls","顯示與操作");
        }

        public void Resize()
        {
            if (Screen.width == width && Screen.height == height) return;
            width = Screen.width; height = Screen.height;
            if (width <= 0 || height <= 0) return;
            float fit = Mathf.Min(width/960f,height/620f);
            panel.scale = Mathf.Min(fit, Mathf.Max(.8f,height/(roads==null?860f:1080f))*scale/100f);
            if(roads==null) Show("hint",!Hidden && width/panel.scale >= 1152);
            else { root.EnableInClassList("compact",width/panel.scale<1400); DismissInfo(); }
        }

        void Preferences()
        {
            labels["scaleValue"].text = scale+"%";
            labels["senseValue"].text = Mathf.RoundToInt(orbit.Sensitivity*100)+"%";
            tools["smaller"].SetEnabled(scale>80);
            tools["larger"].SetEnabled(scale<130);
            tools["slower"].SetEnabled(orbit.Sensitivity>.5f);
            tools["faster"].SetEnabled(orbit.Sensitivity<2);
            bool reduced = orbit.ReducedMotion;
            root.EnableInClassList("reduced",reduced);
            Tool("motion",reduced ? "On" : "Off",reduced ? "開啟" : "關閉");
            Active("motion",reduced);
        }

        public void Handle(string id)
        {
            switch (id)
            {
                case "language": chinese = !chinese; root.Q("specimen").Clear(); Localize(); return;
                case "type": case "options": Modal(modal==id ? null : id); return;
                case "close": Modal(null); return;
                case "stats": Stats = !Stats; Show("perf",Stats && !Hidden); Active(id,Stats); return;
                case "map":
                    bool on = !tools[id].ClassListContains("chosen");
                    Show("mini",on); Active(id,on); return;
                case "hide": Hidden = !Hidden; ShowHud(); return;
                case "smaller": case "larger":
                    scale = Mathf.Clamp(scale+(id=="larger"?10:-10),80,130);
                    width = 0; Resize(); break;
                case "slower": case "faster":
                    orbit.Sensitivity = Mathf.Clamp(orbit.Sensitivity+(id=="faster"?.25f:-.25f),.5f,2);
                    break;
                case "motion": orbit.ReducedMotion = !orbit.ReducedMotion; break;
            }
            Preferences();
        }

        void ShowHud()
        {
            if(roads!=null) Show("dock",!Hidden);
            else foreach (string id in new[]{"bar","layers","playback"}) Show(id,!Hidden);
            Show("perf",Stats && !Hidden);
            Show("mini",tools["map"].ClassListContains("chosen") && !Hidden);
            if(roads==null) Show("hint",!Hidden && width/panel.scale >= 1152);
            Show("inspector",!Hidden && selected.HasValue);
        }

        public void Selection(Vector3? hit)
        {
            selected = hit;
            Show("inspector",!Hidden && selected.HasValue);
            if(roads!=null)
            {
                Show("segmentDetails",false);
                if(hit.HasValue && SegmentDetails(hit.Value)) return;
            }
            if (!hit.HasValue) return;
            var p = hit.Value;
            bool water = p.y < 0;
            Text("selection",water ? "Water" : "Land",water ? "水域" : "陸地");
            var survey=city?.Terrain.Survey;
            if(survey!=null)
            {
                Text("elevation","Elevation","地形高程");
                labels["coord"].text=$"E {survey.East+p.x:F0}   N {survey.North+p.z:F0}";
                labels["height"].text=$"{p.y+TaipeiTerrain.WaterLevel:F1} m";
                return;
            }
            Text("elevation",water ? "Water depth":"Elevation",water ? "水深":"海拔");
            labels["coord"].text = $"X  {p.x:F0} m     Z  {p.z:F0} m";
            labels["height"].text = $"{Mathf.Abs(p.y):F1} m";
        }

        public void Buttons(SimulationClock clock,bool lines)
        {
            Active("pause",clock.Paused);
            Active("normal",!clock.Paused && clock.Speed==1);
            Active("fast",!clock.Paused && clock.Speed==2);
            Active("max",!clock.Paused && clock.Speed==SimulationClock.MaxSpeed);
            Active("lines",lines);
            tools["pause"].tooltip = clock.Paused ? L("Resume","繼續") : L("Pause","暫停");
        }

        static readonly string[] Seasons={"Winter","Spring","Summer","Autumn"};
        static readonly string[] SeasonsTC={"冬季","春季","夏季","秋季"};

        public bool RoadCommand(string id)
        {
            if(roads==null || IsModal || Hidden) return false;
            if(flow!=null && TrafficCommand(id)) return true;
            if(!roads.Command(id)) return false;
            if(roads.Active && trafficOpen) ToggleTraffic(false);
            flow?.Synchronize();
            DismissInfo(); UpdateTools();
            if(selected.HasValue && (id=="undo" || id=="redo")) Selection(selected);
            return true;
        }

        public void Refresh(SimulationClock clock, string metrics)
        {
            if (Hidden) return;
            if(trafficOpen) RefreshTraffic();
            long minute = clock.Tick / SimulationClock.Hz + Daylight.StartMinute;
            if (displayedMinute != minute)
            {
                displayedMinute = minute;
                long day = 1 + minute / 1440;
                if(roads==null) labels["date"].text = chinese ? $"第 {day} 天" : $"Day {day}";
                else
                {
                    var date=new DateTime(2026,4,1).AddDays(day-1);
                    labels["date"].text=chinese?$"{date.Year} 年 {date.Month} 月":date.ToString("MMM yyyy",System.Globalization.CultureInfo.InvariantCulture);
                    int season=(date.Month%12)/3;
                    Text("season",Seasons[season],SeasonsTC[season]);
                }
                labels["time"].text = $"{minute/60%24:00}:{minute%60:00}";
            }
            cursor.style.left = RegionMap.ToMap(orbit.Center.x)*152-6;
            cursor.style.top = (1-RegionMap.ToMap(orbit.Center.y))*152-6;
            labels["bearing"].text = $"{Mathf.Repeat(orbit.Heading,360):000}°    {orbit.Distance:F0} m";
            if (Stats) labels["numbers"].text = metrics;
        }
    }
}
