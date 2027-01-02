using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3021 — Infinity hero glow trusts rebaked Sword_Tip / Sword_Base (no runtime mesh.vertices).</summary>
public sealed class WeaponHeroBladeAxes3021EditModeTests
{
    const float StaleMarkerSpanMeters = 0.0105f;

    static readonly (int itemId, string prefabResource, Vector3 expectedLengthAxis)[] InfinityHeroBladeAxes =
    {
        (6611, "Data/Animations/LineageWeapons/the_sword_of_hero_m00_wp", Vector3.right),
        (6612, "Data/Animations/LineageWeapons/the_two_handed_sword_of_hero_m00_wp", Vector3.right),
        (6613, "Data/Animations/LineageWeapons/the_axe_of_hero_m00_wp", Vector3.right),
        (6614, "Data/Animations/LineageWeapons/the_mace_of_hero_m00_wp", Vector3.right),
        (6615, "Data/Animations/LineageWeapons/the_hammer_of_hero_m00_wp", Vector3.right),
        (6616, "Data/Animations/LineageWeapons/the_staff_of_hero_m00_wp", Vector3.right),
        (6617, "Data/Animations/LineageWeapons/the_dagger_of_hero_m00_wp", Vector3.right),
        (6618, "Data/Animations/LineageWeapons/the_fist_of_hero_m00_wp", Vector3.up),
        (6619, "Data/Animations/LineageWeapons/the_bow_of_hero_m00_wp", Vector3.right),
        (6620, "Data/Animations/LineageWeapons/the_dualsword_of_hero_m00_wp", Vector3.right),
        (6621, "Data/Animations/LineageWeapons/the_pole_of_hero_m00_wp", Vector3.right),
    };

    [Test]
    public void Infinity_hero_prefabs_length_axis_matches_rebaked_markers_per_item(
        [ValueSource(nameof(InfinityHeroBladeAxes))] (int itemId, string prefabResource, Vector3 expectedLengthAxis) hero)
    {
        GameObject prefab = Resources.Load<GameObject>(hero.prefabResource);
        Assert.IsNotNull(prefab, "prefab " + hero.prefabResource);

        GameObject weapon = Object.Instantiate(prefab);
        try
        {
            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _),
                "itemId=" + hero.itemId);

            float dot = Vector3.Dot(lengthAxis.normalized, hero.expectedLengthAxis.normalized);
            Assert.Greater(dot, 0.98f,
                "itemId=" + hero.itemId + " lengthAxis=" + lengthAxis + " expected=" + hero.expectedLengthAxis);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Rebaked_infinity_sword_prefab_trusts_markers_without_stale_fallback_error()
    {
        const string resource = "Data/Animations/LineageWeapons/the_sword_of_hero_m00_wp";
        GameObject prefab = Resources.Load<GameObject>(resource);
        Assert.IsNotNull(prefab);

        GameObject weapon = Object.Instantiate(prefab);
        try
        {
            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _));
            Assert.Greater(lengthAxis.x, 0.98f, "+X blade from rebaked markers");
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Stale_markers_on_Infinity_bow_resolve_to_mesh_plus_x_with_item_hint()
    {
        GameObject weapon = CreateBowLikeVisual(0.85f, StaleMarkerSpanMeters);
        weapon.name = "weapon_6619";
        try
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[WeaponHeroEffect\\].*Sword_Base/Sword_Tip.*using mesh geometry for hero glow axis"));

            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(
                    weapon.transform,
                    6619,
                    out Vector3 lengthAxis,
                    out _,
                    out _));

            Assert.Greater(lengthAxis.x, 0.95f);
            Assert.Less(Mathf.Abs(lengthAxis.z), 0.2f);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Misscaled_socket_span_keeps_correct_axis_direction_for_dualsword_item()
    {
        GameObject weapon = CreateMisscaledSocketSwordVisual(meshSpanMeters: 0.8115f, markerSpanMeters: 0.0082f);
        weapon.name = "weapon_6620";
        try
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[WeaponHeroEffect\\].*Sword_Base/Sword_Tip.*using mesh geometry for hero glow axis"));

            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, 6620, out Vector3 lengthAxis, out _, out _));
            Assert.Greater(lengthAxis.x, 0.98f);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    static GameObject CreateMisscaledSocketSwordVisual(float meshSpanMeters, float markerSpanMeters)
    {
        GameObject root = new GameObject("dualsword_axis_test");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);

        MeshFilter mf = meshGo.AddComponent<MeshFilter>();
        Mesh mesh = new Mesh();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(meshSpanMeters, 0.2f, 0.05f));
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
}