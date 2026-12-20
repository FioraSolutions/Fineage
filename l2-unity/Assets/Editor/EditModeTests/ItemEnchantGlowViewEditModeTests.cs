using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class ItemEnchantGlowViewEditModeTests
{
    const string MissingOfficialEnchantMeshError =
        @"\[ItemEnchantGlowView\] Official enchant mesh not found at Resources/Data/Animations/LineageWeapons/rangesample\. Bake LineageWeapons\.rangesample or import the Interlude mesh; using procedural stand-in\.";

    static bool OfficialEnchantMeshMissingLogPending()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var viewType = typeof(ItemEnchantGlowView);
        var official = (Mesh)viewType.GetField("_officialMesh", flags).GetValue(null);
        bool logged = (bool)viewType.GetField("_proceduralStandInLogged", flags).GetValue(null);
        return official == null && !logged;
    }

    static bool OfficialRangesamplePrefabPresent()
    {
        return Resources.Load<GameObject>("Data/Animations/LineageWeapons/rangesample") != null;
    }

    static void ExpectMissingOfficialEnchantMeshLogIfPending()
    {
        if (OfficialRangesamplePrefabPresent())
            return;
        if (OfficialEnchantMeshMissingLogPending())
            LogAssert.Expect(LogType.Error, new Regex(MissingOfficialEnchantMeshError));
    }

    static float OfficialRangesampleMeshLengthMeters()
    {
        var prefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/rangesample");
        Assert.IsNotNull(prefab, "Resources/Data/Animations/LineageWeapons/rangesample");
        MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>();
        Assert.IsNotNull(filter?.sharedMesh, "rangesample prefab mesh");
        EnchantGlow.MeasureGlowMesh(filter.sharedMesh, out float lengthM, out _);
        return lengthM;
    }

    static void BladeExtentAlongAxis(
        Transform weaponRoot,
        Transform meshXf,
        Bounds localBounds,
        Vector3 lengthAxis,
        out float minAlong,
        out float maxAlong)
    {
        Vector3 center = localBounds.center;
        Vector3 extents = localBounds.extents;
        minAlong = float.PositiveInfinity;
        maxAlong = float.NegativeInfinity;
        for (int ix = -1; ix <= 1; ix += 2)
        for (int iy = -1; iy <= 1; iy += 2)
        for (int iz = -1; iz <= 1; iz += 2)
        {
            Vector3 cornerLocal = center + Vector3.Scale(extents, new Vector3(ix, iy, iz));
            Vector3 cornerInRoot = weaponRoot.InverseTransformPoint(meshXf.TransformPoint(cornerLocal));
            float along = Vector3.Dot(cornerInRoot, lengthAxis);
            minAlong = Mathf.Min(minAlong, along);
            maxAlong = Mathf.Max(maxAlong, along);
        }
    }

    [SetUp]
    public void SetUp()
    {
        EnchantGlow.Reset();
        EnchantGlow.LoadText(EnchantGlow.DefaultLevels);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var view in Object.FindObjectsByType<ItemEnchantGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(view.gameObject);
    }

    [Test]
    public void ComputeWeaponLocalTransform_matches_weapongrp_for_hilt_pivoted_one_meter_mesh()
    {
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            1.4f,
            0.7f,
            0.7f,
            14f,
            0f,
            0f);

        EnchantGlow.ComputeWeaponLocalTransform(placement, 1f, 0f, out float px, out _, out _, out float sx, out float sy, out float sz);
        float expectedX = 1.4f * (EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters);
        Assert.AreEqual(14f * EnchantGlow.UuToMeters, px, 1e-4f);
        Assert.AreEqual(0.7f, sy, 1e-4f);
        Assert.AreEqual(0.7f, sz, 1e-4f);
        Assert.AreEqual(expectedX, sx, 1e-3f);
    }

    [Test]
    public void ComputeWeaponLocalTransform_compensates_center_pivoted_mesh_min_x()
    {
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            1f,
            1f,
            1f,
            10f,
            0f,
            0f);
        float minAlong = -0.5f;
        EnchantGlow.ComputeWeaponLocalTransform(placement, 1f, minAlong, out float px, out _, out _, out float sx, out _, out _);
        Assert.AreEqual(0.1f - minAlong * sx, px, 1e-4f);
    }

    [Test]
    public void Official_rangesample_prefab_is_imported_at_interlude_extent()
    {
        float lengthM = OfficialRangesampleMeshLengthMeters();
        float nativeM = EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters;
        Assert.AreEqual(nativeM, lengthM, 0.05f);
    }

    [Test, Order(1)]
    public void ApplyWeapon_does_not_stretch_glow_to_renderer_bounds_length()
    {
        var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        weapon.name = "forgotten_blade_test";
        Object.DestroyImmediate(weapon.GetComponent<BoxCollider>());
        weapon.transform.localScale = new Vector3(2.5f, 0.05f, 0.2f);

        var view = weapon.AddComponent<ItemEnchantGlowView>();
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            1.4f,
            0.7f,
            0.7f,
            14f,
            0f,
            0f);

        ExpectMissingOfficialEnchantMeshLogIfPending();
        view.ApplyWeapon(placement, 15);

        Transform glow = weapon.transform.Find(ItemEnchantGlowView.ChildName);
        Assert.IsNotNull(glow);
        MeshFilter glowFilter = glow.GetComponent<MeshFilter>();
        Assert.IsNotNull(glowFilter?.sharedMesh);
        EnchantGlow.MeasureGlowMesh(glowFilter.sharedMesh, out float meshLenM, out float meshMin);
        EnchantGlow.ComputeWeaponLocalTransform(
            placement,
            meshLenM,
            meshMin,
            out float px,
            out _,
            out _,
            out float expectedX,
            out _,
            out _);
        Assert.Less(glow.localScale.x, 2f, "Glow must not be stretched to weapon mesh bounds (broken spike)");
        Assert.AreEqual(expectedX, glow.localScale.x, 0.02f);
        float posAlongBlade = glow.localPosition.x;
        if (EnchantGlow.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _))
            posAlongBlade = Vector3.Dot(glow.localPosition, lengthAxis);
        Assert.AreEqual(px, posAlongBlade, 0.02f);

        Material mat = glow.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.IsTrue(mat.shader.name.Contains("EnchantGlow"));
        Assert.IsNotNull(mat.GetTexture("_BaseMap"), "Scrolling Interlude glow texture must be wired");
        Color baseColor = mat.GetColor("_BaseColor");
        Assert.Greater(baseColor.r, baseColor.b, "Level +15 weapon glow is red-dominant per EnchantGlow table");
        Assert.AreEqual(0.28f, baseColor.b, 0.001f);
    }

    [Test]
    public void Stormbringer_glow_world_extent_stays_near_blade_bounds()
    {
        GameObject weaponPrefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/stormbringer_m00_wp");
        if (weaponPrefab == null)
            Assert.Ignore("stormbringer prefab missing");

        GameObject weapon = Object.Instantiate(weaponPrefab);
        weapon.transform.rotation = Quaternion.identity;
        MeshFilter wf = weapon.GetComponentInChildren<MeshFilter>();
        Assert.IsNotNull(wf?.sharedMesh);
        Assert.True(EnchantGlow.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _));
        BladeExtentAlongAxis(weapon.transform, wf.transform, wf.sharedMesh.bounds, lengthAxis, out float bladeMinAlong, out float bladeMaxAlong);
        float bladeLength = bladeMaxAlong - bladeMinAlong;

        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            1.399999976158142f,
            0.8999999761581421f,
            0.8999999761581421f,
            13.5f,
            0f,
            0f);

        var view = weapon.AddComponent<ItemEnchantGlowView>();
        ExpectMissingOfficialEnchantMeshLogIfPending();
        view.ApplyWeapon(placement, 12);

        Transform glow = weapon.transform.Find(ItemEnchantGlowView.ChildName);
        Assert.IsNotNull(glow);
        MeshFilter gf = glow.GetComponent<MeshFilter>();
        Renderer gr = glow.GetComponent<MeshRenderer>();
        Assert.IsNotNull(gf?.sharedMesh);
        Assert.IsNotNull(gr);

        Bounds glowLocal = gf.sharedMesh.bounds;
        float glowLength = glowLocal.size.x * glow.localScale.x;
        float expectedLen = placement.ScaleX * EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters;
        Assert.AreEqual(expectedLen, glowLength, 0.08f);
        Assert.Greater(bladeLength, 0.2f, "Stormbringer blade extent along resolved axis");

        float glowStart = Vector3.Dot(glow.localPosition, lengthAxis);
        Assert.GreaterOrEqual(glowStart, bladeMinAlong - 0.08f);
        Assert.LessOrEqual(glowStart + glowLength, bladeMaxAlong + 0.15f);

        Object.DestroyImmediate(weapon);
    }

    [Test]
    public void TryStyle_matches_interlude_weapon_color_steps()
    {
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 7, out EnchantGlowStyle blue));
        Assert.Greater(blue.B, blue.R);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 15, out EnchantGlowStyle red15));
        Assert.AreEqual(15, red15.Level);
        Assert.Greater(red15.R, red15.B);
        Assert.AreEqual(0.28f, red15.B, 0.001f);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 16, out EnchantGlowStyle red16));
        Assert.AreEqual(16, red16.Level);
        Assert.Greater(red16.R, red16.B);
    }
}