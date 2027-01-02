using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3032: Dark Elven Village is underground; Interlude sun lighting does not cast Unity cascade
/// shadows from the global directional light onto terrain and floors.
/// </summary>
public sealed class DarkElfDirectionalLight3032EditModeTests
{
    const string DirectionalLightPrefab = "Assets/Resources/Prefab/Game/Directional Light.prefab";

    [Test]
    public void World_sun_directional_light_prefab_does_not_cast_shadows()
    {
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(DirectionalLightPrefab);
        Assert.IsNotNull(root, DirectionalLightPrefab);
        var light = root.GetComponent<Light>();
        Assert.IsNotNull(light);
        Assert.AreEqual(LightType.Directional, light.type);
        Assert.AreEqual(LightShadows.None, light.shadows);
    }

    [Test]
    public void L2WorldSunLight_policy_clears_directional_shadows()
    {
        var go = new GameObject("test_dir");
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.Soft;
        try
        {
            L2WorldSunLight.ApplyInterludePolicy(light);
            Assert.AreEqual(LightShadows.None, light.shadows);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}