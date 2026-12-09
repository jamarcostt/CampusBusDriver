using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Environment;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas EditMode de integración runtime para <see cref="DayNightLightingController"/>
    /// y <see cref="BusHeadlightsController"/> sin ensuciar el material skybox en disco.
    /// </summary>
    [TestFixture]
    public sealed class DayNightLightingRuntimeTests
    {
        private const string SkyboxMaterialPath = "Assets/Materials/Environment/Mat_Caceres_Skybox.mat";
        private const string SkyboxShaderName = "CampusBusDriver/CaceresGradientSkybox";

        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<Object> _createdAssets = new List<Object>();

        private Material _savedSkybox;
        private Light _savedSun;
        private AmbientMode _savedAmbientMode;
        private Color _savedAmbientSkyColor;
        private Color _savedAmbientEquatorColor;
        private Color _savedAmbientGroundColor;
        private bool _savedFog;
        private FogMode _savedFogMode;
        private Color _savedFogColor;
        private float _savedFogStartDistance;
        private float _savedFogEndDistance;

        [SetUp]
        public void SetUp()
        {
            _savedSkybox = RenderSettings.skybox;
            _savedSun = RenderSettings.sun;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientSkyColor = RenderSettings.ambientSkyColor;
            _savedAmbientEquatorColor = RenderSettings.ambientEquatorColor;
            _savedAmbientGroundColor = RenderSettings.ambientGroundColor;
            _savedFog = RenderSettings.fog;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogStartDistance = RenderSettings.fogStartDistance;
            _savedFogEndDistance = RenderSettings.fogEndDistance;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();

            RenderSettings.skybox = _savedSkybox;
            RenderSettings.sun = _savedSun;
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientSkyColor = _savedAmbientSkyColor;
            RenderSettings.ambientEquatorColor = _savedAmbientEquatorColor;
            RenderSettings.ambientGroundColor = _savedAmbientGroundColor;
            RenderSettings.fog = _savedFog;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogStartDistance = _savedFogStartDistance;
            RenderSettings.fogEndDistance = _savedFogEndDistance;
        }

        [Test]
        public void ApplyForHour_UpdatesSunSkyboxAndHeadlights_WithoutShadowsAndWithoutDirtyingAsset()
        {
            Material originalSkyboxAsset = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            Assert.That(originalSkyboxAsset, Is.Not.Null, $"Debe existir el material '{SkyboxMaterialPath}'.");

            Material tempSkybox;
            if (originalSkyboxAsset != null)
            {
                tempSkybox = new Material(originalSkyboxAsset);
            }
            else
            {
                Shader skyShader = Shader.Find(SkyboxShaderName);
                Assert.That(skyShader, Is.Not.Null, $"No se encontró el shader '{SkyboxShaderName}'.");
                tempSkybox = new Material(skyShader);
            }
            _createdAssets.Add(tempSkybox);

            GameObject sunGo = new GameObject("Test_DirectionalSun");
            _createdObjects.Add(sunGo);
            Light sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;

            GameObject busGo = new GameObject("Test_CampusBus");
            _createdObjects.Add(busGo);
            BusHeadlightsController headlights = busGo.AddComponent<BusHeadlightsController>();
            headlights.EnsureHeadlightsCreated();

            GameObject controllerGo = new GameObject("Test_DayNightLightingController");
            _createdObjects.Add(controllerGo);
            DayNightLightingController controller = controllerGo.AddComponent<DayNightLightingController>();
            controller.ConfigureForTest(null, sunLight, tempSkybox, null, headlights);

            RenderSettings.skybox = tempSkybox;
            RenderSettings.sun = sunLight;

            // 12:30 - Mediodía
            controller.ApplyForHour(12.5);
            Quaternion middayRot = sunLight.transform.rotation;
            Color middaySunColor = sunLight.color;
            float middaySunIntensity = sunLight.intensity;
            Color middayZenith = tempSkybox.GetColor("_ZenithColor");
            Color middayHorizon = tempSkybox.GetColor("_HorizonColor");
            float middaySkySunIntensity = tempSkybox.GetFloat("_SunIntensity");

            AssertHeadlightsAlwaysShadowless(headlights);
            Assert.That(headlights.LeftSpotLight.enabled, Is.False, "A las 12:30 el faro izquierdo debe estar apagado.");
            Assert.That(headlights.RightSpotLight.enabled, Is.False, "A las 12:30 el faro derecho debe estar apagado.");

            // 18:30 - Hora dorada
            controller.ApplyForHour(18.5);
            Quaternion goldenRot = sunLight.transform.rotation;
            Color goldenSunColor = sunLight.color;
            float goldenSunIntensity = sunLight.intensity;
            Color goldenZenith = tempSkybox.GetColor("_ZenithColor");
            Color goldenHorizon = tempSkybox.GetColor("_HorizonColor");
            float goldenSkySunIntensity = tempSkybox.GetFloat("_SunIntensity");

            Assert.That(Quaternion.Angle(middayRot, goldenRot), Is.GreaterThan(10f));
            Assert.That(goldenSunColor, Is.Not.EqualTo(middaySunColor));
            Assert.That(goldenSunIntensity, Is.LessThan(middaySunIntensity));
            Assert.That(goldenZenith, Is.Not.EqualTo(middayZenith));
            Assert.That(goldenHorizon, Is.Not.EqualTo(middayHorizon));
            Assert.That(goldenSkySunIntensity, Is.GreaterThan(0f));
            AssertHeadlightsAlwaysShadowless(headlights);

            // 21:30 - Noche
            controller.ApplyForHour(21.5);
            Quaternion nightRot = sunLight.transform.rotation;
            Color nightSunColor = sunLight.color;
            float nightSunIntensity = sunLight.intensity;
            Color nightZenith = tempSkybox.GetColor("_ZenithColor");
            Color nightHorizon = tempSkybox.GetColor("_HorizonColor");
            float nightSkySunIntensity = tempSkybox.GetFloat("_SunIntensity");

            Assert.That(Quaternion.Angle(goldenRot, nightRot), Is.GreaterThan(10f));
            Assert.That(nightSunColor, Is.Not.EqualTo(goldenSunColor));
            Assert.That(nightSunIntensity, Is.LessThan(goldenSunIntensity));
            Assert.That(nightZenith, Is.Not.EqualTo(goldenZenith));
            Assert.That(nightHorizon, Is.Not.EqualTo(goldenHorizon));
            Assert.That(nightSkySunIntensity, Is.LessThan(goldenSkySunIntensity));

            AssertHeadlightsAlwaysShadowless(headlights);
            Assert.That(headlights.LeftSpotLight.enabled, Is.True, "A las 21:30 el faro izquierdo debe estar encendido.");
            Assert.That(headlights.RightSpotLight.enabled, Is.True, "A las 21:30 el faro derecho debe estar encendido.");
            Assert.That(headlights.LeftSpotLight.intensity, Is.GreaterThan(0f));
            Assert.That(headlights.RightSpotLight.intensity, Is.GreaterThan(0f));

            Assert.That(
                EditorUtility.IsDirty(originalSkyboxAsset),
                Is.False,
                "El asset original Mat_Caceres_Skybox.mat en disco no debe quedar dirty.");
        }

        [Test]
        public void BusHeadlightsAndStreetLightPool_PositionIntensityAndPooling_WithoutDirtyingDiskMaterials()
        {
            Material originalSkyboxAsset = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            Assert.That(originalSkyboxAsset, Is.Not.Null, $"Debe existir el material '{SkyboxMaterialPath}'.");

            Material tempSkybox = new Material(originalSkyboxAsset);
            _createdAssets.Add(tempSkybox);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material lampEmissiveMat = new Material(litShader);
            Material groundGlowMat = new Material(litShader);
            _createdAssets.Add(lampEmissiveMat);
            _createdAssets.Add(groundGlowMat);

            GameObject sunGo = new GameObject("Test_Pool_DirectionalSun");
            _createdObjects.Add(sunGo);
            Light sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;

            GameObject busGo = new GameObject("Test_Pool_CampusBus");
            busGo.transform.position = Vector3.zero;
            busGo.transform.forward = Vector3.forward;
            _createdObjects.Add(busGo);
            BusHeadlightsController headlights = busGo.AddComponent<BusHeadlightsController>();
            headlights.EnsureHeadlightsCreated();

            // Verificar posicionamiento exacto de los focos delanteros
            Assert.That(headlights.LeftSpotLight.transform.localPosition.x, Is.EqualTo(-0.78f).Within(0.001f));
            Assert.That(headlights.LeftSpotLight.transform.localPosition.y, Is.EqualTo(0.80f).Within(0.001f));
            Assert.That(headlights.LeftSpotLight.transform.localPosition.z, Is.EqualTo(4.18f).Within(0.001f));
            Assert.That(headlights.RightSpotLight.transform.localPosition.x, Is.EqualTo(0.78f).Within(0.001f));
            Assert.That(headlights.RightSpotLight.transform.localPosition.y, Is.EqualTo(0.80f).Within(0.001f));
            Assert.That(headlights.RightSpotLight.transform.localPosition.z, Is.EqualTo(4.18f).Within(0.001f));
            AssertHeadlightsAlwaysShadowless(headlights);

            GameObject poolGo = new GameObject("Test_StreetLightPool");
            _createdObjects.Add(poolGo);
            StreetLightPoolController pool = poolGo.AddComponent<StreetLightPoolController>();

            Vector3[] lampPositions =
            {
                new Vector3(0f, 5f, 12f),
                new Vector3(8f, 5f, 22f),
                new Vector3(-8f, 5f, 28f),
                new Vector3(0f, 5f, -15f),
                new Vector3(12f, 5f, 35f),
                new Vector3(0f, 5f, 120f), // fuera de radio 65 m
            };

            pool.ConfigureSerializedForEditor(lampPositions, busGo.transform, lampEmissiveMat, groundGlowMat, null);
            pool.EnsurePoolCreated();

            Assert.That(pool.PooledLights.Count, Is.EqualTo(5), "StreetLightPoolController debe pre-crear exactamente 5 PointLights.");
            for (int i = 0; i < pool.PooledLights.Count; i++)
            {
                Light l = pool.PooledLights[i];
                Assert.That(l, Is.Not.Null);
                Assert.That(l.type, Is.EqualTo(LightType.Point));
                Assert.That(l.shadows, Is.EqualTo(LightShadows.None));
            }

            GameObject controllerGo = new GameObject("Test_Pool_DayNightLightingController");
            _createdObjects.Add(controllerGo);
            DayNightLightingController controller = controllerGo.AddComponent<DayNightLightingController>();
            controller.ConfigureForTest(null, sunLight, tempSkybox, null, headlights, pool);

            // 12:30 - Mediodía: todas las farolas apagadas
            controller.ApplyForHour(12.5);
            for (int i = 0; i < pool.PooledLights.Count; i++)
            {
                Assert.That(pool.PooledLights[i].enabled, Is.False, $"A las 12:30 PooledLights[{i}] debe estar apagada.");
            }

            // 21:30 - Noche: focos >= 180f y 5 farolas activas y posicionadas sobre las cercanas
            controller.ApplyForHour(21.5);
            Assert.That(headlights.LeftSpotLight.enabled, Is.True);
            Assert.That(headlights.RightSpotLight.enabled, Is.True);
            Assert.That(headlights.LeftSpotLight.intensity, Is.GreaterThanOrEqualTo(180f));
            Assert.That(headlights.RightSpotLight.intensity, Is.GreaterThanOrEqualTo(180f));
            AssertHeadlightsAlwaysShadowless(headlights);

            int activePoolLights = 0;
            for (int i = 0; i < pool.PooledLights.Count; i++)
            {
                Light l = pool.PooledLights[i];
                Assert.That(l.shadows, Is.EqualTo(LightShadows.None));
                if (l.enabled)
                {
                    activePoolLights++;
                    Assert.That(l.intensity, Is.GreaterThan(0f));
                    Assert.That(l.transform.position, Is.Not.EqualTo(new Vector3(0f, 5f, 120f)),
                        "La farola a 120 m debe quedar fuera del radio de activación.");
                }
            }
            Assert.That(activePoolLights, Is.EqualTo(5), "A las 21:30 deben activarse las 5 farolas cercanas.");

            Assert.That(
                EditorUtility.IsDirty(originalSkyboxAsset),
                Is.False,
                "El asset original Mat_Caceres_Skybox.mat en disco no debe quedar dirty.");
        }

        private static void AssertHeadlightsAlwaysShadowless(BusHeadlightsController headlights)
        {
            Assert.That(headlights.LeftSpotLight, Is.Not.Null);
            Assert.That(headlights.RightSpotLight, Is.Not.Null);
            Assert.That(headlights.LeftSpotLight.type, Is.EqualTo(LightType.Spot));
            Assert.That(headlights.RightSpotLight.type, Is.EqualTo(LightType.Spot));
            Assert.That(headlights.LeftSpotLight.shadows, Is.EqualTo(LightShadows.None));
            Assert.That(headlights.RightSpotLight.shadows, Is.EqualTo(LightShadows.None));
        }
    }
}
