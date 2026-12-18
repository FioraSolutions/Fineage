using System;
using System.Collections.Generic;
using UnityEngine;

public enum PartRigClass
{
    SharedBodySkeleton = 0,
    IndependentAttachedSkeleton = 1,
}

public enum PartAttachmentTarget
{
    None = 0,
    Head = 1,
    Pelvis = 2,
    RightHand = 3,
    LeftHand = 4,
    ExplicitSocket = 5,
}

[Serializable]
public sealed class PartBoneRebaseEntry
{
    public string bone;
    public float[] pos;
    public float[] rot;

    public Vector3 Position =>
        pos != null && pos.Length >= 3 ? new Vector3(pos[0], pos[1], pos[2]) : Vector3.zero;

    public Quaternion Rotation =>
        rot != null && rot.Length >= 4 ? new Quaternion(rot[0], rot[1], rot[2], rot[3]) : Quaternion.identity;
}

[Serializable]
public sealed class PartRigEntry
{
    public string mesh;
    public string race;
    public string rigClass;
    public string attachmentTarget;
    public bool rootWeightedToHead;
    public string attachParentBone;
    public float[] attachPos;
    public float[] attachRot;
    public float[] origin;
    public int[] rotOrigin;
    public float[] meshScale;
    public PartBoneRebaseEntry[] rebases;

    public PartRigClass RigClass
    {
        get
        {
            if (string.Equals(rigClass, nameof(PartRigClass.IndependentAttachedSkeleton), StringComparison.OrdinalIgnoreCase))
                return PartRigClass.IndependentAttachedSkeleton;
            if (string.IsNullOrEmpty(rigClass)
                || string.Equals(rigClass, nameof(PartRigClass.SharedBodySkeleton), StringComparison.OrdinalIgnoreCase))
                return PartRigClass.SharedBodySkeleton;
            throw new InvalidOperationException(
                "[PartRigMetadata] invalid rigClass='" + rigClass + "' on mesh='" + mesh + "'");
        }
    }

    public PartAttachmentTarget AttachmentTarget
    {
        get
        {
            if (string.IsNullOrEmpty(attachmentTarget))
                return PartAttachmentTarget.None;
            if (Enum.TryParse(attachmentTarget, ignoreCase: true, out PartAttachmentTarget parsed))
                return parsed;
            throw new InvalidOperationException(
                "[PartRigMetadata] invalid attachmentTarget='" + attachmentTarget + "' on mesh='" + mesh + "'");
        }
    }

    public Vector3 AttachPosition =>
        attachPos != null && attachPos.Length >= 3
            ? new Vector3(attachPos[0], attachPos[1], attachPos[2])
            : Vector3.zero;

    public Quaternion AttachRotation =>
        attachRot != null && attachRot.Length >= 4
            ? new Quaternion(attachRot[0], attachRot[1], attachRot[2], attachRot[3])
            : Quaternion.identity;

    public void Validate()
    {
        if (string.IsNullOrEmpty(mesh))
            throw new InvalidOperationException("[PartRigMetadata] entry has empty mesh name");

        PartRigClass rc = RigClass;
        PartAttachmentTarget target = AttachmentTarget;

        if (rc == PartRigClass.IndependentAttachedSkeleton)
        {
            if (target == PartAttachmentTarget.None)
            {
                throw new InvalidOperationException(
                    "[PartRigMetadata] IndependentAttachedSkeleton mesh='" + mesh
                    + "' must specify a non-None attachmentTarget");
            }
            if (string.IsNullOrEmpty(attachParentBone))
            {
                throw new InvalidOperationException(
                    "[PartRigMetadata] IndependentAttachedSkeleton mesh='" + mesh
                    + "' must specify attachParentBone");
            }
            if (rootWeightedToHead)
            {
                throw new InvalidOperationException(
                    "[PartRigMetadata] IndependentAttachedSkeleton mesh='" + mesh
                    + "' cannot set rootWeightedToHead=true");
            }
        }
        else if (target != PartAttachmentTarget.None)
        {
            throw new InvalidOperationException(
                "[PartRigMetadata] SharedBodySkeleton mesh='" + mesh
                + "' must use attachmentTarget=None, got '" + target + "'");
        }
    }

    public bool TryGetBoneRebase(string boneName, out PartBoneRebaseEntry entry)
    {
        entry = null;
        if (rebases == null || rebases.Length == 0 || string.IsNullOrEmpty(boneName))
            return false;
        string target = NormalizeKey(boneName);
        for (int i = 0; i < rebases.Length; i++)
        {
            PartBoneRebaseEntry r = rebases[i];
            if (r != null && string.Equals(NormalizeKey(r.bone), target, StringComparison.Ordinal))
            {
                entry = r;
                return true;
            }
        }
        return false;
    }

    static string NormalizeKey(string s) => s.Replace(' ', '_').ToLowerInvariant();
}

/// <summary>
/// Import-time character part rig metadata generated from original Interlude .psk + .uc files
/// (<c>tools/interlude/export_part_rig_metadata.py</c>).
/// Fails loudly in production if the resource is missing or malformed.
/// </summary>
public static class PartRigMetadata
{
    public const string ResourcesPath = "Data/Animations/part_rig_metadata";
    public const int ExpectedSchemaVersion = 2;

    [Serializable]
    sealed class Payload
    {
        public int schemaVersion = 0;
        public PartRigEntry[] parts = null;
    }

    static Dictionary<string, PartRigEntry> _byMesh;
    static Dictionary<string, PartRigEntry> _override;

    public static void SetTestOverride(Dictionary<string, PartRigEntry> entries)
    {
        if (entries == null)
        {
            _override = null;
            return;
        }
        var copy = new Dictionary<string, PartRigEntry>(entries.Count, StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, PartRigEntry> kv in entries)
        {
            if (kv.Value != null)
                kv.Value.Validate();
            copy[kv.Key] = kv.Value;
        }
        _override = copy;
    }

    public static void ClearTestOverride() => _override = null;

    public static void ResetCache() => _byMesh = null;

    public static Dictionary<string, PartRigEntry> ParseJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("[PartRigMetadata] metadata JSON is empty");

        Payload payload = JsonUtility.FromJson<Payload>(json);
        if (payload == null)
            throw new InvalidOperationException("[PartRigMetadata] failed to deserialize metadata JSON");
        if (payload.schemaVersion != ExpectedSchemaVersion)
        {
            throw new InvalidOperationException(
                "[PartRigMetadata] unsupported schemaVersion=" + payload.schemaVersion
                + " (expected " + ExpectedSchemaVersion + ")");
        }
        if (payload.parts == null || payload.parts.Length == 0)
            throw new InvalidOperationException("[PartRigMetadata] metadata JSON contains no parts");

        var map = new Dictionary<string, PartRigEntry>(payload.parts.Length, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < payload.parts.Length; i++)
        {
            PartRigEntry entry = payload.parts[i];
            if (entry == null)
                throw new InvalidOperationException("[PartRigMetadata] null entry at index " + i);
            entry.Validate();
            if (map.ContainsKey(entry.mesh))
                throw new InvalidOperationException("[PartRigMetadata] duplicate mesh key '" + entry.mesh + "'");
            map[entry.mesh] = entry;
        }
        return map;
    }

    static Dictionary<string, PartRigEntry> Table
    {
        get
        {
            if (_override != null)
                return _override;
            if (_byMesh != null)
                return _byMesh;

            TextAsset asset = Resources.Load<TextAsset>(ResourcesPath);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "[PartRigMetadata] required resource missing at Resources/" + ResourcesPath
                    + ".json (regenerate with tools/interlude/export_part_rig_metadata.py)");
            }
            _byMesh = ParseJson(asset.text);
            return _byMesh;
        }
    }

    public static bool TryGetPart(string rendererOrMeshName, out PartRigEntry entry)
    {
        entry = null;
        if (string.IsNullOrEmpty(rendererOrMeshName))
            return false;

        string key = CanonicalPartKey(rendererOrMeshName);
        if (string.IsNullOrEmpty(key))
            return false;
        return Table.TryGetValue(key, out entry);
    }

    public static string CanonicalPartKey(string name)
    {
        if (string.IsNullOrEmpty(name))
            return string.Empty;
        string s = name.Trim();
        if (s.EndsWith("(Clone)", StringComparison.Ordinal))
            s = s.Substring(0, s.Length - "(Clone)".Length);
        if (s.EndsWith(".mo", StringComparison.OrdinalIgnoreCase)
            || s.EndsWith(".ao", StringComparison.OrdinalIgnoreCase))
            s = s.Substring(0, s.Length - 3);
        return s;
    }
}
