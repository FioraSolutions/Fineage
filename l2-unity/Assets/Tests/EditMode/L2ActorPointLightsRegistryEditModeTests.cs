using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class L2ActorPointLightsRegistryEditModeTests
{
    [Test]
    public void Local_light_registry_round_trip()
    {
        GameObject go = new GameObject("test-light");
        L2ActorLocalLight light = go.AddComponent<L2ActorLocalLight>();

        L2ActorPointLights.RegisterLocalLight(light);
        L2ActorPointLights.UnregisterLocalLight(light);

        Object.DestroyImmediate(go);
    }

    [Test]
    public void Global_origin_follows_player_transform_not_camera()
    {
        GameObject playerGo = new GameObject("test-player");
        GameObject camGo = new GameObject("test-cam");
        GameObject nearPlayerLightGo = new GameObject("light-near-player");
        GameObject nearCamLightGo = new GameObject("light-near-cam");
        try
        {
            playerGo.transform.position = new Vector3(100f, 0f, 100f);
            camGo.transform.position = new Vector3(200f, 0f, 200f);
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();

            nearPlayerLightGo.transform.position = new Vector3(101f, 0f, 100f);
            Light l1 = nearPlayerLightGo.AddComponent<Light>();
            l1.type = LightType.Point;
            l1.color = Color.red;
            l1.intensity = 1f;
            L2ActorLocalLight al1 = nearPlayerLightGo.AddComponent<L2ActorLocalLight>();
            al1.radius = 10f;

            nearCamLightGo.transform.position = new Vector3(201f, 0f, 200f);
            Light l2 = nearCamLightGo.AddComponent<Light>();
            l2.type = LightType.Point;
            l2.color = Color.blue;
            l2.intensity = 1f;
            L2ActorLocalLight al2 = nearCamLightGo.AddComponent<L2ActorLocalLight>();
            al2.radius = 10f;

            L2ActorPointLights.RegisterLocalLight(al1);
            L2ActorPointLights.RegisterLocalLight(al2);
            L2ActorPointLights.SetGlobalOriginTransform(playerGo.transform);
            L2ActorPointLights.Push();

            Vector4[] globalPos = Shader.GetGlobalVectorArray("_L2ActorPointPos");
            Assert.IsNotNull(globalPos);
            Assert.AreEqual(101f, globalPos[0].x, 0.01f,
                "Global fallback actor point light must follow player transform, not Camera.main");
        }
        finally
        {
            L2ActorPointLights.SetGlobalOriginTransform(null);
            L2ActorPointLights.UnregisterLocalLight(nearPlayerLightGo.GetComponent<L2ActorLocalLight>());
            L2ActorPointLights.UnregisterLocalLight(nearCamLightGo.GetComponent<L2ActorLocalLight>());
            Object.DestroyImmediate(nearPlayerLightGo);
            Object.DestroyImmediate(nearCamLightGo);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(playerGo);
        }
    }

    [Test]
    public void Actor_registration_includes_mesh_renderers_and_refreshes_on_re_register()
    {
        Shader actorShader = Shader.Find("L2/World/ActorModulate2X");
        Assert.IsNotNull(actorShader, "L2/World/ActorModulate2X shader must exist");

        GameObject rootGo = new GameObject("test-actor");
        GameObject lightGo = new GameObject("test-actor-light");
        Material mat = new Material(actorShader);
        try
        {
            rootGo.transform.position = new Vector3(50f, 0f, 50f);
            rootGo.AddComponent<Animator>();

            GameObject bodyGo = new GameObject("body");
            bodyGo.transform.SetParent(rootGo.transform, false);
            SkinnedMeshRenderer smr = bodyGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMaterial = mat;

            lightGo.transform.position = new Vector3(51f, 0f, 50f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Color.yellow;
            l.intensity = 1f;
            L2ActorLocalLight al = lightGo.AddComponent<L2ActorLocalLight>();
            al.radius = 10f;

            L2ActorPointLights.RegisterLocalLight(al);
            L2ActorPointLights.TryRegisterActorRoot(rootGo.transform);
            L2ActorPointLights.Push();

            // Simulate equipping a weapon MeshRenderer after initial spawn registration.
            GameObject weaponGo = new GameObject("weapon");
            weaponGo.transform.SetParent(rootGo.transform, false);
            MeshRenderer mr = weaponGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            L2ActorPointLights.TryRegisterActorRoot(rootGo.transform);
            L2ActorPointLights.Push();

            var block = new MaterialPropertyBlock();
            mr.GetPropertyBlock(block);
            Vector4[] pos = block.GetVectorArray("_L2ActorPointPos");
            Assert.IsNotNull(pos, "Newly equipped MeshRenderer must receive per-actor point light block");
            Assert.AreEqual(51f, pos[0].x, 0.01f);
        }
        finally
        {
            L2ActorPointLights.UnregisterActorRoot(rootGo.transform);
            L2ActorPointLights.UnregisterLocalLight(lightGo.GetComponent<L2ActorLocalLight>());
            Object.DestroyImmediate(mat);
            Object.DestroyImmediate(lightGo);
            Object.DestroyImmediate(rootGo);
        }
    }

    [Test]
    public void Ue2Chain_shader_clamps_surface_rgb_before_fog_and_uses_zwrite_property()
    {
        string shaderPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/World/L2Ue2Chain.shader");
        Assert.IsTrue(File.Exists(shaderPath), "L2Ue2Chain.shader not found at " + shaderPath);

        string source = File.ReadAllText(shaderPath);
        Assert.IsTrue(source.Contains("L2_LinearFog(saturate(rgb),"),
            "L2Ue2Chain.shader must clamp D3D9 UNORM surface RGB with saturate() before fog to prevent HDR lantern blowout");
        Assert.IsFalse(source.Contains("ZWrite On"),
            "L2Ue2Chain.shader depth passes must use ZWrite [_ZWrite], not hardcoded ZWrite On");
    }
}
