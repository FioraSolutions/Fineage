using System;
using UnityEngine;

/// <summary>
/// Interlude lobby camera rig naming from <c>Cameras.prefab</c> (Lobby.unr export).
/// Face zoom applies only on gender body cameras (<see cref="MaleChildName"/> / <see cref="FemaleChildName"/>),
/// each with a direct <see cref="HeadCameraName"/> child. All other rig cameras (Login, CharSelect, race roots,
/// Fighter, Mystic) intentionally have no Head — <see cref="LoginCameraManager"/> leaves detail zoom unset until a gender view.
/// </summary>
public static class LobbyCameraHierarchy
{
    public const string RigRootName = "Cameras";
    public const string HeadCameraName = "Head";
    public const string FighterChildName = "Fighter";
    public const string MysticChildName = "Mystic";
    public const string MaleChildName = "Male";
    public const string FemaleChildName = "Female";

    public static string RaceObjectName(string raceDisplayName)
    {
        if (string.IsNullOrEmpty(raceDisplayName))
            throw new ArgumentException("[LobbyCameraHierarchy] race display name is required.");
        if (raceDisplayName == "Dark Elf")
            return "DarkElf";
        return raceDisplayName;
    }

    public static Camera RequireChildCamera(Transform parent, string childName, string contextPath)
    {
        if (parent == null)
            throw new ArgumentNullException(nameof(parent));

        Transform child = parent.Find(childName);
        if (child == null)
        {
            throw new InvalidOperationException(
                "[LobbyCameraHierarchy] child '" + childName + "' missing under '" + parent.name
                + "' path=" + contextPath);
        }

        Camera camera = child.GetComponent<Camera>();
        if (camera == null)
        {
            throw new InvalidOperationException(
                "[LobbyCameraHierarchy] child '" + childName + "' under '" + parent.name
                + "' has no Camera path=" + contextPath);
        }

        return camera;
    }
}