using System;
using UnityEngine;

namespace Metropolis.Foundation
{
    [Serializable]
    public sealed class RoadArt
    {
        public Sprite road, zones, build, bus, power, water, trees, demo;
        public Sprite road0, road1, road2, road3, section0, section1, section2, section3;
        public Sprite straight, curve, snap, angle, grid, lower, raise;
        public Sprite mark, undo, redo, chain, upgrade, network, lines, map, home, stats, type, language, options;
        public Sprite pause, normal, fast, max, people, funds, sun, lane, gauge, wrench;
        public Sprite focus, clear, close, smaller, larger, slower, faster, motion;

        public Sprite Get(string id) => id switch
        {
            "road"=>road, "zones"=>zones, "build"=>build, "bus"=>bus, "power"=>power,
            "water"=>water, "trees"=>trees, "demo"=>demo, "road0"=>road0, "road1"=>road1,
            "road2"=>road2, "road3"=>road3, "section0"=>section0, "section1"=>section1,
            "section2"=>section2, "section3"=>section3, "straight"=>straight, "curve"=>curve,
            "snap"=>snap, "angle"=>angle, "grid"=>grid, "lower"=>lower, "raise"=>raise,
            "mark"=>mark, "undo"=>undo, "redo"=>redo, "chain"=>chain, "upgrade"=>upgrade, "network"=>network, "lines"=>lines, "map"=>map,
            "home"=>home, "stats"=>stats, "type"=>type, "language"=>language, "options"=>options,
            "pause"=>pause, "normal"=>normal, "fast"=>fast, "max"=>max, "people"=>people,
            "funds"=>funds, "sun"=>sun, "lane"=>lane, "gauge"=>gauge, "wrench"=>wrench,
            "focus"=>focus, "clear"=>clear, "close"=>close, "smaller"=>smaller, "larger"=>larger,
            "slower"=>slower, "faster"=>faster, "motion"=>motion, _=>null
        };
    }
}
