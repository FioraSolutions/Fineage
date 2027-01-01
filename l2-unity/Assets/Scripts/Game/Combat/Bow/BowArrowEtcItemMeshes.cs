using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Resolves Interlude bow-arrow etcitem equip mesh/tex keys from etcitemgrp and loadable Resources prefabs.
/// </summary>
public static class BowArrowEtcItemMeshes
{
    const string PrefabResourcesRoot = "Data/Animations/LineageWeapons/";

    static readonly Dictionary<int, (string ModelKey, string TextureKey, string MeshStem)> Cache =
        new Dictionary<int, (string, string, string)>();

    public static bool TryGetEquipKeys(int itemId, out string modelKey, out string textureKey)
    {
        modelKey = null;
        textureKey = null;
        if (!TryGetRow(itemId, out string mk, out string tk, out _))
            return false;
        modelKey = mk;
        textureKey = tk;
        return !string.IsNullOrEmpty(modelKey);
    }

    public static bool TryResolvePrefab(int itemId, out GameObject prefab, out string modelKey)
    {
        prefab = null;
        modelKey = null;
        if (!TryGetRow(itemId, out string mk, out _, out string stem))
            return false;
        modelKey = mk;
        if (string.IsNullOrEmpty(stem))
            return false;
        prefab = Resources.Load<GameObject>(PrefabResourcesRoot + stem);
        return prefab != null;
    }

    public static string MeshStemFromModelKey(string modelKey)
    {
        if (string.IsNullOrEmpty(modelKey))
            return null;
        int dot = modelKey.IndexOf('.');
        return dot >= 0 ? modelKey.Substring(dot + 1) : modelKey;
    }

    static bool TryGetRow(int itemId, out string modelKey, out string textureKey, out string meshStem)
    {
        if (Cache.TryGetValue(itemId, out var cached))
        {
            modelKey = cached.ModelKey;
            textureKey = cached.TextureKey;
            meshStem = cached.MeshStem;
            return true;
        }

        modelKey = null;
        textureKey = null;
        meshStem = null;
        EtcItem etc = TablePacketServices.Items?.GetEtcItem(itemId);
        EtcItemgrp grp = etc?.EtcItemgrp;
        if (grp == null || string.IsNullOrEmpty(grp.Model))
            return false;

        modelKey = grp.Model;
        textureKey = grp.Texture;
        meshStem = MeshStemFromModelKey(modelKey);
        Cache[itemId] = (modelKey, textureKey, meshStem);
        return true;
    }

    /// <summary>For python guards: mesh stems for arrow ids in EtcItemgrp_interlude.txt.</summary>
    public static IEnumerable<string> RequiredMeshStemsFromStreamingTable()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/EtcItemgrp_interlude.txt");
        if (!File.Exists(path))
            yield break;

        var idSet = new HashSet<int>(InterludeBowArrowIds.All);
        var stems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("tag\t"))
                continue;
            string[] cells = raw.Split('\t');
            if (cells.Length <= InterludeEtcItemgrpColumns.EquipMesh)
                continue;
            if (!int.TryParse(cells[InterludeEtcItemgrpColumns.Id], out int id) || !idSet.Contains(id))
                continue;
            string model = cells[InterludeEtcItemgrpColumns.EquipMesh].Trim();
            if (string.IsNullOrEmpty(model))
                continue;
            string stem = MeshStemFromModelKey(model);
            if (!string.IsNullOrEmpty(stem))
                stems.Add(stem);
        }

        foreach (string stem in stems)
            yield return stem;
    }
}

/// <summary>Column indices for EtcItemgrp_interlude.txt (matches EtcItemgrpTable.Lookup).</summary>
public static class InterludeEtcItemgrpColumns
{
    public const int Id = 1;
    public const int EquipMesh = 24;
    public const int EquipTexture = 26;
}