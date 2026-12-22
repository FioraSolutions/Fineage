using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class OfficialWorldLightEditModeTests
{
    static OfficialWorldLightTable LoadOfficialTable()
    {
        string path = Path.Combine(Application.streamingAssetsPath, OfficialWorldLightTable.RelativePath);
        byte[] bytes = File.ReadAllBytes(path);
        var table = new OfficialWorldLightTable();
        table.LoadFrom(bytes, path);
        return table;
    }

    [Test]
    public void PaagrioTemplePitLightsArePresentWithWarmOrangeColorAndRadius()
    {
        OfficialWorldLightTable table = LoadOfficialTable();
        Assert.IsTrue(table.HasAnyLights, "official-world-lights.json.gz should contain lights");

        IReadOnlyList<OfficialWorldLightTable.Entry> tileLights = table.ForMapInstance("18_14");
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
            Assert.AreEqual(400f / L2WorldUnits.UuPerMeter, e.WorldRangeMeters, 0.05f, e.name + " UE2 world range");
            Assert.AreEqual(400f / L2WorldUnits.UuPerMeter, e.UnityRange, 0.05f, e.name + " URP range");
            Assert.AreEqual(400f / 255f, e.UnityIntensity, 0.01f, e.name + " UE2 LightPlane intensity");
        }

        CollectionAssert.AreEquivalent(expectedNames, found, "All 4 Paagrio pit lights must be present");
    }

    [Test]
    public void VillageFillLightsUsePhysicallyBoundedUrpRangeAndExcludeDeletedActors()
    {
        OfficialWorldLightTable table = LoadOfficialTable();

        // Orc Village (18_14): Light81 has UE2 radius=120 (~57.6 m) and brightness=100.
        // Its URP inverse-square effective range must be bounded well below 57.6 m so village
        // plazas do not stack 10-15 overlapping PointLight spheres past URP light limits.
        IReadOnlyList<OfficialWorldLightTable.Entry> orcLights = table.ForMapInstance("18_14");
        OfficialWorldLightTable.Entry light81 = null;
        for (int i = 0; i < orcLights.Count; i++)
        {
            if (orcLights[i].name == "Light81")
            {
                light81 = orcLights[i];
                break;
            }
        }
        Assert.IsNotNull(light81, "18_14 Light81 should exist");
        Assert.Greater(light81.WorldRangeMeters, 50f, "UE2 WorldRangeMeters should reflect r=120");
        Assert.Less(light81.UnityRange, 10f, "URP range must be physically bounded for brightness=100");

        // Dark Elf Village (20_18): deleted UE2 Light actors (bDeleteMe/bPendingDelete) must be excluded.
        IReadOnlyList<OfficialWorldLightTable.Entry> deLights = table.ForMapInstance("20_18");
        var deletedNames = new HashSet<string> { "Light66", "Light65", "Light46" };
        OfficialWorldLightTable.Entry light77 = null;
        for (int i = 0; i < deLights.Count; i++)
        {
            Assert.IsFalse(deletedNames.Contains(deLights[i].name),
                "Deleted UE2 Light actor " + deLights[i].name + " must not be exported");
            if (deLights[i].name == "Light77")
                light77 = deLights[i];
        }
        Assert.IsNotNull(light77, "20_18 Light77 should exist");
        Assert.LessOrEqual(light77.UnityRange, 10.5f, "20_18 Light77 URP range should be bounded to ~10 m");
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
            Assert.AreEqual(1f, actorLight.constantAttenuation, 0.001f);
            Assert.AreEqual(0f, actorLight.linearAttenuation, 0.001f);
            Assert.AreEqual(0.5f, actorLight.actorColorScale, 0.001f);

            Color expectedPlane = L2StaticMeshVertexLight.LightPlane(entry.hue, entry.saturation, entry.brightness);
            Assert.AreEqual(expectedPlane.r * 0.5f, actorLight.ReadyColor.r, 0.002f);
            Assert.AreEqual(expectedPlane.g * 0.5f, actorLight.ReadyColor.g, 0.002f);
            Assert.AreEqual(expectedPlane.b * 0.5f, actorLight.ReadyColor.b, 0.002f);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
