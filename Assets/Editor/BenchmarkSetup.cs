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

    [MenuItem("Metropolis/Prepare Benchmark")]
    public static void Prepare()
    {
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
        if (File.Exists(ScenePath)) return;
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

    [MenuItem("Metropolis/Build Mac Benchmark")]
    public static void Build()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            throw new InvalidOperationException("Switch the active build target to macOS first.");
        Prepare();
        const string outputFolder = "Builds/macOS";
        Directory.CreateDirectory(outputFolder);
        var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, outputFolder + "/Metropolis.app",
            BuildTarget.StandaloneOSX, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(report.summary.result.ToString());
    }
}
