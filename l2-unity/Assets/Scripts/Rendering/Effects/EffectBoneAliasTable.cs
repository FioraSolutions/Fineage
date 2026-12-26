using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Per-mesh Interlude <c>e_bone</c> skeletal alias table exported losslessly from <c>.ukx</c> packages
/// (<c>StreamingAssets/Data/Meta/EffectBoneAlias.tsv</c>). Mirrors <c>USkeletalMeshInstance::GetAliasesTagBoneName</c>
/// and <c>GetAliasesTagCoords</c> (Interlude <c>Engine.dll</c> 0x106ae6a0).
/// </summary>
public readonly struct EffectBoneAliasEntry
{
    public readonly string MeshName;
    public readonly string BoneName;
    public readonly Vector3 UeOriginUu;

    public EffectBoneAliasEntry(string meshName, string boneName, Vector3 ueOriginUu)
    {
        MeshName = meshName;
        BoneName = boneName;
        UeOriginUu = ueOriginUu;
    }

    /// <summary>
    /// Converts UE2 <c>AttachCoords.Origin</c> (X, Y, Z in Unreal units, Z-up) to Unity metres (X, Z, Y) / 52.5.
    /// </summary>
    public Vector3 LocalOffsetUnityMeters =>
        new Vector3(UeOriginUu.x, UeOriginUu.z, UeOriginUu.y) * L2WorldUnits.UuToUnity;
}

public static class EffectBoneAliasTable
{
    public const string RelativeTsvPath = "Data/Meta/EffectBoneAlias.tsv";

    /// <summary>Every row in <see cref="RelativeTsvPath"/> is an Interlude UKX alias tag named <c>e_bone</c>.</summary>
    public const string MeshAliasTagEbone = "e_bone";

    static Dictionary<string, EffectBoneAliasEntry> _byMeshAndAlias;
    static Dictionary<string, EffectBoneAliasEntry> _override;

    public static void SetTestOverride(Dictionary<string, EffectBoneAliasEntry> entries)
    {
        if (entries == null)
        {
            _override = null;
            return;
        }
        var copy = new Dictionary<string, EffectBoneAliasEntry>(entries.Count, StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, EffectBoneAliasEntry> kv in entries)
            copy[ComposeKey(NormalizeMeshKey(kv.Key), MeshAliasTagEbone)] = kv.Value;
        _override = copy;
    }

    public static void ClearTestOverride() => _override = null;

    public static int Count
    {
        get
        {
            EnsureLoaded();
            return (_override ?? _byMeshAndAlias).Count;
        }
    }

    public static bool IsKnownAlias(string aliasTag)
    {
        if (string.IsNullOrWhiteSpace(aliasTag))
            return false;
        return string.Equals(aliasTag.Trim(), MeshAliasTagEbone, StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryGet(string meshName, out EffectBoneAliasEntry entry) =>
        TryGet(meshName, MeshAliasTagEbone, out entry);

    public static bool TryGet(string meshName, string aliasTag, out EffectBoneAliasEntry entry)
    {
        entry = default;
        if (string.IsNullOrWhiteSpace(meshName) || !IsKnownAlias(aliasTag))
            return false;

        EnsureLoaded();
        Dictionary<string, EffectBoneAliasEntry> map = _override ?? _byMeshAndAlias;
        string meshKey = NormalizeMeshKey(meshName);
        if (map.TryGetValue(ComposeKey(meshKey, aliasTag), out entry))
            return true;

        int spaceIdx = meshKey.IndexOf(' ');
        if (spaceIdx > 0 && map.TryGetValue(ComposeKey(meshKey.Substring(0, spaceIdx), aliasTag), out entry))
            return true;

        return false;
    }

    static string ComposeKey(string meshKey, string aliasTag) =>
        meshKey + "\0" + aliasTag.Trim();

    /// <summary>
    /// Normalizes UE2 bone names so <c>Bip01_head</c> and <c>Bip01 head</c> match identically.
    /// </summary>
    public static string NormalizeBoneName(string boneName)
    {
        if (string.IsNullOrWhiteSpace(boneName))
            return string.Empty;
        return boneName.Trim().Replace('_', ' ');
    }

    public static string NormalizeMeshKey(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;
        string s = raw.Trim();
        if (s.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            s = s.Substring(0, s.Length - "(Clone)".Length).Trim();
        if (s.EndsWith(" Instance", StringComparison.OrdinalIgnoreCase))
            s = s.Substring(0, s.Length - " Instance".Length).Trim();
        // Unity-imported Lineage monster meshes keep the source object suffix, e.g. "giant_leech_m00.mo".
        if (s.EndsWith(".mo", StringComparison.OrdinalIgnoreCase))
            s = s.Substring(0, s.Length - ".mo".Length).Trim();
        return s;
    }

    static void EnsureLoaded()
    {
        if (_byMeshAndAlias != null)
            return;

        _byMeshAndAlias = new Dictionary<string, EffectBoneAliasEntry>(512, StringComparer.OrdinalIgnoreCase);
        string fullPath = Path.Combine(Application.streamingAssetsPath, RelativeTsvPath);
        if (!File.Exists(fullPath))
        {
            Debug.LogWarning("[AVE] EffectBoneAlias table not found at '" + fullPath + "'; e_bone lookup will fall back to head bone.");
            return;
        }

        string[] lines = File.ReadAllLines(fullPath);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("mesh	", StringComparison.OrdinalIgnoreCase))
                continue;
            string[] cols = line.Split('	');
            if (cols.Length < 5)
                continue;

            string mesh = cols[0].Trim();
            string bone = cols[1].Trim();
            if (mesh.Length == 0 || bone.Length == 0)
                continue;

            float.TryParse(cols[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float ux);
            float.TryParse(cols[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float uy);
            float.TryParse(cols[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float uz);
            string meshKey = NormalizeMeshKey(mesh);
            _byMeshAndAlias[ComposeKey(meshKey, MeshAliasTagEbone)] =
                new EffectBoneAliasEntry(mesh, bone, new Vector3(ux, uy, uz));
        }
    }
}
