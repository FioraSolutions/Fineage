using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3021 — hero glow blade axis rejects stale sword markers in favor of mesh geometry.</summary>
public sealed class WeaponHeroBladeAxes3021EditModeTests
{
    const float BladeMeshMeters = 0.85f;
    const float StaleMarkerSpanMeters = 0.0105f;

    [Test]
    public void X_dominant_mesh_blade_runs_base_to_tip_not_toward_farther_from_origin_pommel()
    {
        // Retail swords / dual swords: pommel at +X is farther from root grip than tip at min X.
        GameObject weapon = CreateXDominantSwordLikeVisual(0.8f, -0.2f, 0.62f);
        try
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[WeaponHeroEffect\\].*Sword_Base/Sword_Tip.*using mesh geometry for hero glow axis"));

            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(
                    weapon.transform,
                    out Vector3 lengthAxis,
                    out _,
                    out _));

            Assert.Less(lengthAxis.x, -0.95f, "blade +X must aim from hilt (+X) toward tip (min X), not +X into pommel");
            Assert.Less(Mathf.Abs(lengthAxis.y), 0.2f);
            Assert.Less(Mathf.Abs(lengthAxis.z), 0.2f);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Stale_markers_use_mesh_dominant_axis_for_blade_length_direction()
    {
        GameObject weapon = CreateBowLikeVisual(BladeMeshMeters, StaleMarkerSpanMeters);
        try
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[WeaponHeroEffect\\].*Sword_Base/Sword_Tip.*using mesh geometry for hero glow axis"));

            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(
                    weapon.transform,
                    out Vector3 lengthAxis,
                    out _,
                    out _),
                "blade axes");

            // Mesh is elongated on Z (bow-like import); stale markers lie on a tiny X segment.
            Assert.Greater(Mathf.Abs(lengthAxis.z), 0.95f, "length axis should follow mesh dominant axis, not markers");
            Assert.Less(Mathf.Abs(lengthAxis.x), 0.2f, "stale X markers must not define bow length axis");
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Infinity_bow_prefab_anchor_aligns_effect_x_to_mesh_length_not_marker_x()
    {
        const int itemId = 6619;
        GameObject prefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/the_bow_of_hero_m00_wp");
        Assert.IsNotNull(prefab);

        GameObject weapon = Object.Instantiate(prefab);
        try
        {
            Assert.IsTrue(TryLoadHeroHandEffect(itemId, out WeaponHeroHandEffect handEffect));

            var view = weapon.AddComponent<ItemWeaponHeroGlowView>();
            view.Apply(handEffect, itemId);

            Transform anchor = weapon.transform.Find(ItemWeaponHeroGlowView.AnchorName);
            Assert.IsNotNull(anchor);
            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _));

            Vector3 anchorBladeX = anchor.rotation * Vector3.right;
            Vector3 expected = (weapon.transform.rotation * lengthAxis).normalized;
            float axisDot = Vector3.Dot(anchorBladeX.normalized, expected);
            Assert.Greater(axisDot, 0.98f, "Infinity Bow hero glow +X must align to mesh blade axis");
            Assert.Less(lengthAxis.x, -0.9f, "Infinity Bow mesh blade runs negative X (hilt at +X)");
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Infinity_dual_swords_prefab_blade_axis_points_negative_x()
    {
        const int itemId = 6620;
        GameObject prefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/the_dualsword_of_hero_m00_wp");
        Assert.IsNotNull(prefab);

        GameObject weapon = Object.Instantiate(prefab);
        try
        {
            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _));
            Assert.Less(lengthAxis.x, -0.9f, "Dual hero swords (weapon_6620) blade axis");

            Assert.IsTrue(TryLoadHeroHandEffect(itemId, out WeaponHeroHandEffect handEffect));
            var view = weapon.AddComponent<ItemWeaponHeroGlowView>();
            view.Apply(handEffect, itemId);
            Transform anchor = weapon.transform.Find(ItemWeaponHeroGlowView.AnchorName);
            Vector3 anchorBladeX = anchor.rotation * Vector3.right;
            float axisDot = Vector3.Dot(anchorBladeX.normalized, (weapon.transform.rotation * lengthAxis).normalized);
            Assert.Greater(axisDot, 0.98f);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    static GameObject CreateXDominantSwordLikeVisual(float bladeSpanMeters, float tipX, float baseX)
    {
        GameObject root = new GameObject("sword_axis_test");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);

        MeshFilter mf = meshGo.AddComponent<MeshFilter>();
        Mesh mesh = new Mesh();
        float half = bladeSpanMeters * 0.5f;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(bladeSpanMeters, 0.2f, 0.05f));
        mf.sharedMesh = mesh;

        GameObject tip = new GameObject(WeaponSwordMarkerBake.SwordTipName);
        GameObject bladeBase = new GameObject(WeaponSwordMarkerBake.SwordBaseName);
        tip.transform.SetParent(root.transform, false);
        bladeBase.transform.SetParent(root.transform, false);
        tip.transform.localPosition = new Vector3(tipX, 0f, 0f);
        bladeBase.transform.localPosition = new Vector3(baseX, 0f, 0f);

        return root;
    }

    static GameObject CreateBowLikeVisual(float meshLongAxisMeters, float markerSpanMeters)
    {
        GameObject root = new GameObject("bow_axis_test");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);

        MeshFilter mf = meshGo.AddComponent<MeshFilter>();
        Mesh mesh = new Mesh();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(0.05f, 0.2f, meshLongAxisMeters));
        mf.sharedMesh = mesh;

        float half = markerSpanMeters * 0.5f;
        GameObject tip = new GameObject(WeaponSwordMarkerBake.SwordTipName);
        GameObject bladeBase = new GameObject(WeaponSwordMarkerBake.SwordBaseName);
        tip.transform.SetParent(root.transform, false);
        bladeBase.transform.SetParent(root.transform, false);
        bladeBase.transform.localPosition = new Vector3(-half, 0f, 0f);
        tip.transform.localPosition = new Vector3(half, 0f, 0f);

        return root;
    }

    static bool TryLoadHeroHandEffect(int itemId, out WeaponHeroHandEffect handEffect)
    {
        handEffect = WeaponHeroHandEffect.None;
        string path = System.IO.Path.Combine(
            Application.streamingAssetsPath,
            "Data/Meta/Weapongrp_interlude.txt");
        if (!System.IO.File.Exists(path))
            return false;

        foreach (string line in System.IO.File.ReadLines(path))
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