using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Metropolis.Foundation.Tests
{
    public sealed class WorldAssetsTests
    {
        [Test]
        public void HudImportsWithAllControlsAndTheme()
        {
            var tree = Resources.Load<VisualTreeAsset>("Atlas/World");
            Assert.IsNotNull(tree);
            var root = tree.CloneTree().Q("world");
            Assert.IsNotNull(root);
            Assert.IsNotNull(Resources.Load<StyleSheet>("Atlas/Theme"));
            var theme = Resources.Load<ThemeStyleSheet>("Atlas/Runtime");
            Assert.IsNotNull(theme);
            var template = Resources.Load<PanelSettings>("Atlas/WorldPanel");
            Assert.IsNotNull(template);
            Assert.AreEqual(theme,template.themeStyleSheet);
            var instance = Object.Instantiate(template);
            try
            {
                Assert.AreEqual(theme,instance.themeStyleSheet);
                Assert.AreEqual(PanelScaleMode.ConstantPixelSize,instance.scaleMode);
                instance.scale = 1.25f;
                Assert.AreEqual(1f,template.scale);
            }
            finally { Object.DestroyImmediate(instance); }
            foreach (var id in new[] { "stats","type","language","options","lines","home","map",
                "clear","focus","pause","normal","fast","max","close","smaller","larger",
                "slower","faster","motion" })
                Assert.IsNotNull(root.Q<Button>(id),id);
            foreach (var id in new[] { "surface","overview","specimen","inspector","playback" })
                Assert.IsNotNull(root.Q(id),id);
        }

        [Test]
        public void RoadDockAndPreviewResourcesAreAvailable()
        {
            var tree=Resources.Load<VisualTreeAsset>("Atlas/RoadDock");
            Assert.IsNotNull(tree);
            Assert.IsNotNull(Resources.Load<StyleSheet>("Atlas/RoadTheme"));
            var dock=tree.CloneTree();
            foreach(var id in new[]{"road","demo","undo","redo","chain","upgrade","network","straight","curve","angle","grid","snap","raise","lower"})
                Assert.IsNotNull(dock.Q<Button>(id),id);
            for(int i=0;i<4;i++)
            {
                Assert.IsNotNull(dock.Q<Button>("road"+i));
                Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/road"+i));
                Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/section"+i));
            }
            foreach(string name in new[]{"redo","chain","upgrade"})
                Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/"+name));
            Assert.IsNotNull(dock.Q("segmentDetails"));
            Assert.IsNotNull(dock.Q<Label>("segmentRate"));
            var shader=Resources.Load<Shader>("Atlas/Road");
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var font=Resources.Load<Font>("Fonts/NotoSansTC");
            foreach(char c in "林蔭大道辦適合市區幹道可減少空氣污染") Assert.IsTrue(font.HasCharacter(c),c.ToString());
        }

        [Test]
        public void TrafficSceneAndDemandControlsAreAvailable()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Metropolis/Scenes/Traffic.unity"));
            var dock=Resources.Load<VisualTreeAsset>("Atlas/RoadDock").CloneTree();
            foreach(var id in new[]{"bus","flowOff","flowLight","flowNormal","flowHeavy"})
                Assert.IsNotNull(dock.Q<Button>(id),id);
            foreach(var id in new[]{"carsValue","speedValue","queueValue","arrivalsValue"})
                Assert.IsNotNull(dock.Q<Label>(id),id);
            var font=Resources.Load<Font>("Fonts/NotoSansTC");
            foreach(char c in "交通測試車流停發低一般高車輛均速排隊抵達請先鋪路")
                Assert.IsTrue(font.HasCharacter(c),c.ToString());
        }

        [Test]
        public void TerrainShaderAndTypefaceResourcesAreAvailable()
        {
            var shader = Resources.Load<Shader>("Atlas/Coast");
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader),"Coast shader failed to compile");
            foreach (var weight in new[] { "400","","600","700" })
            {
                Assert.IsNotNull(Resources.Load<Font>("Fonts/Overpass"+weight));
                var tc = Resources.Load<Font>("Fonts/NotoSansTC"+weight);
                Assert.IsNotNull(tc);
                foreach (char ch in "青嶼灣") Assert.IsTrue(tc.HasCharacter(ch),weight+" "+ch);
            }
            Assert.IsNotNull(Resources.Load<Font>("Fonts/OverpassMono400"));
        }
    }
}
