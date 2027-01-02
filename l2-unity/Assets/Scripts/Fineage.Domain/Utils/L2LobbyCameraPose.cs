using System;
using UnityEngine;

/// <summary>
/// Account-lobby camera numbers from Lobby.unr via LobbyCameras.json.
/// Written by tools/interlude-extract/build_lobby_cameras.py.
/// </summary>
[Serializable]
public sealed class L2LobbyCameraFog
{
    public int r, g, b;
    public float startUu, endUu;
}

[Serializable]
public sealed class L2LobbyCameraVec
{
    public float x, y, z;
}

[Serializable]
public sealed class L2LobbyCameraRot
{
    public float pitch, yaw, roll;
}

[Serializable]
public sealed class L2LobbyCameraEntry
{
    public string switchKey;
    public string cameraActor;
    public string cameraReason;
    public string zoneActor;
    public L2LobbyCameraVec location;
    public L2LobbyCameraRot rotationUu;
    public L2LobbyCameraFog fog;
}

[Serializable]
public sealed class L2LobbyCamerasFile
{
    public float horizontalFov;
    public string fovSource;
    public L2LobbyCameraEntry[] cameras;
}

public static class L2LobbyCameraPose
{
    public const string ResourcePath = "Data/Maps/l2_lobby/Meta/LobbyCameras";

    public static L2LobbyCamerasFile Parse(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            Debug.LogError("[LobbyCameras] LobbyCameras.json is empty");
            return null;
        }

        L2LobbyCamerasFile file = JsonUtility.FromJson<L2LobbyCamerasFile>(json);
        if (file == null || file.cameras == null || file.cameras.Length == 0)
        {
            Debug.LogError("[LobbyCameras] LobbyCameras.json is missing cameras");
            return null;
        }

        if (file.horizontalFov <= 0f)
        {
            Debug.LogError("[LobbyCameras] horizontalFov " + file.horizontalFov + " is not a FOV");
            return null;
        }

        return file;
    }

    public static bool TryFindEntry(L2LobbyCamerasFile file, string switchKey, out L2LobbyCameraEntry entry)
    {
        entry = null;
        if (file?.cameras == null || string.IsNullOrEmpty(switchKey))
            return false;

        for (int i = 0; i < file.cameras.Length; i++)
        {
            L2LobbyCameraEntry candidate = file.cameras[i];
            if (candidate != null && candidate.switchKey == switchKey)
            {
                entry = candidate;
                return true;
            }
        }

        return false;
    }

    public static L2Ue2ActorXform.Pose CameraPose(L2LobbyCameraEntry entry)
    {
        if (entry?.location == null || entry.rotationUu == null)
        {
            Debug.LogError("[LobbyCameras] entry " + (entry?.switchKey ?? "?") + " is missing location or rotation");
            return default;
        }

        return L2Ue2ActorXform.Evaluate(
            new Vector3(entry.location.x, entry.location.y, entry.location.z),
            new Vector3(entry.rotationUu.pitch, entry.rotationUu.yaw, entry.rotationUu.roll),
            Vector3.zero,
            1f,
            Vector3.one,
            false,
            0f,
            Quaternion.identity,
            Vector3.one,
            entry.cameraActor ?? entry.switchKey);
    }

    public static float VerticalFov(L2LobbyCamerasFile file, float aspect)
    {
        return L2Ue2ActorXform.VerticalFovDegrees(file.horizontalFov, aspect);
    }

    public static float FogStartMeters(L2LobbyCameraEntry entry)
    {
        return entry.fog.startUu * VectorUtils.L2UuToUnity;
    }

    public static float FogEndMeters(L2LobbyCameraEntry entry)
    {
        return entry.fog.endUu * VectorUtils.L2UuToUnity;
    }

    public static Color FogColor(L2LobbyCameraEntry entry)
    {
        if (entry?.fog == null)
        {
            Debug.LogError("[LobbyCameras] entry " + (entry?.switchKey ?? "?") + " is missing fog");
            return Color.magenta;
        }

        return new Color(entry.fog.r / 255f, entry.fog.g / 255f, entry.fog.b / 255f, 1f);
    }
}