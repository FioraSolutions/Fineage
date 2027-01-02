using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #3021 — hero weapon glow anchor stability, marker span, attached effect sizing.</summary>
public sealed class WeaponHeroVfx3021EditModeTests
{
    static readonly (int itemId, string prefabResource, string heroEffectPath)[] HeroCases =
    {
        (6611, "Data/Animations/LineageWeapons/the_sword_of_hero_m00_wp", "Data/Effects/e_u092_a/e_u092_a"),
        (6619, "Data/Animations/LineageWeapons/the_bow_of_hero_m00_wp", "Data/Effects/e_u092_i/e_u092_i"),
        (6620, "Data/Animations/LineageWeapons/the_dualsword_of_hero_m00_wp", "Data/Effects/e_u092_j/e_u092_j"),
    };

    [TearDown]
    public void TearDown()
    {
        foreach (var view in Object.FindObjectsByType<ItemWeaponHeroGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(view.gameObject);
    }

    [Test]
    public void Infinity_hero_prefabs_marker_span_matches_mesh_within_one_percent(
        [ValueSource(nameof(HeroCases))] (int itemId, string prefabResource, string _) hero)
    {
        GameObject prefab = Resources.Load<GameObject>(hero.prefabResource);
        Assert.IsNotNull(prefab, hero.prefabResource);

        Transform tip = prefab.transform.Find(WeaponSwordMarkerBake.SwordTipName);
        Transform bladeBase = prefab.transform.Find(WeaponSwordMarkerBake.SwordBaseName);
        Assert.IsNotNull(tip, "Sword_Tip");
        Assert.IsNotNull(bladeBase, "Sword_Base");

        MeshFilter mf = prefab.GetComponent<MeshFilter>();
        Assert.IsNotNull(mf);
        Assert.IsNotNull(mf.sharedMesh);

        WeaponHeroInfinityStems.TryStemForItemId(hero.itemId, out string stem);
        float bakedSpan = Vector3.Distance(tip.localPosition, bladeBase.localPosition);
        Assert.IsTrue(TryMeshReferenceSpan(mf.sharedMesh.bounds, stem, out float referenceSpan));
        Assert.IsTrue(
            WeaponSwordMarkerBake.ValidateBakedSpan(referenceSpan, bakedSpan, out string err),
            err + " itemId=" + hero.itemId);

        Assert.IsTrue(
            WeaponHeroEffect.TryGetWeaponBladeAxes(prefab.transform, hero.itemId, out _, out _, out _),
            "blade axes");
    }

    [Test]
    public void Hero_glow_anchor_plus_x_tracks_blade_across_weapon_root_rotations(
        [ValueSource(nameof(HeroCases))] (int itemId, string prefabResource, string _) hero)
    {
        Assert.True(TryLoadHeroHandEffect(hero.itemId, out WeaponHeroHandEffect handEffect));

        GameObject prefab = Resources.Load<GameObject>(hero.prefabResource);
        Assert.IsNotNull(prefab);

        float[] yaws = { 0f, 35f, 90f, 145f, 180f, -60f };
        foreach (float yaw in yaws)
        {
            GameObject weapon = Object.Instantiate(prefab);
            weapon.name = "weapon_" + hero.itemId;
            weapon.transform.rotation = Quaternion.Euler(0f, yaw, 12f);
            try
            {
                var view = weapon.AddComponent<ItemWeaponHeroGlowView>();
                view.Apply(handEffect, hero.itemId);

                Transform anchor = weapon.transform.Find(ItemWeaponHeroGlowView.AnchorName);
                Assert.IsNotNull(anchor, "yaw=" + yaw);

                Assert.IsTrue(
                    WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, hero.itemId, out Vector3 lengthAxis, out _, out _),
                    "axes yaw=" + yaw);

                Vector3 anchorBladeXWorld = anchor.rotation * Vector3.right;
                Vector3 expectedWorld = (weapon.transform.rotation * lengthAxis).normalized;
                float axisDot = Vector3.Dot(anchorBladeXWorld.normalized, expectedWorld);
                Assert.Greater(axisDot, 0.98f, "Effect +X flip at yaw=" + yaw + " itemId=" + hero.itemId);
            }
            finally
            {
                Object.DestroyImmediate(weapon);
            }
        }
    }

    [Test]
    public void Hero_effect_prefabs_use_L2_fx_shaders_and_stay_within_attach_caps(
        [ValueSource(nameof(HeroCases))] (int itemId, string prefabResource, string heroEffectPath) hero)
    {
        GameObject effectPrefab = Resources.Load<GameObject>(hero.heroEffectPath);
        Assert.IsNotNull(effectPrefab, hero.heroEffectPath);

        Renderer[] renderers = effectPrefab.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers);
        var shaderFailures = new List<string>();
        foreach (Renderer r in renderers)
        {
            if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader == null)
                continue;
            string shaderName = r.sharedMaterial.shader.name;
            if (!shaderName.StartsWith("L2/FX/", System.StringComparison.Ordinal))
                shaderFailures.Add(r.gameObject.name + " shader=" + shaderName);
        }

        Assert.IsEmpty(shaderFailures, string.Join("; ", shaderFailures));

        GameObject prefab = Resources.Load<GameObject>(hero.prefabResource);
        GameObject weapon = Object.Instantiate(prefab);
        weapon.name = "weapon_" + hero.itemId;
        try
        {
            Assert.True(TryLoadHeroHandEffect(hero.itemId, out WeaponHeroHandEffect handEffect));
            var view = weapon.AddComponent<ItemWeaponHeroGlowView>();
            view.Apply(handEffect, hero.itemId);
            Transform anchor = weapon.transform.Find(ItemWeaponHeroGlowView.AnchorName);
            Assert.IsNotNull(anchor);
            AssertAttachedEmittersUnderCap(anchor.gameObject);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    static void AssertAttachedEmittersUnderCap(GameObject effectRoot)
    {
        Renderer[] renderers = effectRoot.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers);
        foreach (Renderer r in renderers)
        {
            if (r == null)
                continue;
            Material mat = r.sharedMaterial;
            if (mat == null || mat.shader == null)
                continue;
            bool isSprite = mat.shader.name.Contains("Sprite", System.StringComparison.Ordinal);
            bool isMesh = mat.shader.name.Contains("Mesh", System.StringComparison.Ordinal);
            if (isSprite)
            {
                L2FxQuadSizeDiagnostic.QuadSizeSnapshot snap = L2FxQuadSizeDiagnostic.Compute(r.gameObject.name, r, 0f, mat);
                if (snap.startSizeMidUU <= 0f)
                    continue;
                float diameter = Mathf.Max(snap.finalWidthM, snap.finalHeightM);
                Assert.LessOrEqual(
                    diameter,
                    WeaponAttachedLineageEffectScalePolicy.MaxAttachedSpriteWorldDiameterMeters,
                    r.gameObject.name);
            }
            else if (isMesh && mat.HasProperty("_StartSize"))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                    continue;
                float startSize = mat.GetFloat("_StartSize");
                float k = mat.HasProperty("_L2FxWorldCalibration")
                    ? Mathf.Max(mat.GetFloat("_L2FxWorldCalibration"), 1e-4f)
                    : 1.8f;
                float lossyMax = Mathf.Max(
                    Mathf.Abs(r.transform.lossyScale.x),
                    Mathf.Max(Mathf.Abs(r.transform.lossyScale.y), Mathf.Abs(r.transform.lossyScale.z)));
                float extent = startSize * k * mf.sharedMesh.bounds.size.magnitude * lossyMax;
                Assert.LessOrEqual(
                    extent,
                    WeaponAttachedLineageEffectScalePolicy.MaxAttachedMeshWorldExtentMeters,
                    r.gameObject.name);
            }
        }
    }

    static bool TryMeshReferenceSpan(Bounds meshBounds, string meshStem, out float referenceSpan)
    {
        referenceSpan = 0f;
        if (WeaponHeroInfinityStems.ForcesPositiveYLength(meshStem))
        {
            referenceSpan = meshBounds.max.y - meshBounds.min.y;
            return referenceSpan > 1e-6f;
        }

        if (WeaponHeroInfinityStems.ForcesPositiveXLength(meshStem))
        {
            referenceSpan = meshBounds.max.x - meshBounds.min.x;
            return referenceSpan > 1e-6f;
        }

        return WeaponSwordMarkerBake.TryDominantAxisBoundsLocal(meshBounds, out _, out _, out referenceSpan);
    }

    static bool TryLoadHeroHandEffect(int itemId, out WeaponHeroHandEffect handEffect)
    {
        handEffect = WeaponHeroHandEffect.None;
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        if (!File.Exists(path))
            return false;

        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tag\t"))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length > 1 && cols[1] == itemId.ToString() &&
                WeaponHeroEffect.TryParseInterludeRow(cols, out _, out handEffect, out _))
                return handEffect.Present;
        }

        return false;
    }
}