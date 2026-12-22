using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2561 / #2600 - weapongrp hero/cursed/special weapon effect parsing and baked prefab integrity.</summary>
public sealed class WeaponHeroGlowEditModeTests
{
    static readonly (int ItemId, string EffectName)[] Issue2600Targets =
    {
        (6618, "LineageEffect.e_u092_h"),
        (6619, "LineageEffect.e_u092_i"),
        (6371, "LineageEffect.c_u001"),
        (6364, "LineageEffect.c_u004"),
    };

    [Test]
    public void Streaming_weapongrp_all_is_hero_weapons_have_effA()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), path);

        var missing = new List<int>();
        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tag\t"))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length <= WeaponHeroEffect.InterludeIsHero)
                continue;
            if (cols[WeaponHeroEffect.InterludeIsHero] != "1")
                continue;
            if (!int.TryParse(cols[1], out int id))
                continue;
            if (!WeaponHeroEffect.TryParseInterludeRow(cols, out _, out var right, out _) || !right.Present)
                missing.Add(id);
        }

        Assert.IsEmpty(missing, "is_hero rows missing effA: " + string.Join(", ", missing));
    }

    [Test]
    public void Infinity_bow_row_parses_from_streaming_file()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        string[] cols = null;
        foreach (string line in File.ReadLines(path))
        {
            string[] parts = line.Split('\t');
            if (parts.Length > 1 && parts[1] == "6619")
            {
                cols = parts;
                break;
            }
        }

        Assert.IsNotNull(cols);
        Assert.True(WeaponHeroEffect.TryParseInterludeRow(cols, out bool hero, out var right, out _));
        Assert.True(hero);
        Assert.AreEqual("LineageEffect.e_u092_i", right.LineageEffectName);
        Assert.AreEqual(
            "Data/Effects/e_u092_i/e_u092_i",
            WeaponHeroEffect.ResourcesPrefabPath(right.LineageEffectName));
    }

    [Test]
    public void Issue2600_weapon_effect_prefabs_load_with_valid_materials_and_meshes()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), path);

        var rowsById = new Dictionary<int, string[]>();
        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tag\t"))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length > 1 && int.TryParse(cols[1], out int id))
                rowsById[id] = cols;
        }

        foreach (var target in Issue2600Targets)
        {
            Assert.IsTrue(rowsById.TryGetValue(target.ItemId, out string[] cols), "Missing weapongrp row for itemId=" + target.ItemId);
            Assert.IsTrue(
                WeaponHeroEffect.TryParseInterludeRow(cols, out bool isHero, out var right, out _),
                "Failed to parse weapon effect for itemId=" + target.ItemId);
            bool expectHero = target.ItemId is 6618 or 6619;
            Assert.AreEqual(expectHero, isHero, "is_hero classification for itemId=" + target.ItemId);
            Assert.AreEqual(target.EffectName, right.LineageEffectName, "Unexpected effA for itemId=" + target.ItemId);

            AssertValidEffectPrefab(target.EffectName);
        }
    }

    [Test]
    public void All_weapongrp_effA_and_effB_prefabs_exist_and_have_valid_assets()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), path);

        var uniqueEffects = new SortedSet<string>();
        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tag\t"))
                continue;
            string[] cols = line.Split('\t');
            if (!WeaponHeroEffect.TryParseInterludeRow(cols, out _, out var right, out var left))
                continue;
            if (right.Present)
                uniqueEffects.Add(right.LineageEffectName);
            if (left.Present)
                uniqueEffects.Add(left.LineageEffectName);
        }

        Assert.GreaterOrEqual(uniqueEffects.Count, 20, "Expected all e_u092_* and c_u00* weapon effects in weapongrp");

        foreach (string effectName in uniqueEffects)
            AssertValidEffectPrefab(effectName);
    }

    static void AssertValidEffectPrefab(string lineageEffectName)
    {
        string resourcesPath = WeaponHeroEffect.ResourcesPrefabPath(lineageEffectName);
        Assert.IsFalse(string.IsNullOrEmpty(resourcesPath), "Empty resourcesPath for " + lineageEffectName);

        GameObject go = Resources.Load<GameObject>(resourcesPath);
        Assert.IsNotNull(go, "Missing prefab at Resources/" + resourcesPath + " for " + lineageEffectName);

        MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
        bool hasBaseEffect = false;
        foreach (MonoBehaviour mb in behaviours)
        {
            Assert.IsNotNull(mb, "Missing script reference on prefab: " + resourcesPath);
            if (InheritsFromTypeName(mb.GetType(), "BaseEffect"))
                hasBaseEffect = true;
        }
        Assert.IsTrue(hasBaseEffect, "Prefab missing BaseEffect component: " + resourcesPath);

        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers, "Prefab has no Renderers: " + resourcesPath);

        foreach (Renderer renderer in renderers)
        {
            Material[] mats = renderer.sharedMaterials;
            Assert.IsNotNull(mats, "Null sharedMaterials on " + renderer.name + " in " + resourcesPath);
            Assert.IsNotEmpty(mats, "Empty sharedMaterials on " + renderer.name + " in " + resourcesPath);

            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                Assert.IsNotNull(mat, "Missing Material slot " + i + " on " + renderer.name + " in " + resourcesPath);
                Assert.IsNotNull(mat.shader, "Missing shader on material " + mat.name + " in " + resourcesPath);
                Assert.AreNotEqual(
                    "Hidden/InternalErrorShader",
                    mat.shader.name,
                    "Error shader on material " + mat.name + " in " + resourcesPath);

                Texture tex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                if (tex == null && mat.HasProperty("_BaseMap"))
                    tex = mat.GetTexture("_BaseMap");
                Assert.IsNotNull(tex, "Missing main texture on material " + mat.name + " in " + resourcesPath);
            }

            if (renderer is ParticleSystemRenderer psr && psr.renderMode == ParticleSystemRenderMode.Mesh)
            {
                Assert.IsNotNull(psr.mesh, "Missing particle mesh on " + renderer.name + " in " + resourcesPath);
            }
        }

        MeshFilter[] meshFilters = go.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in meshFilters)
        {
            Assert.IsNotNull(mf.sharedMesh, "Missing sharedMesh on " + mf.name + " in " + resourcesPath);
        }
    }

    static bool InheritsFromTypeName(Type type, string baseTypeName)
    {
        for (Type t = type; t != null; t = t.BaseType)
        {
            if (t.Name == baseTypeName)
                return true;
        }
        return false;
    }
}
