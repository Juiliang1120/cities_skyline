namespace Metropolis.Foundation
{
    internal sealed partial class AtlasHud
    {
        readonly TrafficSimulation flow;
        bool trafficOpen;
        static readonly string[] FlowControls={"flowOff","flowLight","flowNormal","flowHeavy"};

        void LocalizeTraffic()
        {
            Text("busCaption","Traffic","交通");
            tools["bus"].tooltip=L("Snap road ends to the map edge · edits restart trips","將路端吸附至地圖邊界 · 編輯道路會重啟行程");
            Tool("flowOff","Off","停發");
            Tool("flowLight","Light","低");
            Tool("flowNormal","Normal","一般");
            Tool("flowHeavy","Heavy","高");
            Text("carsTitle","Vehicles","車輛");
            Text("speedTitle","Average","均速");
            Text("queueTitle","Waiting","排隊");
            Text("arrivalsTitle","Arrived","抵達");
            RefreshTraffic();
        }

        void ToggleTraffic(bool open)
        {
            trafficOpen=open;
            Show("trafficTray",open);
            Active("bus",open);
            if(open) RefreshTraffic();
        }

        bool TrafficCommand(string id)
        {
            if(id=="bus" || (id=="escape" && trafficOpen))
            {
                if(roads.Active)
                {
                    roads.Command(roads.Demolish?"demo":"road");
                    DismissInfo();
                    UpdateTools();
                }
                ToggleTraffic(!trafficOpen);
                return true;
            }
            for(int i=0;i<FlowControls.Length;i++)
            {
                if(id!=FlowControls[i]) continue;
                flow.SetDemand((TrafficDemand)i);
                RefreshTraffic();
                return true;
            }
            return false;
        }

        void RefreshTraffic()
        {
            if(flow.HasRoutes) Text("flowTitle","Entries "+flow.EntranceCount,"入口 "+flow.EntranceCount);
            else Text("flowTitle","Link to map edge","請連接地圖邊界");
            for(int i=0;i<FlowControls.Length;i++) Active(FlowControls[i],(int)flow.Demand==i);
            labels["carsValue"].text=flow.Count.ToString();
            labels["speedValue"].text=flow.MeanKph.ToString("F1")+" km/h";
            labels["queueValue"].text=flow.Queued.ToString();
            labels["arrivalsValue"].text=flow.Completed.ToString();
        }
    }
}
