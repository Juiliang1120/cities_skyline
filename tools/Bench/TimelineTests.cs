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
        var jobs = new JobTimeline();
        jobs.AddExecution(0, 0, 9);
        if (jobs.Summarize() != 0) throw new Exception("Main thread counted as worker");
        jobs.AddExecution(2, 5, 8);
        jobs.AddExecution(1, 1, 4);
        if (jobs.Summarize() != 1) throw new Exception("Serial workers counted as concurrent");
        jobs.AddExecution(3, 2, 6);
        if (jobs.Summarize() != 2) throw new Exception("Missed overlapping worker calls");
        bool rejected = false;
        try { jobs.AddExecution(1, 5, 5); }
        catch (ArgumentException) { rejected = true; }
        if (!rejected) throw new Exception("Invalid interval accepted");
        Console.WriteLine("PASS worker event ordering, main-thread exclusion and invalid intervals");
        Console.WriteLine("PASS timeline empty, nested, touching and overlapping samples");
    }
}
