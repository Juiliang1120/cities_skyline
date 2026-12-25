using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Metropolis.Foundation
{
    internal sealed class MapMenu : IDisposable
    {
        public readonly CityAtlas Atlas=new CityAtlas(Load);
        readonly Dictionary<CityMap,Texture2D> previews=new Dictionary<CityMap,Texture2D>();
        readonly Dictionary<CityMap,(Vector2,float,float,float)> views=new Dictionary<CityMap,(Vector2,float,float,float)>();
        public static readonly (string button,CityMap map)[] Choices={
            ("jade",CityMap.JadeInlet),("tamsui",CityMap.Tamsui),("keelung",CityMap.Keelung)
        };

        static byte[] Load(string name)
        {
            var data=Resources.Load<TextAsset>("Atlas/"+name);
            if(!data) throw new InvalidOperationException("Missing survey: "+name);
            return data.bytes;
        }

        public static bool TryTarget(string button,out CityMap map)
        {
            foreach(var choice in Choices)
                if(button==choice.button) { map=choice.map; return true; }
            map=default;
            return false;
        }

        public void SaveView(CityMap map,SurveyCamera camera) => views[map]=camera.View;
        public bool RestoreView(CityMap map,SurveyCamera camera)
        {
            if(!views.TryGetValue(map,out var pose)) return false;
            camera.View=pose;
            return true;
        }

        // North-up relief from the original grid. Loading a thumbnail must not
        // populate a city's roads, consume its funds or start its simulation.
        public Texture2D Preview(CityMap id)
        {
            if(previews.TryGetValue(id,out var texture)) return texture;
            var map=Atlas.Terrain(id);
            const int width=384,height=256;
            var pixels=new Color32[width*height];
            Color deep=new Color32(27,71,96,255),shore=new Color32(84,170,183,255);
            Color low=new Color32(169,185,129,255),high=new Color32(49,99,80,255);
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                float u=(x-width/2)*8,v=(y-height/2)*8;
                float h=map.NaturalHeight(u,v);
                if(h<=0)
                {
                    pixels[y*width+x]=Color.Lerp(shore,deep,-h*.38f);
                    continue;
                }
                float slope=map.NaturalHeight(u-8,v+8)-map.NaturalHeight(u+8,v-8);
                float relief=Mathf.Clamp(.97f+slope*.044f,.67f,1.21f);
                Color ground=Color.Lerp(low,high,h/(id==CityMap.JadeInlet ? 82 : 12));
                pixels[y*width+x]=new Color(ground.r*relief,ground.g*relief,ground.b*relief);
            }
            texture=new Texture2D(width,height,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
            previews.Add(id,texture);
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        public void Dispose()
        {
            foreach(var texture in previews.Values) UnityEngine.Object.Destroy(texture);
            previews.Clear();
        }
    }

    internal sealed partial class AtlasHud
    {
        readonly CityRun city;
        readonly MapMenu maps;
        public bool ChoosingMap => modal=="maps";

        string CityName(CityMap id) => id switch
        {
            CityMap.Tamsui=>L("Taipei · Tamsui River","臺北・淡水河"),
            CityMap.Keelung=>L("Taipei · Keelung River","臺北・基隆河大彎"),
            _=>L("Jade Inlet","青嶼灣")
        };

        void LocalizeMaps()
        {
            Show("mapSetting",maps!=null);
            if(maps==null)
            {
                Text("place","Jade Inlet","青嶼灣");
                if(roads!=null)
                {
                    Show("mapChevron",false);
                    tools["maps"].SetEnabled(false);
                }
                return;
            }
            labels["place"].text=city.Id switch
            {
                CityMap.Tamsui=>L("Tamsui","淡水河"),
                CityMap.Keelung=>L("Keelung","基隆河"),
                _=>CityName(city.Id)
            };
            tools["maps"].tooltip=L("Switch map","切換地圖")+" · "+CityName(city.Id);
            labels["mapSettingTitle"].text=CityName(city.Id);
            Tool("mapSettings","Switch map","切換地圖");
            foreach(var (button,id) in MapMenu.Choices)
                labels[button+"Name"].text=CityName(id);
            Text("mapCredit","Taipei terrain · MOI 20 m DTM (2025) · Open Government Data License 1.0",
                "臺北地形・內政部 2025 年 20 公尺數值地形模型・政府資料開放授權條款第 1 版");
        }

        void ShowMaps()
        {
            Text("sheetTitle","Switch map","切換地圖");
            Text("mapNotice","Other maps stay paused. Progress lasts until you quit the game.",
                "離開的地圖會暫停。各地圖的進度保留至本次遊戲結束。");
            foreach(var (button,id) in MapMenu.Choices)
            {
                bool here=id==city.Id;
                Active(button,here);
                tools[button].SetEnabled(!here);
                labels[button+"Status"].text=here ? L("Current map","目前地圖") :
                    maps.Atlas.Visited(id) ? L("Resume","繼續遊戲") : L("Open map","進入地圖");
                try
                {
                    root.Q(button+"Preview").style.backgroundImage=new StyleBackground(maps.Preview(id));
                }
                catch(Exception error)
                {
                    Debug.LogException(error);
                    tools[button].SetEnabled(false);
                    Text(button+"Status","Unavailable","無法載入");
                }
            }
        }

        public void MapLoading(CityMap id)
        {
            labels["mapNotice"].text=L("Loading ","正在載入")+CityName(id)+"…";
        }

        public void MapError() => Text("mapNotice","Cannot load this map. Your current city is still available.",
            "無法載入地圖，已保留目前城市。");
    }
}
