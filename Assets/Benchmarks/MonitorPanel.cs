using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Metropolis
{
    [Serializable]
    public class UnityReport
    {
        public string utc = DateTime.UtcNow.ToString("O");
        public string unity = Application.unityVersion;
        public string platform = Application.platform.ToString();
        public string cpu = SystemInfo.processorType;
        public string os = SystemInfo.operatingSystem;
        public string graphics = SystemInfo.graphicsDeviceType.ToString();
        public int workers = JobsUtility.JobWorkerCount;
        public int ramMB = SystemInfo.systemMemorySize;
        public int seed = Scenario.Seed, warmup = Measurement.Warmup;
        public bool debug = Debug.isDebugBuild;
        public List<Measurement> rows = new List<Measurement>();
    }

    [RequireComponent(typeof(UIDocument))]
    public sealed class MonitorPanel : MonoBehaviour
    {
        IEnumerator Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>("MonitorStyle"));
            var status = root.Q<Label>("state");
            var current = root.Q<Label>("case");
            var metrics = root.Q<Label>("metrics");
            var location = root.Q<Label>("location");
            var tc = Application.systemLanguage == SystemLanguage.ChineseTraditional;
            var latin = Resources.Load<Font>("Fonts/Overpass");
            var mono = Resources.Load<Font>("Fonts/OverpassMono");
            var local = tc ? Resources.Load<Font>("Fonts/NotoSansTC") : latin;
            foreach (var label in root.Query<Label>().ToList())
            {
                label.style.unityFontDefinition = StyleKeyword.None;
                label.style.unityFont = label.ClassListContains("data") ? mono :
                    label.ClassListContains("brand") ? latin : local;
            }
            root.Q<Label>("title").text = tc ? "模擬效能測試" : "Simulation benchmark";
            status.text = tc ? "執行中" : "Running";
            var report = new UnityReport();
            string dir = Path.Combine(Application.persistentDataPath, "Benchmarks",
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(dir);
            location.text = dir;
            foreach (var s in Scenario.Suite())
            {
                var input = s.Generate();
                var expected = Oracle.Expected(s, input);
                foreach (Mode mode in Enum.GetValues(typeof(Mode)))
                {
                    current.text = $"{mode}  /  {s.Work}  × {s.Count:N0}" +
                        (s.Nodes == 0 ? "" : $"  /  nodes {s.Nodes}");
                    yield return null;
                    try
                    {
                        long start = Stopwatch.GetTimestamp();
                        using var trial = new UnityTrial(mode, s, input);
                        double setup = Measurement.Ms(Stopwatch.GetTimestamp() - start);
                        void Run(bool sustained)
                        {
                            var r = Measurement.Run(s, mode.ToString(), trial, expected, setup, sustained,
                                Profiler.GetTotalAllocatedMemoryLong);
                            report.rows.Add(r);
                            metrics.text = $"Last   {r.mode} / {r.workload} × {r.count:N0} / {r.window}\n" +
                                $"Mean   {r.meanMs:F4} ms     P95   {r.p95Ms:F4} ms\n" +
                                $"Rate   {r.unitsPerSecond:N0} /s     Unity   {r.nativeBytes / 1048576d:F1} MiB";
                        }
                        Run(false);
                        if (s.Work == Work.Grid && s.Count == 100000) Run(true);
                        File.WriteAllText(Path.Combine(dir, "baseline.json"), JsonUtility.ToJson(report, true));
                        Measurement.Csv(Path.Combine(dir, "baseline.csv"), report.rows.ToArray());
                    }
                    catch (Exception e)
                    {
                        status.text = tc ? "驗證失敗" : "Failed";
                        status.style.color = new Color32(228,119,119,255);
                        Debug.LogException(e);
                        yield break;
                    }
                }
            }
            status.text = tc ? "測試完成" : "Complete";
            current.text = $"{report.rows.Count} / 85";
            Debug.Log("Benchmark complete " + dir);
        }
    }
}
