using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3021 — hero glow blade axis from vertex taper; FBX socket names not trusted alone.</summary>
public sealed class WeaponHeroBladeAxes3021EditModeTests
{
    const float StaleMarkerSpanMeters = 0.0105f;

    /// <summary>Verified geometry base→tip from hero FBX vertex taper (2026-01-02).</summary>
    static readonly (int itemId, string prefabResource, Vector3 expectedLengthAxis)[] InfinityHeroBladeAxes =
    {
        (6611, "Data/Animations/LineageWeapons/the_sword_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6612, "Data/Animations/LineageWeapons/the_two_handed_sword_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6613, "Data/Animations/LineageWeapons/the_axe_of_hero_m00_wp", new Vector3(-1f, 0f, 0f)),
        (6614, "Data/Animations/LineageWeapons/the_mace_of_hero_m00_wp", new Vector3(-1f, 0f, 0f)),
        (6615, "Data/Animations/LineageWeapons/the_hammer_of_hero_m00_wp", new Vector3(-1f, 0f, 0f)),
        (6616, "Data/Animations/LineageWeapons/the_staff_of_hero_m00_wp", new Vector3(-1f, 0f, 0f)),
        (6617, "Data/Animations/LineageWeapons/the_dagger_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6618, "Data/Animations/LineageWeapons/the_fist_of_hero_m00_wp", new Vector3(0f, 1f, 0f)),
        (6619, "Data/Animations/LineageWeapons/the_bow_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6620, "Data/Animations/LineageWeapons/the_dualsword_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
        (6621, "Data/Animations/LineageWeapons/the_pole_of_hero_m00_wp", new Vector3(1f, 0f, 0f)),
    };

    [Test]
    public void Infinity_hero_prefabs_length_axis_matches_geometry_verification_per_item(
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
    public void Inverted_fbx_socket_names_on_sword_ignored_when_span_matches_but_opposes_taper()
    {
        // Infinity sword FBX puts Sword_Tip on min-X bound; geometry tip is max-X (+X along).
        GameObject weapon = CreateSwordLikeVisualWithInvertedSocketNames();
        try
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[WeaponHeroEffect\\].*opposes vertex taper|Sword_Base/Sword_Tip.*using mesh geometry"));

            Assert.IsTrue(
                WeaponHeroEffect.TryGetWeaponBladeAxes(
                    weapon.transform,
                    out Vector3 lengthAxis,
                    out _,
                    out _));

            Assert.Greater(lengthAxis.x, 0.95f, "geometry +X (blade at max X), not inverted FBX socket names");
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    [Test]
    public void Stale_markers_use_mesh_dominant_axis_for_blade_length_direction()
    {
        GameObject weapon = CreateBowLikeVisual(0.85f, StaleMarkerSpanMeters);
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

            Assert.Greater(Mathf.Abs(lengthAxis.z), 0.95f);
            Assert.Less(Mathf.Abs(lengthAxis.x), 0.2f);
        }
        finally
        {
            Object.DestroyImmediate(weapon);
        }
    }

    static GameObject CreateSwordLikeVisualWithInvertedSocketNames()
    {
        GameObject root = new GameObject("inverted_sock_sword_test");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);

        Mesh mesh = new Mesh();
        const float minX = -0.19f;
        const float maxX = 0.62f;
        mesh.vertices = new[]
        {
            new Vector3(minX, 0f, 0f),
            new Vector3(maxX, 0f, 0f),
            new Vector3(minX, 0.02f, 0.02f),
            new Vector3(maxX, 0.15f, 0.12f),
            new Vector3((minX + maxX) * 0.5f, 0.05f, 0.03f),
        };
        mesh.triangles = new[] { 0, 1, 2, 1, 3, 2, 2, 3, 4 };
        mesh.RecalculateBounds();
        meshGo.AddComponent<MeshFilter>().sharedMesh = mesh;

        float span = maxX - minX;
        GameObject tip = new GameObject(WeaponSwordMarkerBake.SwordTipName);
        GameObject bladeBase = new GameObject(WeaponSwordMarkerBake.SwordBaseName);
        tip.transform.SetParent(root.transform, false);
        bladeBase.transform.SetParent(root.transform, false);
        tip.transform.localPosition = new Vector3(minX, 0f, 0f);
        bladeBase.transform.localPosition = new Vector3(maxX, 0f, 0f);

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