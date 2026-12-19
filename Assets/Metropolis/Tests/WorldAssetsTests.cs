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
