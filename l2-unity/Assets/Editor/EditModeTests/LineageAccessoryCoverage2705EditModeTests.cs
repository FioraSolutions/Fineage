using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2705 — imported LineageAccessory meshes and LineageAccessoryTex materials resolve for hair/face gear.
/// </summary>
public sealed class LineageAccessoryCoverage2705EditModeTests
{
    const int PartyMaskId = 5808;
    const int CatEarId = 6843;
    const int CircletOfAdenId = 6840;
    const int LordsCrownId = 6841;
    const int SantasHatId = 7836;

    static readonly CharacterRaceAnimation[] PlayableRaces =
    {
        CharacterRaceAnimation.MFighter,
        CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MDarkElf,
        CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MDwarf,
        CharacterRaceAnimation.FDwarf,
        CharacterRaceAnimation.MElf,
        CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MMagic,
        CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MOrc,
        CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.MShaman,
        CharacterRaceAnimation.FShaman,
    };

    static ItemTable BootstrapItemsAndModels(out ModelTable models)
    {
        var armorGrps = new ArmorgrpTable();
        armorGrps.Initialize();
        var weaponGrps = new WeapongrpTable();
        weaponGrps.Initialize();
        var etcItemGrps = new EtcItemgrpTable();
        etcItemGrps.Initialize();
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        var items = new ItemTable();
        items.Initialize();
        models = new ModelTable();
        TablePacketServices.Bind(
            items: items,
            itemNames: itemNames,
            armorGrps: armorGrps,
            weaponGrps: weaponGrps,
            etcItemGrps: etcItemGrps,
            models: models);
        items.CacheItems();
        models.EnsureLobbyEquipmentDictionaries();
        return items;
    }

    [Test]
    public void Party_mask_5808_resolves_mesh_and_material_for_every_playable_race()
    {
        ItemTable items = BootstrapItemsAndModels(out ModelTable models);
        Armor armor = items.GetArmor(PartyMaskId);
        Assert.IsNotNull(armor?.Armorgrp, "Party Mask 5808 must exist in item data");

        var resolver = new ArmorVisualResolver(models);

        for (int i = 0; i < PlayableRaces.Length; i++)
        {
            CharacterRaceAnimation race = PlayableRaces[i];
            ArmorVisual visual = resolver.Resolve(armor, race);
            Assert.IsFalse(visual.IsMissing, "race=" + race + " reason=" + visual.MissingReason);
            Assert.Greater(visual.Parts.Length, 0);
            Assert.IsNotNull(visual.Parts[0].Mesh, "race=" + race);
            Assert.IsNotNull(visual.Parts[0].Material, "race=" + race);
            Assert.IsNotNull(
                visual.Parts[0].Mesh.GetComponentInChildren<SkinnedMeshRenderer>(true),
                "accessory prefab must expose SkinnedMeshRenderer: " + visual.Parts[0].Mesh.name);
        }
    }

    [Test]
    public void Representative_hair_face_accessories_resolve_visuals_on_MFighter()
    {
        ItemTable items = BootstrapItemsAndModels(out ModelTable models);
        var resolver = new ArmorVisualResolver(models);
        CharacterRaceAnimation race = CharacterRaceAnimation.MFighter;

        foreach (int itemId in new[] { CatEarId, CircletOfAdenId, LordsCrownId, SantasHatId })
        {
            Armor armor = items.GetArmor(itemId);
            Assert.IsNotNull(armor?.Armorgrp, "itemId=" + itemId);
            ArmorVisual visual = resolver.Resolve(armor, race);
            Assert.IsFalse(visual.IsMissing, "itemId=" + itemId + " reason=" + visual.MissingReason);
            Assert.IsNotNull(visual.Parts[0].Mesh);
            Assert.IsNotNull(visual.Parts[0].Material);
        }
    }

    [Test]
    public void Batch_manifest_textures_have_LineageAccessoryTex_materials()
    {
        string manifestDir = Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", "..", "Docs", "manifests"));
        string[] manifestNames =
        {
            "lineage-accessory-import-batch-2705.txt",
            "lineage-accessory-import-batch-2705-2.txt",
            "lineage-accessory-import-batch-2705-3.txt",
        };

        var subs = new List<string>();
        foreach (string name in manifestNames)
        {
            string manifest = Path.Combine(manifestDir, name);
            Assert.IsTrue(File.Exists(manifest), manifest);
            foreach (string raw in File.ReadAllLines(manifest))
            {
                string line = raw.Split('#')[0].Trim().ToLowerInvariant();
                if (line.Length > 0)
                    subs.Add(line);
            }
        }

        string absentPath = Path.Combine(manifestDir, "lineage-accessory-ukx-absent-2705.txt");
        Assert.IsTrue(File.Exists(absentPath), absentPath);
        var ukxAbsentMeshes = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (string raw in File.ReadAllLines(absentPath))
        {
            string line = raw.Split('#')[0].Trim();
            if (line.Length > 0)
                ukxAbsentMeshes.Add(line);
        }

        string armorgrp = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Armorgrp_interlude.txt");
        var expected = new HashSet<string>();
        foreach (string row in File.ReadAllLines(armorgrp))
        {
            if (row.IndexOf("LineageAccessoryTex.", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            string lowRow = row.ToLowerInvariant();
            if (!subs.Exists(s => lowRow.Contains(s)))
                continue;
            if (!RowHasImportableAccessoryMesh(row, subs, ukxAbsentMeshes))
                continue;
            foreach (string cell in row.Split('\t'))
            {
                if (cell.IndexOf("LineageAccessoryTex.", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                string tex = cell.Substring(cell.LastIndexOf('.') + 1);
                expected.Add(tex);
            }
        }

        const string matRoot = "Data/SysTextures/LineageAccessoryTex/Materials/";
        var missing = new List<string>();
        foreach (string tex in expected)
        {
            if (Resources.Load<Material>(matRoot + tex) == null)
                missing.Add(tex);
        }

        Assert.IsEmpty(missing, "missing LineageAccessoryTex materials: " + string.Join(", ", missing));
    }

    static bool RowHasImportableAccessoryMesh(string row, List<string> subs, HashSet<string> ukxAbsentMeshes)
    {
        foreach (string cell in row.Split('\t'))
        {
            if (cell.IndexOf("LineageAccessory.", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            string leaf = cell.Substring(cell.LastIndexOf('.') + 1);
            if (ukxAbsentMeshes.Contains(leaf))
                continue;
            string lowLeaf = leaf.ToLowerInvariant();
            if (subs.Exists(s => lowLeaf.Contains(s)))
                return true;
        }

        return false;
    }
}