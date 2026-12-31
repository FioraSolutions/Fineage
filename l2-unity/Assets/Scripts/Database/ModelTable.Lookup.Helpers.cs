using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ModelTable : AbstractCache
{
    private void AddArmorMaterials(Armorgrp grp, int raceIndex, L2Armor l2Armor, ref int materialCount)
    {
        string texture = grp.FirstTexture[raceIndex];
        bool noTexture = ArmorMaterialSlots.IsEmpty(texture);
        if (!noTexture && l2Armor.materials.ContainsKey(texture))
            return;

        List<string> extraModels = grp.AllModels != null && raceIndex >= 0 && raceIndex < grp.AllModels.Count
            ? grp.AllModels[raceIndex]
            : null;
        if (NeedsExtraArmorModels(l2Armor, extraModels, grp.BodyPart))
        {
            l2Armor.allModels = LoadAllArmorModels(extraModels);
            // Debug.Log("Reloading all models for " + l2Armor.baseModel.name + ", loading " + l2Armor.allModels.Length + " models");
        }

        // Every slot resolves on its own (ArmorMaterialSlots): a full body is several meshes with
        // one texture name each, and a slot with no material must not stop the others. A named
        // slot that does not resolve is reported with the item and the slot, never silently dropped.
        // The Interlude armorgrp leaves the texture columns of some race slots empty while the
        // mesh column names a model (quest items 990-1000, gloves slot). That is original data,
        // not a missing asset: the piece keeps the materials the mesh prefab ships with, and
        // nothing is cached under a key, because Dictionary rejects a null key.
        if (noTexture)
            return;

        ArmorMaterialSlots.SlotSet slots = ArmorMaterialSlots.Resolve(
            NameOf(l2Armor) + " (id " + grp.ObjectId + ", " + grp.BodyPart + ")",
            raceIndex,
            grp.AllTextures[raceIndex],
            LoadArmorMaterial);
        for (int i = 0; i < slots.Errors.Count; i++)
            Debug.LogError(slots.Errors[i]);

        // ArmorMaterialSlots already reported every named slot that did not resolve (item, race
        // slot, texture slot); a second "first texture" error here doubled those lines.
        Material material = slots.FirstBound;
        if (material == null)
            return;

        if (grp.BodyPart == ItemSlot.fullarmor)
            l2Armor.allMaterials[texture] = slots.Materials;

        l2Armor.materials[texture] = material;
        materialCount++;
    }

    private static string NameOf(L2Armor armor)
    {
        return armor?.baseModel != null ? armor.baseModel.name : "<no base model>";
    }

    private static bool NeedsExtraArmorModels(L2Armor l2Armor, List<string> models, ItemSlot slot)
    {
        if (l2Armor.allModels == null || l2Armor.allModels.Length == 0)
            return models != null && models.Count > 0;
        return l2Armor.allModels[0] == null ||
               (models != null && l2Armor.allModels.Length < models.Count && slot == ItemSlot.fullarmor);
    }

    public void BuildNpcMaterialCatalog() => CacheNpcs();

    private void CacheNpcs()
    {
        _npcs = new Dictionary<string, L2Npc>(StringComparer.OrdinalIgnoreCase);
        _npcMaterialSourceNpcgrpId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var unmappedPackages = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (KeyValuePair<int, Npcgrp> pair in TablePacketServices.NpcGrps.Npcgrps)
        {
            string mesh = pair.Value.Mesh;
            if (_npcs.ContainsKey(mesh))
                continue;

            int dot = mesh.IndexOf('.');
            if (dot > 0 && !ImportedMeshFolders.TryGetFolders(mesh.Substring(0, dot), out _))
            {
                string package = mesh.Substring(0, dot);
                unmappedPackages.TryGetValue(package, out int rows);
                unmappedPackages[package] = rows + 1;
                continue;
            }

            if (!NpcPrefabIndex.TryGetResourcesPath(mesh, out _))
                continue;

            _npcs[mesh] = new L2Npc(null, new Dictionary<string, Material[]>());
            _npcMaterialSourceNpcgrpId[mesh] = pair.Key;
        }

        if (unmappedPackages.Count > 0)
        {
            var parts = new List<string>(unmappedPackages.Count);
            foreach (KeyValuePair<string, int> pair in unmappedPackages)
                parts.Add(pair.Key + "=" + pair.Value);
            throw new InterludeDataMissingException(
                "npcgrp-mesh",
                "unmapped-packages",
                ImportedMeshFolders.RelativePath,
                "npcgrp rows reference mesh packages with no ImportedMeshFolders.tsv mapping; rows per package: "
                + string.Join(", ", parts));
        }
    }

    void EnsureNpcMaterialsForMesh(string mesh, int npcgrpIdHint, Npcgrp grpHint)
    {
        if (string.IsNullOrEmpty(mesh) || _npcs == null)
            return;
        if (!_npcs.TryGetValue(mesh, out L2Npc npc) || npc == null)
            return;
        if (npc.allMaterials != null && npc.allMaterials.ContainsKey(mesh))
            return;

        int npcgrpId = npcgrpIdHint;
        if (npcgrpId == 0 && _npcMaterialSourceNpcgrpId != null)
            _npcMaterialSourceNpcgrpId.TryGetValue(mesh, out npcgrpId);

        Npcgrp grp = grpHint;
        if (grp == null && npcgrpId != 0 && TablePacketServices.NpcGrps != null)
            TablePacketServices.NpcGrps.Npcgrps.TryGetValue(npcgrpId, out grp);

        if (grp == null)
            return;

        Material[] materials;
        if (grp.Materials == null)
            materials = System.Array.Empty<Material>();
        else
        {
            ArmorMaterialSlots.SlotSet slots = ArmorMaterialSlots.Resolve(
                "npcgrp " + npcgrpId + " mesh '" + mesh + "'",
                0,
                grp.Materials,
                LoadArmorMaterial);
            for (int i = 0; i < slots.Errors.Count; i++)
                Debug.LogError(slots.Errors[i]);
            materials = slots.Materials;
        }

        npc.allMaterials[mesh] = materials;
    }

    /// <summary>
    /// Resolve spawn-time skin materials for a specific npcgrp row (not the first-row mesh cache).
    /// </summary>
    public Material[] ResolveNpcSpawnMaterials(int npcgrpId, Npcgrp grp)
    {
        if (grp == null)
            return System.Array.Empty<Material>();

        if (grp.Materials == null || grp.Materials.Length == 0)
            return System.Array.Empty<Material>();

        ArmorMaterialSlots.SlotSet slots = ArmorMaterialSlots.Resolve(
            "npcgrp " + npcgrpId + " mesh '" + grp.Mesh + "'",
            0,
            grp.Materials,
            LoadArmorMaterial);
        for (int i = 0; i < slots.Errors.Count; i++)
            Debug.LogError(slots.Errors[i]);
        return slots.Materials;
    }

    public bool TryGetLoadedNpcPrefab(string mesh, out GameObject prefab)
    {
        prefab = null;
        if (string.IsNullOrEmpty(mesh) || _npcs == null)
            return false;
        if (!_npcs.TryGetValue(mesh, out L2Npc npc) || npc == null)
            return false;
        prefab = npc.baseModel;
        return prefab != null;
    }

    public void RegisterNpcPrefab(string mesh, GameObject prefab)
    {
        if (string.IsNullOrEmpty(mesh) || prefab == null)
            return;
        if (_npcs == null)
            _npcs = new Dictionary<string, L2Npc>(StringComparer.OrdinalIgnoreCase);
        if (!_npcs.TryGetValue(mesh, out L2Npc npc) || npc == null)
        {
            _npcs[mesh] = new L2Npc(prefab, new Dictionary<string, Material[]>());
            EnsureNpcMaterialsForMesh(mesh, 0, null);
            return;
        }

        npc.baseModel = prefab;
        EnsureNpcMaterialsForMesh(mesh, 0, null);
    }

    public void ClearNpcPrefabInstances()
    {
        if (_npcs == null)
            return;
        foreach (KeyValuePair<string, L2Npc> pair in _npcs)
        {
            if (pair.Value != null)
                pair.Value.baseModel = null;
        }
    }

    /// <summary>
    /// Race fallbacks ask for a mesh no npcgrp row uses (Dark Elf teleporter → Human in the
    /// same package). <see cref="GetNpc"/> only sees the boot cache, so load the prefab once.
    /// </summary>
    public GameObject GetOrLoadNpc(string meshname)
    {
        GameObject cached = GetNpc(meshname);
        if (cached != null)
            return cached;
        if (string.IsNullOrEmpty(meshname) || _npcs == null)
            return null;

        GameObject loaded = LoadNpc(meshname);
        if (loaded == null)
            return null;

        if (_npcs.TryGetValue(meshname, out L2Npc existing) && existing != null)
            existing.baseModel = loaded;
        else
            _npcs[meshname] = new L2Npc(loaded, new Dictionary<string, Material[]>());
        EnsureNpcMaterialsForMesh(meshname, 0, null);
        return GetNpc(meshname);
    }
}
