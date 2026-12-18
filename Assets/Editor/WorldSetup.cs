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
    static void Build()
    {
        if (!Ready() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            throw new InvalidOperationException("Switch the active build target to macOS first.");
        EditorUserBuildSettings.SetPlatformSettings("Standalone","OSXUniversal","Architecture","ARM64");
        const string output = "Builds/macOS/MetropolisWorld.app";
        Directory.CreateDirectory("Builds/macOS");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { World, Type },
            target = BuildTarget.StandaloneOSX,
            locationPathName = output,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(report.summary.result.ToString());
        Debug.Log("Built Phase 01 at " + output);
        EditorUtility.RevealInFinder(Path.GetFullPath(output));
    }
}
