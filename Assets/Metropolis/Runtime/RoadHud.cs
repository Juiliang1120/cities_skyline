using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Metropolis.Foundation
{
    internal sealed partial class AtlasHud
    {
        readonly RoadTool roads;
        readonly RoadArt art;
        VisualElement dock, info, measure, tray;
        int hovered=-1, lastRevision=-1;
        double entered;
        bool roadInfoVisible;
        static readonly string[] Types={"road0","road1","road2","road3"};
        static readonly string[] Names={"Alley","Two lanes","Four lanes","Boulevard"};
        static readonly string[] ChineseNames={"巷道","雙向二車道","四車道","林蔭大道"};
        static readonly string[] Descriptions={
            "For short local trips. Slow down when passing.",
            "Connect homes with sidewalks and street trees.",
            "Carries more traffic but takes longer to cross.",
            "An urban arterial that helps reduce air pollution."
        };
        static readonly string[] ChineseDescriptions={
            "適合街廓內的短程通行，會車時需減速。",
            "適合串聯住宅街區，兩側設有人行道與行道樹。",
            "可分流商業區車潮，但行人過街距離較長。",
            "適合市區幹道，可減少空氣污染"
        };

        void InstallDock()
        {
            foreach(string id in new[]{"bar","layers","playback","hint"}) root.Q(id).RemoveFromHierarchy();
            root.AddToClassList("roads");
            Resources.Load<VisualTreeAsset>("Atlas/RoadDock").CloneTree(root);
            root.styleSheets.Add(Resources.Load<StyleSheet>("Atlas/RoadTheme"));
            var inspector=root.Q("inspector");
            inspector.Add(root.Q("segmentDetails"));
            inspector.Q("focus").BringToFront();
            Show("segmentDetails",false);
            root.Q("shade").BringToFront();
            dock=root.Q("dock");
            dock.pickingMode=PickingMode.Ignore;
            tray=root.Q("roadTray");
            measure=root.Q("measurement");
            info=root.Q("roadInfo");
            foreach(var overlay in new[]{measure,info})
            {
                overlay.pickingMode=PickingMode.Ignore;
                foreach(var child in overlay.Query<VisualElement>().ToList()) child.pickingMode=PickingMode.Ignore;
                overlay.style.display=DisplayStyle.None;
            }
            foreach(var element in dock.Query<VisualElement>(className:"art").ToList())
                SetArt(element,element.name.Substring(0,element.name.Length-3));
            foreach(string id in new[]{"lane","gauge","wrench"}) SetArt(info.Q(id+"Art"),id);
        }

        void SetArt(VisualElement element,string id)
        {
            var sprite=art.Get(id);
            if(sprite) { element.style.backgroundImage=new StyleBackground(Background.FromSprite(sprite)); return; }
            string file=id switch {
                "lines"=>"contour","stats"=>"chart","options"=>"gear","snap"=>"magnet",
                "raise"=>"plus","lower"=>"minus","network"=>"layer","lane"=>"road",_=>id
            };
            var texture=Resources.Load<Texture2D>("RoadIcons/"+file);
            if(!texture) throw new InvalidOperationException("Missing road art "+file);
            element.style.backgroundImage=new StyleBackground(texture);
        }

        void BindRoadControls()
        {
            foreach(var item in tools)
            {
                if(root.Q(item.Key+"Art")!=null || !art.Get(item.Key)) continue;
                var icon=new VisualElement { pickingMode=PickingMode.Ignore };
                icon.AddToClassList("art");
                SetArt(icon,item.Key);
                item.Value.Add(icon);
            }
            for(int i=0;i<4;i++)
            {
                int index=i;
                tools[Types[i]].RegisterCallback<PointerEnterEvent>(e=>{
                    DismissInfo(); hovered=index; entered=Time.realtimeSinceStartupAsDouble;
                });
                tools[Types[i]].RegisterCallback<PointerLeaveEvent>(e=>{if(hovered==index) DismissInfo();});
            }
            foreach(string id in new[]{"zones","build","power","water","trees"}) tools[id].SetEnabled(false);
            tools["bus"].SetEnabled(flow!=null);
            ToggleTraffic(flow!=null);
            Show("mini",false);
            UpdateTools();
        }

        void LocalizeDock()
        {
            for(int i=0;i<4;i++) Text(Types[i]+"Caption",Names[i],ChineseNames[i]);
            Text("roadCaption","Roads","道路"); Text("zonesCaption","Zones","分區");
            Text("buildCaption","Buildings","建築"); Text("busCaption","Transit","運輸");
            Text("powerCaption","Power","電力"); Text("waterCaption","Water","水資源");
            Text("treesCaption","Terrain","地形"); Text("demoCaption","Remove","拆除");
            Text("straightCaption","Line","直線"); Text("curveCaption","Curve","曲線");
            Text("chainCaption","Chain","連續"); Text("upgradeCaption","Upgrade","升級");
            tools["redo"].tooltip=L("Redo road edit","重做道路操作");
            Text("snapCaption","Snap","吸附"); Text("angleCaption","Angle","角度");
            Text("gridCaption","Grid","格線"); Text("gradeTitle","Elevation","相對高度");
            Text("demandTitle","Demand","分區需求");
            for(int i=0;i<4;i++) Text("demand"+i,"RCIO"[i].ToString(),"住商工辦"[i].ToString());
            Text("upkeep","Monthly upkeep","每月維護費");
            tools["network"].tooltip=L("Road network","路網");
            tools["undo"].tooltip=L("Undo road edit","復原上次道路操作");
            foreach(var button in tools.Values)
            {
                var caption=button.Q<Label>(button.name+"Caption");
                if(caption!=null && !button.ClassListContains("thumbnail")) button.tooltip=caption.text;
            }
            tools["road"].tooltip=L("Draw between dry banks to build a bridge · 3× on the span",
                "從陸地拉到對岸即可架橋，橋段造價為一般道路的 3 倍");
            tools["demo"].tooltip=L("Remove one segment · no refund","拆除單一路段，不退款");
            tools["chain"].tooltip=L("Continue from the last endpoint · Esc to stop","從終點繼續鋪設，Esc 結束");
            tools["upgrade"].tooltip=L("Replace one segment · pay the difference · no refund","替換單一路段，補造價差額，降級不退款");
            root.Q("demand").tooltip=L("Residential, commercial, industrial, office · inactive","住宅、商業、工業、辦公區 · 尚未啟用");
            root.Q("residents").tooltip=L("Population","人口");
            root.Q("balance").tooltip=L("Road budget","道路預算");
            labels["keys"].text+=L("\nRoads: click start, optional bend, then end. Esc steps back.",
                "\n道路：點起點、曲線控制點（直線略過）、終點。Esc 退一步。");
            if(flow!=null) LocalizeTraffic();
            DismissInfo();
            UpdateTools();
        }

        void DismissInfo()
        {
            hovered=-1; roadInfoVisible=false;
            info.style.display=DisplayStyle.None;
        }

        void ShowInfo(int i)
        {
            roadInfoVisible=true;
            var spec=RoadSpec.Get((RoadKind)i);
            Text("roadName",Names[i],ChineseNames[i]);
            Text("description",Descriptions[i],ChineseDescriptions[i]);
            labels["price"].text=L("Cost  ","造價  ")+"$ "+(spec.PerMetre*1000).ToString("N0")+" / km";
            Text("lanes",spec.Lanes/2+" each way","雙向各 "+spec.Lanes/2+" 車道");
            labels["width"].text=spec.Width+" m";
            labels["limit"].text=spec.Speed+" km/h";
            labels["maintenance"].text="$ "+(spec.PerMetre*100).ToString("N0")+" / km";
            SetArt(info.Q("sectionArt"),"section"+i);
            float x=tools[Types[i]].worldBound.center.x;
            info.style.left=Mathf.Clamp(x-156,4,Mathf.Max(4,root.layout.width-316));
            info.style.display=DisplayStyle.Flex;
        }

        bool SegmentDetails(Vector3 hit)
        {
            if(!roads.Network.PickEdge(new System.Numerics.Vector2(hit.x,hit.z),out var edge)) return false;
            var spec=edge.Path.Spec;
            int kind=(int)edge.Path.Kind;
            Show("segmentDetails",true);
            Text("selection",Names[kind],ChineseNames[kind]);
            labels["coord"].text=$"{edge.Length:F1} m    +{edge.Path.Level} m";
            Text("elevation","Speed limit","速限");
            labels["height"].text=spec.Speed+" km/h";
            SetArt(root.Q("segmentProfile"),"section"+kind);
            Text("segmentSize",spec.Lanes+" lanes",spec.Lanes+" 車道");
            if(edge.BridgeMetres>0)
                labels["segmentSize"].text+=" · "+L("Bridge","橋長")+$" {edge.BridgeMetres:F0} m";
            labels["segmentWidth"].text=spec.Width+" m";
            Text("segmentPrice","Build value","路段造價");
            labels["segmentValue"].text="$ "+edge.Price.ToString("N0");
            Text("segmentMonthly","Monthly upkeep","每月維護費");
            labels["segmentRate"].text="$ "+edge.Monthly.ToString("N1");
            return true;
        }

        void UpdateTools()
        {
            bool building=roads.Active&&!roads.Demolish;
            Active("road",building); Active("demo",roads.Demolish);
            Active("network",roads.Overlay);
            tray.style.display=building?DisplayStyle.Flex:DisplayStyle.None;
            for(int i=0;i<4;i++) Active(Types[i],(int)roads.Kind==i);
            bool edit=roads.Upgrading;
            Active("straight",!edit&&!roads.Curve); Active("curve",!edit&&roads.Curve);
            Active("chain",!edit&&roads.Continuous); Active("upgrade",edit);
            tools["undo"].SetEnabled(roads.Network.CanUndo);
            tools["redo"].SetEnabled(roads.Network.CanRedo);
            tools["chain"].SetEnabled(!edit);
            tools["snap"].SetEnabled(!edit); tools["angle"].SetEnabled(!edit); tools["grid"].SetEnabled(!edit);
            Active("snap",roads.Snap); Active("angle",roads.Angle); Active("grid",roads.Grid);
            tools["lower"].SetEnabled(!edit&&roads.Level>0); tools["raise"].SetEnabled(!edit&&roads.Level<12);
            labels["level"].text=(roads.Level>0?"+":"")+roads.Level+" m";
            if(lastRevision!=roads.Network.Revision)
            {
                lastRevision=roads.Network.Revision;
                labels["funds"].text="$ "+roads.Network.Funds.ToString("N0");
                float m=0;
                foreach(var p in roads.Network.Paths) m+=p.Length;
                labels["totalLength"].text=$"{m/1000:F2} km";
            }
            ResetQuote();
        }

        void ResetQuote()
        {
            var spec=RoadSpec.Get(roads.Kind);
            Text("stage",roads.NeedsHandle ? "Set bend" : roads.Drawing ? "Set end" : "Set start",
                roads.NeedsHandle ? "選擇控制點" : roads.Drawing ? "選擇終點" : "選擇起點");
            Show("stage",true);
            Show("distance",false);
            labels["cost"].text="$ "+(spec.PerMetre*1000).ToString("N0")+" / km";
            if(roads.Upgrading)
            {
                Text("stage","Pick segment","選擇路段");
                labels["cost"].text="";
                labels["level"].text="";
                Text("gradeTitle","Keep grade","保留高度");
            }
            else Text("gradeTitle","Elevation","相對高度");
            measure.style.display=DisplayStyle.None;
            lastCost=-1;
        }

        string Reason(RoadError error) => error switch {
            RoadError.None=>string.Empty, RoadError.Water=>L("Both ends need dry land","兩端須完整落在陸地"),
            RoadError.Approach=>L("Extend bridge approaches","請延長兩岸引道"),
            RoadError.BridgeJunction=>L("Keep junctions off bridges","橋面不可設路口"),
            RoadError.Junction=>L("Extend road or widen angle","請延長道路或加大夾角"),
            RoadError.SameKind=>L("Already this type","已是此路型"),
            RoadError.Short=>L("Too short","路段太短"), RoadError.Bounds=>L("Outside map","超出地圖"),
            RoadError.Grade=>L("Too steep","坡度過陡"), RoadError.Bend=>L("Curve too sharp","彎道過急"),
            RoadError.Level=>L("Different elevations","高度不符"), RoadError.Funds=>L("Insufficient funds","預算不足"),
            _=>L("Road conflict","道路重疊或路口太近")
        };

        int lastCost=-1, lastAngle;
        RoadError lastError;
        Vector2 pointerScreen;
        Func<System.Numerics.Vector2,int,float> markerDistance;
        float MarkerDistance(System.Numerics.Vector2 point,int level)
        {
            Vector3 screen=orbit.MarkerScreen(point,level);
            return screen.z>0 ? Vector2.Distance(pointerScreen,new Vector2(screen.x,screen.y)) : float.MaxValue;
        }

        // Both pointer-up events and live previews use the same surface UV,
        // ray height, snap radius and final screen-space check.
        public bool PointRoad(Vector2 uv,bool click)
        {
            bool edit=roads.Upgrading || roads.Demolish;
            float lift=edit ? 0 : roads.Level+RoadGeometry.MarkerHeight;
            bool pickDeck=edit || (!roads.Drawing && roads.Snap && roads.Level==0);

            pointerScreen=new Vector2(uv.x*Screen.width,(1-uv.y)*Screen.height);
            markerDistance??=MarkerDistance;
            if(!orbit.Pick(uv,out var hit,pickDeck ? roads.Network : null,lift,edit ? null : markerDistance)) return false;
            float radius=orbit.RoadRadius(hit);
            roads.Point(hit,radius,click,markerDistance);
            if(click) UpdateTools();
            return true;
        }

        public void RoadFrame()
        {
            if(roads==null) return;
            if(!roads.Active||Hidden||IsModal||!Application.isFocused||pointer>=0||surface.panel==null)
            {
                if(hovered>=0) DismissInfo();
                if(roads.Visible) { roads.Hide(); ResetQuote(); }
                return;
            }
            if(hovered>=0&&!roadInfoVisible&&Time.realtimeSinceStartupAsDouble-entered>=1) ShowInfo(hovered);
#if ENABLE_INPUT_SYSTEM
            var mouse=UnityEngine.InputSystem.Mouse.current;
            if(mouse==null) return;
            Vector2 pos=mouse.position.ReadValue();
#else
            Vector2 pos=UnityEngine.Input.mousePosition;
#endif
            pos.y=Screen.height-pos.y;
            Vector2 at=RuntimePanelUtils.ScreenToPanel(surface.panel,pos);
            if(surface.panel.Pick(at)!=surface || !PointRoad(SurfaceUV(surface.WorldToLocal(at)),false))
            {
                if(roads.Visible) { roads.Hide(); ResetQuote(); }
                return;
            }
            DrawMeasurement(at);
        }

        internal void ReviewState(Camera camera,Vector3? target=null,int tooltip=-1)
        {
            DismissInfo();
            UpdateTools();
            if(tooltip>=0) ShowInfo(tooltip);
            if(!target.HasValue) return;
            Vector3 pos=camera.WorldToScreenPoint(target.Value);
            DrawMeasurement(RuntimePanelUtils.ScreenToPanel(surface.panel,new Vector2(pos.x,Screen.height-pos.y)));
        }

        void DrawMeasurement(Vector2 at)
        {
            if(roads.AtStart) { if(lastCost>=0) ResetQuote(); return; }
            if(roads.Upgrading || roads.Demolish)
            {
                if(!roads.HasTarget) { if(lastCost>=0) ResetQuote(); return; }
                if(lastCost!=roads.Difference || lastLength!=roads.TargetLength || lastError!=roads.Error)
                {
                    lastCost=roads.Difference; lastLength=roads.TargetLength; lastError=roads.Error;
                    labels["metres"].text=$"{lastLength:F1} m";
                    labels["reason"].text=roads.Demolish ? L("Remove segment","拆除此段") : Reason(lastError);
                    if(roads.Upgrading)
                    {
                        Text("stage","Difference","造價差額");
                        labels["cost"].text="$ "+lastCost.ToString("N0");
                    }
                }
                PositionMeasure(at,true);
                return;
            }
            bool quote=roads.Drawing&&!roads.NeedsHandle;
            int cost=quote?roads.Preview.Cost:0, degrees=Mathf.RoundToInt(roads.Degrees);
            int span=quote ? Mathf.RoundToInt(roads.Preview.BridgeMetres) : 0;
            if(cost!=lastCost||lastError!=roads.Error||lastAngle!=degrees||span!=lastSpan)
            {
                lastSpan=span; lastCost=cost; lastAngle=degrees; lastError=roads.Error;
                string length=quote?$"{roads.Preview.Length:F0} m":"";
                if(quote)
                {
                    Show("stage",false);
                    Show("distance",true);
                    labels["distance"].text=length+"   "+degrees+"°";
                    labels["cost"].text="$ "+cost.ToString("N0");
                }
                labels["metres"].text=span>0 ? length+" · "+L("Bridge","橋長")+$" {span} m" : length;
                labels["reason"].text=Reason(lastError);
            }
            PositionMeasure(at,quote||roads.Error!=RoadError.None);
        }

        int lastSpan;
        float lastLength;
        void PositionMeasure(Vector2 at,bool visible)
        {
            measure.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
            measure.style.left=Mathf.Clamp(at.x+16,4,root.layout.width-175);
            measure.style.top=Mathf.Max(4,at.y-45);
        }
    }
}
