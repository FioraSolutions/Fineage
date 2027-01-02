using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3021 — retail FBX Sword socket frame; mesh fallback oriented by WeaponBladeAxisCatalog.</summary>
public sealed class WeaponHeroBladeAxes3021EditModeTests
{
    const float StaleMarkerSpanMeters = 0.0105f;

    /// <summary>Retail FBX along = normalize(Sword_Tip − Sword_Base) from weapon-blade-axis.tsv (hardcoded).</summary>
    static readonly (int itemId, string prefabResource, Vector3 expectedLengthAxis)[] InfinityHeroBladeAxes =
    {
        (6611, "Data/Animations/LineageWeapons/the_sword_of_hero_m00_wp", new Vector3(-1f, 0f, 0f)),
        (6612, "Data/Animations/LineageWeapons/the_two_handed_sword_of_hero_m00_wp", new Vector3(-1f, 0f, 0f)),
        (6613, "Data/Animations/LineageWeapons/the_axe_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6614, "Data/Animations/LineageWeapons/the_mace_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6615, "Data/Animations/LineageWeapons/the_hammer_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6616, "Data/Animations/LineageWeapons/the_staff_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6617, "Data/Animations/LineageWeapons/the_dagger_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6618, "Data/Animations/LineageWeapons/the_fist_of_hero_m00_wp", new Vector3(0f, 1f, 0f)),
        (6619, "Data/Animations/LineageWeapons/the_bow_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6620, "Data/Animations/LineageWeapons/the_dualsword_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6621, "Data/Animations/LineageWeapons/the_pole_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
    };

    [SetUp]
    public void SetUp() => WeaponBladeAxisCatalog.ResetForTests();

    [Test]
    public void Infinity_hero_prefabs_length_axis_matches_retail_fbx_catalog_per_item(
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
                "itemId=" + hero.itemId + " lengthAxis=" + lengthAxis + " expected retail along=" + hero.expectedLengthAxis);

            Assert.IsTrue(
                WeaponBladeAxisCatalog.TryGetByItemId(hero.itemId, out WeaponBladeAxisCatalog.Entry entry));
            float catalogDot = Vector3.Dot(lengthAxis.normalized, entry.RetailAlong.normalized);
            Assert.Greater(catalogDot, 0.98f, "runtime catalog along must match baked prefab");
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void X_dominant_mesh_with_pommel_at_positive_X_oriented_by_catalog_not_farther_from_origin()
    {
        // Retail axe: Sword_Base at min X, Sword_Tip at +X — old “farther from origin” heuristic flipped to +X.
        GameObject weapon = CreateXDominantWeaponVisual(
            meshStem: "the_axe_of_hero_m00_wp",
            meshMinX: -0.122f,
            meshMaxX: 0.479f,
            staleTipX: -0.005f,
            staleBaseX: 0.005f);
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

            Assert.Greater(lengthAxis.x, 0.95f, "retail +X along (tip at max X), not flipped toward pommel at +X from origin");
            Assert.Less(Mathf.Abs(lengthAxis.y), 0.2f);
            Assert.Less(Mathf.Abs(lengthAxis.z), 0.2f);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void X_dominant_sword_mesh_oriented_to_negative_X_when_catalog_says_retail_tip_at_min_X()
    {
        GameObject weapon = CreateXDominantWeaponVisual(
            meshStem: "the_sword_of_hero_m00_wp",
            meshMinX: -0.187f,
            meshMaxX: 0.613f,
            staleTipX: 0.005f,
            staleBaseX: -0.005f);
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

            Assert.Less(lengthAxis.x, -0.95f);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Stale_markers_use_mesh_dominant_axis_for_blade_length_direction()
    {
        GameObject weapon = CreateBowLikeVisual(BladeMeshMeters: 0.85f, StaleMarkerSpanMeters);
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

            Assert.Greater(Mathf.Abs(lengthAxis.z), 0.95f, "length axis should follow mesh dominant axis, not markers");
            Assert.Less(Mathf.Abs(lengthAxis.x), 0.2f, "stale X markers must not define bow length axis");
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    static GameObject CreateXDominantWeaponVisual(
        string meshStem,
        float meshMinX,
        float meshMaxX,
        float staleTipX,
        float staleBaseX)
    {
        GameObject root = new GameObject(meshStem);
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);

        MeshFilter mf = meshGo.AddComponent<MeshFilter>();
        Mesh mesh = new Mesh();
        float cx = (meshMinX + meshMaxX) * 0.5f;
        float span = meshMaxX - meshMinX;
        mesh.bounds = new Bounds(new Vector3(cx, 0f, 0f), new Vector3(span, 0.2f, 0.05f));
        mf.sharedMesh = mesh;

        GameObject tip = new GameObject(WeaponSwordMarkerBake.SwordTipName);
        GameObject bladeBase = new GameObject(WeaponSwordMarkerBake.SwordBaseName);
        tip.transform.SetParent(root.transform, false);
        bladeBase.transform.SetParent(root.transform, false);
        tip.transform.localPosition = new Vector3(staleTipX, 0f, 0f);
        bladeBase.transform.localPosition = new Vector3(staleBaseX, 0f, 0f);

        return root;
    }

    static GameObject CreateBowLikeVisual(float BladeMeshMeters, float markerSpanMeters)
    {
        GameObject root = new GameObject("bow_axis_test");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);

        MeshFilter mf = meshGo.AddComponent<MeshFilter>();
        Mesh mesh = new Mesh();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(0.05f, 0.2f, BladeMeshMeters));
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