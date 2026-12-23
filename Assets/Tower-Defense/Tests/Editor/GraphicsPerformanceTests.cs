using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TowerDefense.Tests
{
    public sealed class GraphicsPerformanceTests
    {
        [Test]
        public void CourtyardDetailsStayInsideTheFloorAndDoNotAffectCombatOrNavigation()
        {
            var scene = CityTestScene.Open();
            try
            {
                var renderers = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
                var floor = renderers.Single(r => r.name == "Base courtyard").bounds;
                var details = renderers.Single(r => r.name == "CourtyardDetails");
                Assert.That(details.enabled && details.gameObject.activeSelf, Is.True);
                Assert.That(details.bounds.min.y, Is.EqualTo(floor.max.y).Within(.002f));
                Assert.That(details.bounds.min.x, Is.InRange(floor.min.x, floor.center.x - 22f));
                Assert.That(details.bounds.max.x, Is.InRange(floor.center.x + 22f, floor.max.x));
                Assert.That(details.bounds.min.z, Is.GreaterThan(floor.min.z));
                Assert.That(details.bounds.max.z, Is.LessThan(floor.max.z));
                var mesh = details.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.subMeshCount, Is.EqualTo(details.sharedMaterials.Length));
                Assert.That(details.sharedMaterials.Distinct().Count(), Is.EqualTo(mesh.subMeshCount));
                Assert.That(details.sharedMaterials.All(m => m != null), Is.True);
                Assert.That(mesh.subMeshCount, Is.LessThanOrEqualTo(7));
                var lamps = details.GetComponentsInChildren<CourtyardLighting>(true).Single();
                Assert.That(details.GetComponentsInChildren<Renderer>(true), Has.Length.EqualTo(2));
                var lightRenderer = lamps.GetComponent<MeshRenderer>();
                Assert.That(lightRenderer.enabled, Is.False);
                Assert.That(lightRenderer.sharedMaterials, Has.Length.EqualTo(1));
                Assert.That(lightRenderer.sharedMaterial.shader.name, Is.EqualTo("Tower Defense/Ground Light"));
                Assert.That(lightRenderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
                var lampData = new SerializedObject(lamps);
                foreach (string key in new[] { "beaconMesh", "fullMesh" })
                {
                    var glow = (Mesh)lampData.FindProperty(key).objectReferenceValue;
                    Assert.That(glow.subMeshCount, Is.EqualTo(1));
                    Assert.That(glow.triangles.Length / 3, Is.EqualTo(key == "beaconMesh" ? 4 : 28));
                }
                Assert.That(details.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(details.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true), Is.Empty);
                Assert.That(details.GetComponentsInChildren<Light>(true), Is.Empty);
                Assert.That(details.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void LevelWiresPhaseLightingAndUsesASinglePoweredYardSurface()
        {
            var scene = CityTestScene.Open();
            try
            {
                var phase = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<WaveEnvironmentLighting>(true)).Single();
                var settings = new SerializedObject(phase);
                Assert.That(settings.FindProperty("directionalLight").objectReferenceValue, Is.TypeOf<Light>());
                Assert.That(settings.FindProperty("lightingVolume").objectReferenceValue, Is.Not.Null);

                var yard = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<YardPowerDisplay>(true)).Single();
                var renderer = yard.GetComponent<MeshRenderer>();
                Assert.That(yard.GetComponent<MeshFilter>().sharedMesh.subMeshCount, Is.EqualTo(1));
                Assert.That(renderer.sharedMaterials, Has.Length.EqualTo(1));
                Assert.That(renderer.sharedMaterial.HasProperty("_YardPowered"), Is.True);
                Assert.That(renderer.sharedMaterial.HasProperty("_YardPowerProgress"), Is.True);
                var network = (YardPowerNetwork)new SerializedObject(yard).FindProperty("network").objectReferenceValue;
                Assert.That(network, Is.Not.Null);
                Assert.That(new SerializedObject(network).FindProperty("grid").objectReferenceValue, Is.TypeOf<LevelGrid>());
                Assert.That(network.GetComponent<MeshRenderer>().sharedMaterial.shader.name,
                    Is.EqualTo("Tower Defense/Yard Power Conduit"));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void DesktopBuildUsesNativeResolutionAndMsaaWithoutChangingAndroidDefault()
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").First();
            var settings = new SerializedObject(asset);
            var levels = settings.FindProperty("m_QualitySettings");
            int desktop = Enumerable.Range(0, levels.arraySize).Single(i =>
                levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "Desktop");
            var pipeline = levels.GetArrayElementAtIndex(desktop).FindPropertyRelative("customRenderPipeline")
                .objectReferenceValue;
            Assert.That(pipeline, Is.Not.Null);
            Assert.That(pipeline.name, Is.EqualTo("PC_RPAsset"));
            Assert.That(new SerializedObject(pipeline).FindProperty("m_RenderScale").floatValue, Is.EqualTo(1f));
            Assert.That(new SerializedObject(pipeline).FindProperty("m_MSAA").intValue, Is.EqualTo(4));
            var defaults = settings.FindProperty("m_PerPlatformDefaultQuality");
            int DefaultFor(string platform) => Enumerable.Range(0, defaults.arraySize)
                .Select(i => defaults.GetArrayElementAtIndex(i))
                .Single(p => p.FindPropertyRelative("first").stringValue == platform)
                .FindPropertyRelative("second").intValue;
            Assert.That(DefaultFor("Standalone"), Is.EqualTo(desktop));
            int android = DefaultFor("Android");
            Assert.That(levels.GetArrayElementAtIndex(android).FindPropertyRelative("name").stringValue,
                Is.EqualTo("Mobile"));
        }

        [Test]
        public void UltimateEffectPreservesMobileAlphaAndAdditiveGlow()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Tower-Defense/Prefabs/Effects/UltimateExplosion.prefab");
            var renderers = prefab.GetComponentsInChildren<ParticleSystemRenderer>(true);
            Assert.That(renderers, Is.Not.Empty);
            foreach (var renderer in renderers)
            foreach (var material in renderer.sharedMaterials)
            {
                Assert.That(material.mainTexture, Is.Not.Null, material.name);
                var importer = (TextureImporter)AssetImporter.GetAtPath(
                    AssetDatabase.GetAssetPath(material.mainTexture));
                var android = importer.GetPlatformTextureSettings("Android");
                Assert.That(importer.DoesSourceTextureHaveAlpha(), Is.True, material.name);
                Assert.That(android.overridden, Is.True, material.name);
                Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8), material.name);
                Assert.That(android.allowsAlphaSplitting, Is.False, material.name);
                Assert.That(material.GetFloat("_Surface"), Is.EqualTo(1f), material.name);
                Assert.That(material.GetFloat("_ZWrite"), Is.Zero, material.name);
                Assert.That(material.GetFloat("_SoftParticlesEnabled"), Is.Zero, material.name);
                if (material.name.EndsWith("_ADD"))
                    Assert.That(material.GetFloat("_DstBlend"),
                        Is.EqualTo((float)UnityEngine.Rendering.BlendMode.One), material.name);
            }
        }
        [Test]
        public void DesktopWindowModePersistsAndDefaultsToBorderless()
        {
            const string key = GamePerformanceSettings.WindowModeKey;
            int? saved = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null;
            try
            {
                PlayerPrefs.DeleteKey(key);
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.DesktopWindowMode,
                    Is.EqualTo(GamePerformanceSettings.WindowMode.Borderless));
                foreach (var mode in new[] { GamePerformanceSettings.WindowMode.Fullscreen,
                    GamePerformanceSettings.WindowMode.Windowed, GamePerformanceSettings.WindowMode.Borderless })
                {
                    GamePerformanceSettings.SetWindowMode(mode);
                    GamePerformanceSettings.LoadGraphicsPreferences();
                    Assert.That(GamePerformanceSettings.DesktopWindowMode, Is.EqualTo(mode));
                }
                Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                    GamePerformanceSettings.SetWindowMode((GamePerformanceSettings.WindowMode)99));
            }
            finally
            {
                Restore(key, saved);
                GamePerformanceSettings.LoadGraphicsPreferences();
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void LightingAndNormalMapsAreIndependentAndPersist()
        {
            var lightingKey = GamePerformanceSettings.LightingKey;
            var normalsKey = GamePerformanceSettings.NormalMapsKey;
            int? oldLighting = PlayerPrefs.HasKey(lightingKey) ? PlayerPrefs.GetInt(lightingKey) : null;
            int? oldNormals = PlayerPrefs.HasKey(normalsKey) ? PlayerPrefs.GetInt(normalsKey) : null;
            try
            {
                PlayerPrefs.DeleteKey(lightingKey);
                PlayerPrefs.DeleteKey(normalsKey);
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.Lighting, Is.EqualTo(GamePerformanceSettings.LightingMode.Standard));
                Assert.That(GamePerformanceSettings.NormalMaps, Is.True);

                GamePerformanceSettings.SetLighting(GamePerformanceSettings.LightingMode.Simple);
                Assert.That(GamePerformanceSettings.NormalMaps, Is.True);
                GamePerformanceSettings.ToggleNormalMaps();
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.Lighting, Is.EqualTo(GamePerformanceSettings.LightingMode.Simple));
                Assert.That(GamePerformanceSettings.NormalMaps, Is.False);
            }
            finally
            {
                Restore(lightingKey, oldLighting);
                Restore(normalsKey, oldNormals);
                GamePerformanceSettings.LoadGraphicsPreferences();
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void AndroidRenderScalePersistsIndependentlyOfQuality()
        {
            const string qualityKey = GamePerformanceSettings.AndroidQualityKey;
            const string scaleKey = GamePerformanceSettings.AndroidRenderScaleKey;
            int? oldQuality = PlayerPrefs.HasKey(qualityKey) ? PlayerPrefs.GetInt(qualityKey) : null;
            int? oldScale = PlayerPrefs.HasKey(scaleKey) ? PlayerPrefs.GetInt(scaleKey) : null;
            try
            {
                PlayerPrefs.DeleteKey(scaleKey);
                GamePerformanceSettings.SetAndroidQuality(GamePerformanceSettings.AndroidQuality.Low);
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.RenderScalePercent, Is.EqualTo(80));

                GamePerformanceSettings.SetRenderScalePercent(67);
                GamePerformanceSettings.SetAndroidQuality(GamePerformanceSettings.AndroidQuality.Balanced);
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.MobileQuality, Is.EqualTo(GamePerformanceSettings.AndroidQuality.Balanced));
                Assert.That(GamePerformanceSettings.RenderScalePercent, Is.EqualTo(67));
            }
            finally
            {
                Restore(qualityKey, oldQuality);
                Restore(scaleKey, oldScale);
                GamePerformanceSettings.LoadGraphicsPreferences();
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void AmbientOcclusionChoicePersistsAcrossQualityChanges()
        {
            const string key = GamePerformanceSettings.AmbientOcclusionKey;
            const string qualityKey = GamePerformanceSettings.AndroidQualityKey;
            int? original = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null;
            int? originalQuality = PlayerPrefs.HasKey(qualityKey) ? PlayerPrefs.GetInt(qualityKey) : null;
            try
            {
                PlayerPrefs.DeleteKey(key);
                GamePerformanceSettings.SetAndroidQuality(GamePerformanceSettings.AndroidQuality.High);
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.AmbientOcclusion,
                    Is.EqualTo(GamePerformanceSettings.SupportsAndroidQuality));

                GamePerformanceSettings.SetAmbientOcclusion(false);
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.AmbientOcclusion, Is.False);

                GamePerformanceSettings.SetAmbientOcclusion(true);
                GamePerformanceSettings.SetAndroidQuality(GamePerformanceSettings.AndroidQuality.Low);
                GamePerformanceSettings.LoadGraphicsPreferences();
                Assert.That(GamePerformanceSettings.AmbientOcclusion, Is.True);
            }
            finally
            {
                Restore(key, original);
                Restore(qualityKey, originalQuality);
                GamePerformanceSettings.LoadGraphicsPreferences();
                PlayerPrefs.Save();
            }
        }

        [TestCase("Mobile_RPAsset", true)]
        [TestCase("Mobile_RPAsset_Balanced", false)]
        [TestCase("Mobile_RPAsset_Low", false)]
        [TestCase("PC_RPAsset", false)]
        public void GraphicsProfilesProvideBothAmbientOcclusionRenderers(string asset, bool defaultEnabled)
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                $"Assets/Tower-Defense/Settings/{asset}.asset");

            Assert.That(GamePerformanceSettings.FindAmbientOcclusionRenderer(pipeline, defaultEnabled), Is.Zero);
            Assert.That(GamePerformanceSettings.FindAmbientOcclusionRenderer(pipeline, !defaultEnabled), Is.EqualTo(1));
        }

        [Test]
        public void AuthoredVariantsKeepSourceAndRemoveNormalSamplingIndependently()
        {
            var profiles = AssetDatabase.LoadAssetAtPath<GraphicsMaterialProfiles>(
                "Assets/Tower-Defense/Resources/GraphicsMaterialProfiles.asset");
            Assert.That(profiles, Is.Not.Null);
            var variant = profiles.variants.First(v => v.simple != null && v.simpleWithoutNormals != null);
            var standard = GamePerformanceSettings.LightingMode.Standard;
            var simple = GamePerformanceSettings.LightingMode.Simple;
            Assert.That(variant.Select(standard, true), Is.SameAs(variant.source));
            Assert.That(variant.Select(simple, true).shader.name, Is.EqualTo("Universal Render Pipeline/Simple Lit"));
            Assert.That(variant.Select(simple, true).IsKeywordEnabled("_NORMALMAP"), Is.True);
            foreach (var mode in new[] { standard, simple })
            {
                var noNormals = variant.Select(mode, false);
                Assert.That(noNormals.IsKeywordEnabled("_NORMALMAP"), Is.False);
                Assert.That(noNormals.GetTexture("_BumpMap"), Is.Null);
                Assert.That(noNormals.GetTexture("_BaseMap"), Is.EqualTo(variant.source.GetTexture("_BaseMap")));
            }
            Assert.That(variant.source.IsKeywordEnabled("_NORMALMAP"), Is.True);
        }

        [Test]
        public void SimpleLightingKeepsMaterialSlotsAndIncludesInactiveChildren()
        {
            var profiles = Resources.Load<GraphicsMaterialProfiles>(GraphicsMaterialProfiles.ResourceName);
            var variant = profiles.variants.First(v => v.simple != null && v.source != null);
            const string lighting = GamePerformanceSettings.LightingKey, normals = GamePerformanceSettings.NormalMapsKey;
            int? oldLight = PlayerPrefs.HasKey(lighting) ? PlayerPrefs.GetInt(lighting) : null;
            int? oldNormal = PlayerPrefs.HasKey(normals) ? PlayerPrefs.GetInt(normals) : null;
            var root = new GameObject("Material profile test");
            try
            {
                PlayerPrefs.SetInt(lighting, (int)GamePerformanceSettings.LightingMode.Simple);
                PlayerPrefs.SetInt(normals, 1);
                GamePerformanceSettings.LoadGraphicsPreferences();
                var a = root.AddComponent<MeshRenderer>();
                a.sharedMaterials = new[] { variant.source, null, variant.source };
                var child = new GameObject("Pooled model");
                child.transform.SetParent(root.transform);
                var b = child.AddComponent<MeshRenderer>();
                b.sharedMaterial = variant.source;
                child.SetActive(false);
                GraphicsMaterialProfiles.Apply(root);
                Assert.That(a.sharedMaterials, Is.EqualTo(new[] { variant.simple, null, variant.simple }));
                Assert.That(b.sharedMaterials, Is.EqualTo(new[] { variant.simple }));
                Assert.That(child.activeSelf, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Restore(lighting, oldLight);
                Restore(normals, oldNormal);
                GamePerformanceSettings.LoadGraphicsPreferences();
            }
        }

        [Test]
        public void P99DistinguishesRecurringSlowFramesFromTheWorstFrame()
        {
            using var measurement = new PerformanceMeasurement();
            Assert.That(measurement.Metrics.FrameP99, Is.Zero);
            for (int i = 0; i < 97; i++) measurement.Tick(.015625f, 1, false, 0);
            measurement.Tick(.03125f, 1, false, 0);
            measurement.Tick(.03125f, 1, false, 0);
            measurement.Tick(.5f, 1, false, 0);
            Assert.That(measurement.Metrics.FrameP95, Is.EqualTo(15.75));
            Assert.That(measurement.Metrics.FrameP99, Is.EqualTo(31.25));
        }

        [Test]
        public void MeasurementKeepsTheEntireRunAndItsWorstFrame()
        {
            using var measurement = new PerformanceMeasurement();
            Assert.That(measurement.HasFrames, Is.False);
            measurement.Tick(0f, 1, false, 0);
            Assert.That(measurement.HasFrames, Is.False);
            for (int i = 0; i < 6400; i++)
                measurement.Tick(.015625f, 1, false, 0);
            measurement.Tick(.5f, 2, true, 18);

            Assert.That(measurement.Elapsed, Is.EqualTo(100.5d));
            Assert.That(measurement.Report(), Does.Contain("1–2").And.Contain("18").And.Contain("500"));
            Assert.That(measurement.Summary(), Does.Contain("P95").And.Contain("15"));
        }

        private static void Restore(string key, int? oldValue)
        {
            if (oldValue.HasValue) PlayerPrefs.SetInt(key, oldValue.Value);
            else PlayerPrefs.DeleteKey(key);
        }
    }
}
