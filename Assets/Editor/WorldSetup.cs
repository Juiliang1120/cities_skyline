using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class WorldSetup
{
    const string Base = "Assets/Metropolis/Scenes/";
    const string World = Base + "JadeInlet.unity", Type = Base + "Typography.unity";
    const string OpenMenu = "Metropolis/Phase 01/Open World";
    const string TypeMenu = "Metropolis/Phase 01/Open Typography";
    const string BuildMenu = "Metropolis/Phase 01/Build Mac World";

    const string Roads = Base + "Roads.unity";
    const string RoadMenu = "Metropolis/Phase 02/Open Roads";
    const string RoadBuild = "Metropolis/Phase 02/Build Mac Roads";
    const string Review = "Metropolis/Phase 02/Build and Review Mac";

    const string Traffic = Base + "Traffic.unity";
    const string TrafficMenu = "Metropolis/Phase 03/Open Traffic";
    const string TrafficBuild = "Metropolis/Phase 03/Build Mac Traffic";
    const string TrafficReview = "Metropolis/Phase 03/Build and Review Mac";

    const string Taipei = Base + "Taipei.unity";
    const string TaipeiMenu = "Metropolis/Phase 03/Open Taipei";
    const string TaipeiBuild = "Metropolis/Phase 03/Build Mac Taipei";

    [MenuItem(TaipeiMenu)]
    static void OpenTaipei() => Open(Taipei);

    [MenuItem(TaipeiBuild)]
    static void BuildTaipei() => BuildPlayer("MetropolisTaipei",false,Taipei);

    [MenuItem(TaipeiMenu, true)]
    [MenuItem(TaipeiBuild, true)]
    [MenuItem(TrafficMenu, true)]
    [MenuItem(TrafficBuild, true)]
    [MenuItem(TrafficReview, true)]
    [MenuItem(RoadMenu, true)]
    [MenuItem(RoadBuild, true)]
    [MenuItem(Review, true)]
    [MenuItem(OpenMenu, true)]
    [MenuItem(TypeMenu, true)]
    [MenuItem(BuildMenu, true)]
    static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

    [MenuItem(OpenMenu)]
    static void OpenWorld() => Open(World);

    [MenuItem(TypeMenu)]
    static void OpenType() => Open(Type);

    static void Open(string path)
    {
        if (Ready() && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(path);
    }

    [MenuItem(BuildMenu)]
    static void Build() => BuildPlayer("MetropolisWorld",false,World,Type);

    [MenuItem(TrafficMenu)]
    static void OpenTraffic() => Open(Traffic);

    [MenuItem(TrafficBuild)]
    static void BuildTraffic() => BuildPlayer("MetropolisTraffic",false,Traffic);

    [MenuItem(TrafficReview)]
    static void ReviewTraffic() => BuildPlayer("MetropolisTraffic",true,Traffic);

    [MenuItem(RoadMenu)]
    static void OpenRoads() => Open(Roads);

    [MenuItem(RoadBuild)]
    static void BuildRoads() => BuildPlayer("MetropolisRoads",false,Roads);

    [MenuItem(Review)]
    static void ReviewRoads() => BuildPlayer("MetropolisRoads",true,Roads);

    static void BuildPlayer(string name,bool review,params string[] scenes)
    {
        if (!Ready() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            throw new InvalidOperationException("Switch the active build target to macOS first.");
        EditorUserBuildSettings.SetPlatformSettings("Standalone","OSXUniversal","Architecture","ARM64");
        if (review && Application.platform!=RuntimePlatform.OSXEditor)
            throw new InvalidOperationException("Launch the review from the macOS Editor.");
        string output = "Builds/macOS/"+name+".app";
        Directory.CreateDirectory("Builds/macOS");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = scenes,
            target = BuildTarget.StandaloneOSX,
            locationPathName = output,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(report.summary.result.ToString());
        Debug.Log("Built " + output);
        if (review)
        {
            string flag=scenes[0]==Traffic ? "-trafficReview" : "-roadsReview";
            var start = new System.Diagnostics.ProcessStartInfo("/usr/bin/open",
                "-n \""+Path.GetFullPath(output)+"\" --args "+flag) { UseShellExecute=false };
            using (System.Diagnostics.Process.Start(start)) { }
            return;
        }
        EditorUtility.RevealInFinder(Path.GetFullPath(output));
    }
}
