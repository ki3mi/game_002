using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EcoElectry.Tests.EditMode
{
    public sealed class AtmosphereSetupTests
    {
        [TestCase("PC")]
        [TestCase("Mobile")]
        public void QualityRendererIncludesOneWorkingAtmospherePass(string tier)
        {
            var pipeline = new SerializedObject(AssetDatabase.LoadMainAssetAtPath($"Assets/Settings/{tier}_RPAsset.asset"));
            var renderers = pipeline.FindProperty("m_RendererDataList");
            var defaultRenderer = renderers.GetArrayElementAtIndex(pipeline.FindProperty("m_DefaultRendererIndex").intValue);
            var renderer = new SerializedObject(defaultRenderer.objectReferenceValue);
            var features = renderer.FindProperty("m_RendererFeatures");
            var atmosphere = Enumerable.Range(0, features.arraySize)
                .Select(index => features.GetArrayElementAtIndex(index).objectReferenceValue)
                .Single(feature => feature != null && feature.GetType().Name == "SchoolAtmosphereFeature");
            var setup = new SerializedObject(atmosphere);
            Assert.That(setup.FindProperty("m_Active").boolValue, Is.True);
            Assert.That(setup.FindProperty("blueNoise").objectReferenceValue, Is.TypeOf<Texture2D>());
            var shader = setup.FindProperty("atmosphere").objectReferenceValue as Shader;
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(4));
        }

        [Test]
        public void GlobalProfileKeepsTheFlashlightBelowTheWashoutLevel()
        {
            var optics = AssetDatabase.LoadAllAssetsAtPath("Assets/Settings/DefaultVolumeProfile.asset")
                .Single(asset => asset != null && asset.GetType().Name == "SchoolAtmosphere");
            var density = new SerializedObject(optics).FindProperty("scattering");
            Assert.That(density.FindPropertyRelative("m_OverrideState").boolValue, Is.True);
            Assert.That(density.FindPropertyRelative("m_Value").floatValue, Is.InRange(.0001f, .01f));
        }
    }
}
