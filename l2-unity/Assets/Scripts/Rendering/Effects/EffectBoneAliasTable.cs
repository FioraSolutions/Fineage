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

    static Dictionary<string, EffectBoneAliasEntry> _byMesh;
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
            copy[NormalizeMeshKey(kv.Key)] = kv.Value;
        _override = copy;
    }

    public static void ClearTestOverride() => _override = null;

    public static int Count
    {
        get
        {
            EnsureLoaded();
            return (_override ?? _byMesh).Count;
        }
    }

    public static bool TryGet(string meshName, out EffectBoneAliasEntry entry)
    {
        entry = default;
        if (string.IsNullOrWhiteSpace(meshName))
            return false;

        EnsureLoaded();
        Dictionary<string, EffectBoneAliasEntry> map = _override ?? _byMesh;
        string key = NormalizeMeshKey(meshName);
        if (map.TryGetValue(key, out entry))
            return true;

        // Strip trailing "_f" / "_m00" variants or instance suffixes if needed.
        int spaceIdx = key.IndexOf(' ');
        if (spaceIdx > 0 && map.TryGetValue(key.Substring(0, spaceIdx), out entry))
            return true;

        return false;
    }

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
        if (_byMesh != null)
            return;

        _byMesh = new Dictionary<string, EffectBoneAliasEntry>(512, StringComparer.OrdinalIgnoreCase);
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
            _byMesh[NormalizeMeshKey(mesh)] = new EffectBoneAliasEntry(mesh, bone, new Vector3(ux, uy, uz));
        }
    }
}
