using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// NPC meshes whose Wait/death skinned bounds are structurally corrupted (bind pose inflated too).
/// Pick volumes fall back to the retail collision cylinder (#3054). Catalog measured 2025-12-30.
/// <see cref="Catalog"/> is sorted by <see cref="CatalogEntry.MeshKey"/> (ordinal, case-insensitive).
/// </summary>
public static class NpcPickVolumeDistortedRigs
{
    public readonly struct CatalogEntry
    {
        public readonly string MeshKey;
        public readonly string Reason;
        public readonly Vector3 MeasuredWaitSizeMeters;

        public CatalogEntry(string meshKey, string reason, Vector3 measuredWaitSizeMeters)
        {
            MeshKey = meshKey;
            Reason = reason;
            MeasuredWaitSizeMeters = measuredWaitSizeMeters;
        }
    }

    /// <summary>EditMode catalog: measured Wait AABB (m) before retail-cylinder fallback.</summary>
    public static readonly CatalogEntry[] Catalog =
    {
        new("LineageMonsters2.apostle_warrior_m00", "wait bounds ~91m (rig scale)", new Vector3(90.68f, 82.23f, 48.81f)),
        new("LineageMonsters2.baby_buffalo_m00", "wait bounds ~40m (rig scale)", new Vector3(29.95f, 39.72f, 38.41f)),
        new("LineageMonsters2.baby_ostrich_m00", "wait bounds ~35m (rig scale)", new Vector3(22.73f, 28.14f, 35.07f)),
        new("LineageMonsters2.baby_tiger_m00", "wait bounds ~41m (rig scale)", new Vector3(32.83f, 40.91f, 31.22f)),
        new("LineageMonsters2.bandersnatch_m00", "wait bounds ~66m (rig scale)", new Vector3(47.30f, 66.07f, 58.25f)),
        new("LineageMonsters2.brain_buster_m00", "wait bounds ~66m (rig scale)", new Vector3(51.17f, 59.81f, 66.21f)),
        new("LineageMonsters2.ifrit_m00", "wait bounds ~94m (rig scale)", new Vector3(68.83f, 78.07f, 93.65f)),
        new("LineageMonsters2.lilim_assassin_m00", "wait bounds ~112m (rig scale)", new Vector3(76.89f, 85.17f, 112.22f)),
        new("LineageMonsters2.lilim_knight_m00", "wait bounds ~142m (rig scale)", new Vector3(71.82f, 141.68f, 94.11f)),
        new("LineageMonsters2.lilim_wizard_m00", "wait bounds ~41m (rig scale)", new Vector3(29.45f, 41.19f, 34.27f)),
        new("LineageMonsters2.nephilim_lord_m00", "wait bounds ~148m (rig scale)", new Vector3(99.86f, 148.20f, 67.13f)),
        new("LineageMonsters2.nephilim_priest_m00", "wait bounds ~135m (rig scale)", new Vector3(135.46f, 114.94f, 50.75f)),
        new("LineageMonsters2.nephilim_slayer_m00", "wait bounds ~162m (rig scale)", new Vector3(162.74f, 121.81f, 68.10f)),
        new("LineageMonsters2.northern_goblin_m00", "wait bounds ~31m (rig scale)", new Vector3(19.40f, 31.01f, 22.27f)),
        new("LineageMonsters2.temple_guard_a_m00", "wait bounds ~103m (rig scale)", new Vector3(29.66f, 103.26f, 57.80f)),
        new("LineageMonsters2.temple_guard_b_m00", "wait bounds ~117m (rig scale)", new Vector3(29.00f, 116.68f, 62.96f)),
        new("LineageMonsters2.temple_savant_a_m00", "wait bounds ~92m (rig scale)", new Vector3(45.91f, 92.03f, 53.86f)),
        new("LineageMonsters2.tomb_guard_a_m00", "wait bounds ~67m (rig scale)", new Vector3(43.04f, 53.96f, 66.79f)),
        new("LineageMonsters2.tomb_guard_b_m00", "wait bounds ~81m (rig scale)", new Vector3(45.10f, 64.86f, 80.88f)),
        new("LineageMonsters2.tomb_savant_a_m00", "wait bounds ~65m (rig scale)", new Vector3(46.30f, 64.79f, 55.75f)),
        new("LineageMonsters2.vampire_soldier_m00", "wait bounds ~35m (rig scale)", new Vector3(18.90f, 35.04f, 18.34f)),
    };

    static readonly HashSet<string> DistortedMeshKeys = BuildMeshKeySet();
    static readonly Dictionary<string, CatalogEntry> EntryByMesh = BuildEntryMap();
    static readonly HashSet<string> LoggedMeshKeys = new HashSet<string>(StringComparer.Ordinal);

    public static void ResetLoggedMeshKeys() => LoggedMeshKeys.Clear();

    public static bool IsKnownDistortedMesh(string meshKey) =>
        !string.IsNullOrEmpty(meshKey) && DistortedMeshKeys.Contains(meshKey);

    /// <summary>When true, discard the measured Wait/death body box and use retail pick cylinder.</summary>
    public static bool ShouldDiscardMeasuredBodyBounds(
        string meshKey,
        Bounds measuredRootLocal,
        float collisionRadiusMeters,
        float collisionHalfHeightMeters,
        int npcId)
    {
        if (IsKnownDistortedMesh(meshKey))
        {
            if (LoggedMeshKeys.Add(meshKey)
                && EntryByMesh.TryGetValue(meshKey, out CatalogEntry entry))
            {
                float diameter = collisionRadiusMeters * 2f;
                float fullHeight = collisionHalfHeightMeters * 2f;
                Debug.LogError(
                    "[NpcPickVolume] distorted rig mesh="
                    + meshKey
                    + " npc id="
                    + npcId
                    + " reason="
                    + entry.Reason
                    + " measured_wait_local="
                    + FormatSize(measuredRootLocal.size)
                    + " catalog_wait_local="
                    + FormatSize(entry.MeasuredWaitSizeMeters)
                    + " expected_retail_cylinder_local="
                    + FormatSize(new Vector3(diameter, fullHeight, diameter)));
            }

            return true;
        }

        if (!NpcSkinnedBoundsPolicy.ExceedsRetailPickPlausibility(
                measuredRootLocal.size,
                collisionRadiusMeters,
                collisionHalfHeightMeters))
            return false;

        string logKey = string.IsNullOrEmpty(meshKey) ? "npc:" + npcId.ToString(CultureInfo.InvariantCulture) : meshKey;
        if (LoggedMeshKeys.Add(logKey))
        {
            Debug.LogError(
                "[NpcPickVolume] implausible measured pick bounds mesh="
                + (string.IsNullOrEmpty(meshKey) ? "(null)" : meshKey)
                + " npc id="
                + npcId
                + " measured_local="
                + FormatSize(measuredRootLocal.size)
                + " collision_radius="
                + collisionRadiusMeters.ToString("F2", CultureInfo.InvariantCulture)
                + "m collision_half_height="
                + collisionHalfHeightMeters.ToString("F2", CultureInfo.InvariantCulture)
                + "m");
        }

        return true;
    }

    static HashSet<string> BuildMeshKeySet()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Catalog.Length; i++)
            set.Add(Catalog[i].MeshKey);
        return set;
    }

    static Dictionary<string, CatalogEntry> BuildEntryMap()
    {
        var map = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Catalog.Length; i++)
            map[Catalog[i].MeshKey] = Catalog[i];
        return map;
    }

    static string FormatSize(Vector3 size) =>
        size.x.ToString("F2", CultureInfo.InvariantCulture) + "×"
        + size.y.ToString("F2", CultureInfo.InvariantCulture) + "×"
        + size.z.ToString("F2", CultureInfo.InvariantCulture) + "m";
}