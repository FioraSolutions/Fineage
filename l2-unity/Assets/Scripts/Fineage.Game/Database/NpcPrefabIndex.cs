using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Build-time index mapping npcgrp <c>Package.Mesh</c> to exact <see cref="Resources"/> paths.
/// Loaded from string JSON only — never references prefab assets.
/// </summary>
public static class NpcPrefabIndex
{
    public const string RelativePath = "Data/Meta/NpcPrefabIndex.json";

    public static Func<string> TextOverride;

    static readonly Dictionary<string, string> Entries =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static bool _loaded;

    public static void ClearForTests()
    {
        Entries.Clear();
        _loaded = false;
        TextOverride = null;
    }

    public static void LoadFromJson(string json, string pathForErrors)
    {
        Entries.Clear();
        _loaded = true;
        if (string.IsNullOrEmpty(json))
        {
            Debug.LogError("[NpcPrefabIndex] missing table path=\"" + pathForErrors + "\"");
            return;
        }

        NpcPrefabIndexDto dto = JsonUtility.FromJson<NpcPrefabIndexDto>(json);
        if (dto?.entries == null)
        {
            Debug.LogError("[NpcPrefabIndex] parse failed path=\"" + pathForErrors + "\"");
            return;
        }

        for (int i = 0; i < dto.entries.Length; i++)
        {
            NpcPrefabIndexEntry row = dto.entries[i];
            if (string.IsNullOrEmpty(row.mesh) || string.IsNullOrEmpty(row.path))
                continue;
            Entries[row.mesh] = row.path;
        }
    }

    /// <summary>Returns true when the mesh maps to a concrete prefab path.</summary>
    public static bool TryGetResourcesPath(string mesh, out string resourcesPath)
    {
        resourcesPath = null;
        if (string.IsNullOrEmpty(mesh))
            return false;
        EnsureLoaded();
        return Entries.TryGetValue(mesh, out resourcesPath);
    }

    public static IEnumerable<KeyValuePair<string, string>> AllEntries
    {
        get
        {
            EnsureLoaded();
            return Entries;
        }
    }

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        string text = TextOverride != null ? TextOverride() : (File.Exists(path) ? File.ReadAllText(path) : null);
        LoadFromJson(text, path);
    }

    [Serializable]
    sealed class NpcPrefabIndexDto
    {
        public NpcPrefabIndexEntry[] entries;
    }

    [Serializable]
    public sealed class NpcPrefabIndexEntry
    {
        public string mesh;
        public string path;
    }
}