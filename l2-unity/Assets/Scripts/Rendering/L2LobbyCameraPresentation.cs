using UnityEngine;

/// <summary>
/// Applies LobbyCameras.json to account-lobby rigs on SwitchCamera (#2793).
/// </summary>
public static class L2LobbyCameraPresentation
{
    static L2LobbyCamerasFile _file;

    public static bool TryLoad(out L2LobbyCamerasFile file)
    {
        if (_file != null)
        {
            file = _file;
            return true;
        }

        TextAsset json = Resources.Load<TextAsset>(L2LobbyCameraPose.ResourcePath);
        if (json == null)
        {
            Debug.LogError(
                "[LobbyCameras] missing Resources/"
                + L2LobbyCameraPose.ResourcePath
                + ".json (tools/interlude-extract/build_lobby_cameras.py)");
            file = null;
            return false;
        }

        file = L2LobbyCameraPose.Parse(json.text);
        if (file != null)
            _file = file;
        return file != null;
    }

    /// <summary>
    /// Applies dump-driven FOV, far clip, ZoneInfo fog, and optional world pose.
    /// </summary>
    public static void Apply(Camera cam, string switchKey, bool applyWorldPose)
    {
        if (cam == null)
        {
            Debug.LogError("[LobbyCameras] no camera for switch key '" + switchKey + "'");
            return;
        }

        if (!TryLoad(out L2LobbyCamerasFile file))
            return;

        if (!L2LobbyCameraPose.TryFindEntry(file, switchKey, out L2LobbyCameraEntry entry))
        {
            Debug.LogError(
                "[LobbyCameras] LobbyCameras.json has no entry for switch key '"
                + switchKey
                + "'");
            return;
        }

        if (entry.location == null || entry.rotationUu == null || entry.fog == null)
        {
            Debug.LogError(
                "[LobbyCameras] entry '"
                + switchKey
                + "' is missing location, rotation, or fog (actor "
                + entry.cameraActor
                + ")");
            return;
        }

        if (string.IsNullOrEmpty(entry.zoneActor))
        {
            Debug.LogError(
                "[LobbyCameras] entry '"
                + switchKey
                + "' is missing zoneActor from the Lobby dump");
        }

        if (applyWorldPose)
        {
            L2Ue2ActorXform.Pose pose = L2LobbyCameraPose.CameraPose(entry);
            cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        float aspect = cam.aspect;
        if (aspect <= 0.01f)
        {
            Debug.LogError(
                "[LobbyCameras] camera aspect "
                + aspect
                + " is not positive; vertical FOV uses 16:9");
            aspect = 16f / 9f;
        }

        cam.fieldOfView = L2LobbyCameraPose.VerticalFov(file, aspect);
        float fogEnd = L2LobbyCameraPose.FogEndMeters(entry);
        if (cam.farClipPlane < fogEnd)
            cam.farClipPlane = fogEnd;

        ApplyZoneFog(entry);
    }

    public static bool TryResolveSwitchKey(Camera cam, out string switchKey, out bool applyWorldPose)
    {
        switchKey = null;
        applyWorldPose = false;
        if (cam == null)
            return false;

        switchKey = NormalizeKey(cam.gameObject.name);
        if (IsAccountRootKey(switchKey))
        {
            applyWorldPose = true;
            return true;
        }

        Transform t = cam.transform.parent;
        while (t != null)
        {
            string key = NormalizeKey(t.name);
            if (key == "CharSelect" && cam.gameObject.name == "CharSelect")
            {
                switchKey = "CharSelect";
                applyWorldPose = true;
                return true;
            }

            if (IsRaceRootKey(key))
            {
                switchKey = key;
                applyWorldPose = false;
                return true;
            }

            if (t.name == "Cameras")
                break;
            t = t.parent;
        }

        return false;
    }

    static bool IsAccountRootKey(string key) => key == "CharSelect" || IsRaceRootKey(key);

    static bool IsRaceRootKey(string key) =>
        key is "Human" or "Elf" or "DarkElf" or "Orc" or "Dwarf";

    public static string NormalizeSwitchKey(string cameraKey)
    {
        if (string.IsNullOrEmpty(cameraKey))
            return cameraKey;
        return NormalizeKey(cameraKey);
    }

    static string NormalizeKey(string name)
    {
        if (name == "Dark Elf")
            return "DarkElf";
        return name;
    }

    static void ApplyZoneFog(L2LobbyCameraEntry entry)
    {
        Color fog = L2LobbyCameraPose.FogColor(entry);
        float startM = L2LobbyCameraPose.FogStartMeters(entry);
        float endM = L2LobbyCameraPose.FogEndMeters(entry);
        float range = endM - startM;
        if (range <= 1e-4f)
        {
            Debug.LogError(
                "[LobbyCameras] fog range is not positive for '"
                + entry.switchKey
                + "' (start="
                + startM
                + " end="
                + endM
                + ")");
            return;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fog;
        RenderSettings.fogStartDistance = startM;
        RenderSettings.fogEndDistance = endM;

        L2EnvWorldLut.PushDistanceFogOverride(fog, endM, 1f / range, true);
    }
}