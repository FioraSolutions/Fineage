using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public readonly struct L2Ue2StaticMeshCollisionSlot
{
    public string MaterialName { get; }
    public bool EnableCollision { get; }

    public L2Ue2StaticMeshCollisionSlot(string materialName, bool enableCollision)
    {
        MaterialName = materialName ?? string.Empty;
        EnableCollision = enableCollision;
    }
}

public sealed class L2Ue2StaticMeshCollisionEntry
{
    public string FullRef { get; }
    public string Package { get; }
    public string Mesh { get; }
    public bool UseSimpleBoxCollision { get; }
    public bool UseSimpleLineCollision { get; }
    public bool UseSimpleKarmaCollision { get; }
    public bool HasCollisionModel { get; }
    public IReadOnlyList<L2Ue2StaticMeshCollisionSlot> Slots { get; }

    public bool HasAnySimpleCollision =>
        UseSimpleBoxCollision || UseSimpleLineCollision || UseSimpleKarmaCollision;

    public L2Ue2StaticMeshCollisionEntry(
        string fullRef,
        string package,
        string mesh,
        bool useSimpleBoxCollision,
        bool useSimpleLineCollision,
        bool useSimpleKarmaCollision,
        IReadOnlyList<L2Ue2StaticMeshCollisionSlot> slots,
        bool hasCollisionModel = false)
    {
        FullRef = fullRef ?? string.Empty;
        Package = package ?? string.Empty;
        Mesh = mesh ?? string.Empty;
        UseSimpleBoxCollision = useSimpleBoxCollision;
        UseSimpleLineCollision = useSimpleLineCollision;
        UseSimpleKarmaCollision = useSimpleKarmaCollision;
        HasCollisionModel = hasCollisionModel;
        Slots = slots ?? Array.Empty<L2Ue2StaticMeshCollisionSlot>();
    }
}

public interface IL2Ue2StaticMeshCollisionIndex
{
    bool TryGet(string meshRef, out L2Ue2StaticMeshCollisionEntry entry);
}

/// <summary>
/// Generated index of UE2 StaticMesh collision metadata (UseSimple*Collision flags and per-slot
/// Materials[i].EnableCollision) exported from official Interlude .usx packages.
/// Missing rows are never defaulted silently.
/// </summary>
public sealed class L2Ue2StaticMeshCollisionIndex : IL2Ue2StaticMeshCollisionIndex
{
    public const string RelativeStreamingAssetsPath = "Data/Meta/StaticMeshes/ue2-staticmesh-collision-index.tsv";

    static L2Ue2StaticMeshCollisionIndex s_default;

    readonly Dictionary<string, L2Ue2StaticMeshCollisionEntry> _byFullRef;
    readonly Dictionary<string, L2Ue2StaticMeshCollisionEntry> _byPackageAndMesh;
    readonly HashSet<string> _ambiguousPackageAndMesh;

    public static L2Ue2StaticMeshCollisionIndex Default
    {
        get
        {
            if (s_default == null)
                s_default = LoadFromDefaultPath();
            return s_default;
        }
    }

    public int Count => _byFullRef.Count;

    public L2Ue2StaticMeshCollisionIndex(IEnumerable<L2Ue2StaticMeshCollisionEntry> entries)
    {
        _byFullRef = new Dictionary<string, L2Ue2StaticMeshCollisionEntry>(StringComparer.OrdinalIgnoreCase);
        _byPackageAndMesh = new Dictionary<string, L2Ue2StaticMeshCollisionEntry>(StringComparer.OrdinalIgnoreCase);
        _ambiguousPackageAndMesh = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (entries == null)
            return;

        foreach (L2Ue2StaticMeshCollisionEntry entry in entries)
        {
            if (entry == null || string.IsNullOrEmpty(entry.FullRef))
                continue;
            _byFullRef[entry.FullRef] = entry;

            string pkgMeshKey = entry.Package + "." + entry.Mesh;
            if (_ambiguousPackageAndMesh.Contains(pkgMeshKey))
                continue;
            if (_byPackageAndMesh.ContainsKey(pkgMeshKey))
            {
                _byPackageAndMesh.Remove(pkgMeshKey);
                _ambiguousPackageAndMesh.Add(pkgMeshKey);
            }
            else
            {
                _byPackageAndMesh[pkgMeshKey] = entry;
            }
        }
    }

    public bool TryGet(string meshRef, out L2Ue2StaticMeshCollisionEntry entry)
    {
        entry = null;
        if (string.IsNullOrWhiteSpace(meshRef))
            return false;

        string trimmed = meshRef.Trim();
        if (_byFullRef.TryGetValue(trimmed, out entry))
            return true;

        int firstDot = trimmed.IndexOf('.');
        int lastDot = trimmed.LastIndexOf('.');
        if (firstDot > 0 && lastDot > firstDot)
        {
            string pkgMeshKey = trimmed.Substring(0, firstDot) + "." + trimmed.Substring(lastDot + 1);
            if (!_ambiguousPackageAndMesh.Contains(pkgMeshKey)
                && _byPackageAndMesh.TryGetValue(pkgMeshKey, out entry))
            {
                return true;
            }
        }
        else if (firstDot > 0)
        {
            if (!_ambiguousPackageAndMesh.Contains(trimmed)
                && _byPackageAndMesh.TryGetValue(trimmed, out entry))
            {
                return true;
            }
        }

        return false;
    }

    public static L2Ue2StaticMeshCollisionIndex LoadFromDefaultPath()
    {
        string path = Path.Combine(Application.streamingAssetsPath, RelativeStreamingAssetsPath);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                "[StaticMeshCollider] missing UE2 StaticMesh collision index at '" + path + "'", path);
        }
        return LoadFromFile(path);
    }

    public static L2Ue2StaticMeshCollisionIndex LoadFromFile(string path)
    {
        var entries = new List<L2Ue2StaticMeshCollisionEntry>(8600);
        using (var reader = new StreamReader(path))
        {
            string header = reader.ReadLine();
            if (header == null)
                throw new InvalidDataException("[StaticMeshCollider] empty collision index: " + path);

            string[] headerCols = header.Split('	');
            bool hasCollisionModelCol = headerCols.Length >= 8
                && string.Equals(headerCols[6], "hasCollisionModel", StringComparison.OrdinalIgnoreCase);
            int expectedCols = hasCollisionModelCol ? 8 : 7;

            string line;
            int lineNo = 1;
            while ((line = reader.ReadLine()) != null)
            {
                lineNo++;
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string[] cols = line.Split('	');
                if (cols.Length < expectedCols)
                {
                    throw new InvalidDataException(
                        "[StaticMeshCollider] malformed collision index row at line " + lineNo + " in " + path);
                }

                bool ub = ParseBit(cols[3], path, lineNo, "useSimpleBox");
                bool ul = ParseBit(cols[4], path, lineNo, "useSimpleLine");
                bool uk = ParseBit(cols[5], path, lineNo, "useSimpleKarma");
                bool hasCm = hasCollisionModelCol && ParseBit(cols[6], path, lineNo, "hasCollisionModel");
                string slotsRaw = hasCollisionModelCol ? cols[7] : cols[6];
                var slots = ParseSlots(slotsRaw, path, lineNo);
                entries.Add(new L2Ue2StaticMeshCollisionEntry(cols[0], cols[1], cols[2], ub, ul, uk, slots, hasCm));
            }
        }
        return new L2Ue2StaticMeshCollisionIndex(entries);
    }

    static bool ParseBit(string token, string path, int lineNo, string field)
    {
        if (token == "0") return false;
        if (token == "1") return true;
        throw new InvalidDataException(
            "[StaticMeshCollider] invalid " + field + " value '" + token + "' at line " + lineNo + " in " + path);
    }

    static L2Ue2StaticMeshCollisionSlot[] ParseSlots(string raw, string path, int lineNo)
    {
        if (string.IsNullOrEmpty(raw))
            return Array.Empty<L2Ue2StaticMeshCollisionSlot>();
        string[] items = raw.Split(',');
        var slots = new L2Ue2StaticMeshCollisionSlot[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            string item = items[i];
            int sep = item.LastIndexOf(':');
            if (sep < 0 || sep == item.Length - 1)
            {
                throw new InvalidDataException(
                    "[StaticMeshCollider] invalid slot token '" + item + "' at line " + lineNo + " in " + path);
            }
            string matName = item.Substring(0, sep);
            bool ec = ParseBit(item.Substring(sep + 1), path, lineNo, "enableCollision");
            slots[i] = new L2Ue2StaticMeshCollisionSlot(matName, ec);
        }
        return slots;
    }
}
