using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public enum CityMap { JadeInlet, Tamsui, Keelung }

    // Only the active city's clock is advanced. Retain simulation data, never
    // render objects or the HUD, when visiting a different city in this run.
    public sealed class CityRun
    {
        public readonly CityMap Id;
        public readonly RegionMap Terrain;
        public readonly RoadNetwork Roads;
        public readonly TrafficSimulation Traffic;
        public readonly SimulationClock Clock=new SimulationClock();

        internal CityRun(CityMap id,RegionMap terrain)
        {
            Id=id;
            Terrain=terrain;
            Roads=new RoadNetwork(terrain.NaturalHeight);
            TrafficExample.Build(Roads);
            if(id==CityMap.Tamsui)
            {
                // A playable crossing on the demonstration network, not a surveyed road.
                var path=new RoadPath();
                path.Trace(new V(170,-130),null,new V(-RegionMap.Limit,-130),RoadKind.Boulevard,0);
                var result=Roads.Build(path);
                if(result!=RoadError.None) throw new InvalidOperationException($"Tamsui crossing: {result}");
            }
            Traffic=new TrafficSimulation(Roads);
            var scheduler=new TickScheduler();
            scheduler.EveryTick+=Step;
            Clock.Stepped+=scheduler.Dispatch;
        }

        void Step(long tick) => Traffic.Step();
    }

    public sealed class CityAtlas
    {
        readonly Func<string,byte[]> load;
        readonly Dictionary<CityMap,RegionMap> terrain=new Dictionary<CityMap,RegionMap>();
        readonly Dictionary<CityMap,CityRun> cities=new Dictionary<CityMap,CityRun>();
        public CityAtlas(Func<string,byte[]> loadSurvey) => load=loadSurvey;

        public RegionMap Terrain(CityMap id)
        {
            if(terrain.TryGetValue(id,out var map)) return map;
            string resource=id switch
            {
                CityMap.JadeInlet=>null,
                CityMap.Tamsui=>"Tamsui",
                CityMap.Keelung=>"Taipei",
                _=>throw new ArgumentOutOfRangeException(nameof(id))
            };
            map=new RegionMap(resource==null ? null : new TaipeiTerrain(load(resource),id));
            terrain.Add(id,map);
            return map;
        }

        public bool Visited(CityMap id) => cities.ContainsKey(id);
        public CityRun Open(CityMap id)
        {
            if(cities.TryGetValue(id,out var city)) return city;
            city=new CityRun(id,Terrain(id));
            cities.Add(id,city);
            return city;
        }
    }
}
