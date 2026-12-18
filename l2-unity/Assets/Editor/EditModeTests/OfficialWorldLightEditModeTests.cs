using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class OfficialWorldLightEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        OfficialWorldLightTable.ClearForTests();
    }

    [Test]
    public void PaagrioTemplePitLightsArePresentWithWarmOrangeColorAndRadius()
    {
        OfficialWorldLightTable.ClearForTests();
        OfficialWorldLightTable.Load();
        Assert.IsTrue(OfficialWorldLightTable.HasLights, "official-world-lights.json.gz should contain lights");

        IReadOnlyList<OfficialWorldLightTable.Entry> tileLights = OfficialWorldLightTable.ForMap("18_14");
        Assert.Greater(tileLights.Count, 0, "18_14 should have official static Light actors");

        var expectedNames = new HashSet<string> { "Light14", "Light52", "Light80", "Light98" };
        var found = new HashSet<string>();
        for (int i = 0; i < tileLights.Count; i++)
        {
            OfficialWorldLightTable.Entry e = tileLights[i];
            if (!expectedNames.Contains(e.name))
                continue;
            found.Add(e.name);
            Assert.AreEqual(400f, e.brightness, 0.01f, e.name);
            Assert.AreEqual(15, e.hue, e.name);
            Assert.AreEqual(50, e.saturation, e.name);
            Assert.AreEqual(15f, e.radius, 0.01f, e.name);
            Assert.Greater(e.UnityColor.r, e.UnityColor.g, e.name + " should be warm orange-red");
            Assert.Greater(e.UnityColor.g, e.UnityColor.b, e.name + " should be warm orange-red");
            Assert.AreEqual(400f / 52.5f, e.UnityRange, 0.05f, e.name + " range in meters");
            Assert.AreEqual(400f / 64f, e.UnityIntensity, 0.01f, e.name + " intensity");
        }

        CollectionAssert.AreEquivalent(expectedNames, found, "All 4 Paagrio pit lights must be present");
    }

    [Test]
    public void ConfigureLightSetsPointLightAndActorLocalLight()
    {
        var entry = new OfficialWorldLightTable.Entry
        {
            map = "18_14",
            name = "Light80",
            tileX = 18,
            tileY = 14,
            location = new Vector3(-57327.289f, -113620.961f, -714.565f),
            brightness = 400f,
            hue = 15,
            saturation = 50,
            radius = 15f,
            lightType = 1,
            lightEffect = 0,
        };

        var go = new GameObject("test-paagrio-light");
        try
        {
            OfficialWorldLightPlayback.ConfigureLight(go, entry);
            Light light = go.GetComponent<Light>();
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Assert.AreEqual(entry.UnityRange, light.range, 0.001f);
            Assert.AreEqual(entry.UnityIntensity, light.intensity, 0.001f);

            L2ActorLocalLight actorLight = go.GetComponent<L2ActorLocalLight>();
            Assert.IsNotNull(actorLight);
            Assert.AreEqual(entry.UnityRange, actorLight.radius, 0.001f);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
