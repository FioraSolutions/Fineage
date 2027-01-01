using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2793: LobbyCameras.json drives account-lobby FOV, fog, and poses on SwitchCamera.</summary>
public sealed class LobbyCameras2793EditModeTests
{
    const string JsonPath =
        "Assets/Resources/Data/Maps/l2_lobby/Meta/LobbyCameras.json";

    [Test]
    public void LobbyCameras_json_loads_and_char_select_uses_zone_info2_fog()
    {
        string assets = Application.dataPath;
        string json = File.ReadAllText(Path.Combine(assets, "Resources/Data/Maps/l2_lobby/Meta/LobbyCameras.json"));
        L2LobbyCamerasFile file = L2LobbyCameraPose.Parse(json);
        Assert.IsNotNull(file);
        Assert.AreEqual(50f, file.horizontalFov, 0.001f);
        Assert.IsTrue(L2LobbyCameraPose.TryFindEntry(file, "CharSelect", out L2LobbyCameraEntry hall));
        Assert.AreEqual("InterpolationPoint0", hall.cameraActor);
        Assert.AreEqual("ZoneInfo2", hall.zoneActor);
        Assert.AreEqual(4000f, hall.fog.endUu, 0.01f);

        Assert.IsTrue(L2LobbyCameraPose.TryFindEntry(file, "Human", out L2LobbyCameraEntry human));
        Assert.AreEqual("ZoneInfo0", human.zoneActor);
        Assert.AreEqual(10000f, human.fog.endUu, 0.01f);
    }

    [Test]
    public void Horizontal_fov_50_converts_to_vertical_at_sixteen_by_nine()
    {
        string json = File.ReadAllText(Path.GetFullPath(JsonPath));
        L2LobbyCamerasFile file = L2LobbyCameraPose.Parse(json);
        float vertical = L2LobbyCameraPose.VerticalFov(file, 16f / 9f);
        Assert.AreEqual(29.395f, vertical, 0.02f);
    }

    [Test]
    public void Apply_sets_fov_and_fog_without_silent_fallback_on_missing_entry()
    {
        var rig = new GameObject("Human");
        var cam = rig.AddComponent<Camera>();
        try
        {
            L2LobbyCameraPresentation.Apply(cam, "Human", applyWorldPose: true);
            string json = File.ReadAllText(Path.GetFullPath(JsonPath));
            L2LobbyCamerasFile file = L2LobbyCameraPose.Parse(json);
            Assert.IsTrue(L2LobbyCameraPose.TryFindEntry(file, "Human", out L2LobbyCameraEntry entry));
            Assert.AreEqual(L2LobbyCameraPose.VerticalFov(file, 16f / 9f), cam.fieldOfView, 0.02f);
            Assert.GreaterOrEqual(cam.farClipPlane, L2LobbyCameraPose.FogEndMeters(entry));
            Assert.AreEqual(L2LobbyCameraPose.FogColor(entry), RenderSettings.fogColor);
            Assert.IsTrue(RenderSettings.fog);

            LogAssert.Expect(LogType.Error, "[LobbyCameras] LobbyCameras.json has no entry for switch key 'NotARealKey'");
            L2LobbyCameraPresentation.Apply(cam, "NotARealKey", applyWorldPose: false);
        }
        finally
        {
            Object.DestroyImmediate(rig);
            L2EnvWorldLut.ClearDistanceFogOverride();
        }
    }

    [Test]
    public void Resolve_switch_key_for_nested_class_camera_uses_race_entry_without_world_pose()
    {
        var cameras = new GameObject("Cameras");
        var human = new GameObject("Human");
        human.transform.SetParent(cameras.transform, false);
        var fighter = new GameObject("Fighter");
        fighter.transform.SetParent(human.transform, false);
        var male = new GameObject("Male");
        male.transform.SetParent(fighter.transform, false);
        male.AddComponent<Camera>();
        try
        {
            Camera cam = male.GetComponent<Camera>();
            Assert.IsTrue(
                L2LobbyCameraPresentation.TryResolveSwitchKey(cam, out string key, out bool applyWorldPose));
            Assert.AreEqual("Human", key);
            Assert.IsFalse(applyWorldPose);
        }
        finally
        {
            Object.DestroyImmediate(cameras);
        }
    }
}