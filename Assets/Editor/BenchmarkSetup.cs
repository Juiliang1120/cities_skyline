using System;
using System.IO;
using Metropolis;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public static class BenchmarkSetup
{
    const string Folder = "Assets/Phase00";
    const string ScenePath = Folder + "/Benchmark.unity";
    const string PrepareMenu = "Metropolis/Prepare Benchmark";
    const string BuildMenu = "Metropolis/Build Mac Benchmark";

    const string SoakMenu = "Metropolis/Run Mac Soak (15 min)";

    [MenuItem(SoakMenu, true)]
    [MenuItem(PrepareMenu, true)]
    [MenuItem(BuildMenu, true)]
    static bool InEditMode() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(PrepareMenu)]
    public static void Prepare()
    {
        if (!TryPrepare()) return;
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath));
        Debug.Log($"Open {ScenePath} and press Play to run the benchmark.");
    }

    static bool TryPrepare()
    {
        if (!InEditMode())
        {
            Debug.LogWarning("Stop Play Mode before preparing the benchmark.");
            return false;
        }

        // Additive creation requires a saved scene, even for a pristine Untitled scene.
        if (!File.Exists(ScenePath))
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var openScene = SceneManager.GetSceneAt(i);
                if (!string.IsNullOrEmpty(openScene.path)) continue;
                if (Application.isBatchMode)
                    throw new InvalidOperationException("Open a saved scene before preparing the benchmark in batch mode.");
                string path = EditorUtility.SaveFilePanelInProject(
                    "Save Untitled before preparing the benchmark", "Starter", "unity",
                    "Save your current scene separately from the generated Benchmark scene.");
                if (string.IsNullOrEmpty(path)) return false;
                if (string.Equals(path, ScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning("Benchmark.unity is reserved. Save the current scene as Assets/Starter.unity.");
                    return false;
                }
                if (!EditorSceneManager.SaveScene(openScene, path)) return false;
            }
        }

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Phase00");
        var renderer = Asset<UniversalRendererData>("Renderer", () => ScriptableObject.CreateInstance<UniversalRendererData>());
        var pipeline = Asset("Pipeline", () => UniversalRenderPipelineAsset.Create(renderer));
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { GraphicsDeviceType.Metal });
        EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "ARM64");
        var panel = Asset("Panel", () => ScriptableObject.CreateInstance<PanelSettings>());
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1280, 720);
        panel.match = .5f;
        EditorUtility.SetDirty(panel);
        AssetDatabase.SaveAssets();
        if (File.Exists(ScenePath)) return true;
        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(17, 24, 32, 255);
            var doc = new GameObject("Monitor").AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = Resources.Load<VisualTreeAsset>("Monitor");
            if (!doc.visualTreeAsset) throw new InvalidOperationException("Missing Monitor UXML");
            doc.gameObject.AddComponent<MonitorPanel>();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
        return true;
    }

    static T Asset<T>(string name, Func<T> create) where T : UnityEngine.Object
    {
        string path = Folder + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing) return existing;
        if (File.Exists(path)) throw new IOException(path);
        T asset = create();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    [MenuItem(BuildMenu)]
    public static void Build() => BuildMac(false);

    [MenuItem(SoakMenu)]
    static void Soak() => BuildMac(true);

    static void BuildMac(bool soak)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            throw new InvalidOperationException("Switch the active build target to macOS first.");
        if (!TryPrepare()) return;
        const string outputFolder = "Builds/macOS";
        Directory.CreateDirectory(outputFolder);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { ScenePath },
            locationPathName = outputFolder + (soak ? "/MetropolisSoak.app" : "/Metropolis.app"),
            target = BuildTarget.StandaloneOSX,
            options = soak ? BuildOptions.AutoRunPlayer : BuildOptions.None,
            extraScriptingDefines = soak ? new[] { "METROPOLIS_SOAK" } : Array.Empty<string>()
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(report.summary.result.ToString());
    }
}
