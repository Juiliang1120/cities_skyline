using System;
using System.Collections.Generic;
using Metropolis;

static class TimelineTests
{
    public static void Run()
    {
        var timeline = new JobTimeline();
        var totals = new Dictionary<int, double>();
        if (timeline.Summarize(totals.Add) != 0) throw new Exception("Empty trace");
        timeline.Add(1, 6, 2);
        timeline.Add(1, 1, 4);
        timeline.Add(1, 2, 1);
        timeline.Add(1, 4, 1);
        timeline.Add(2, 5, 1);
        timeline.Add(3, 5, 0);
        if (timeline.Summarize(totals.Add) != 1 || totals.Count != 2 || totals[1] != 6 || totals[2] != 1)
            throw new Exception("Nested or adjacent markers double counted");
        totals.Clear();
        timeline.Add(3, 2, 5);
        timeline.Add(4, 4, 3);
        if (timeline.Summarize(totals.Add) != 3 || totals[3] != 5 || totals[4] != 3)
            throw new Exception("Incorrect worker overlap");
        Console.WriteLine("PASS timeline empty, nested, touching and overlapping samples");
    }
}
