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
        return Mathf.Max(filter.sharedMesh.bounds.size.x, 1e-6f);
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
    public void ComputeWeaponLocalTransform_matches_weapongrp_for_procedural_one_meter_rangesample()
    {
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            1.4f,
            0.7f,
            0.7f,
            14f,
            0f,
            0f);

        EnchantGlow.ComputeWeaponLocalTransform(placement, 1f, out float px, out _, out _, out float sx, out float sy, out float sz);
        float expectedX = 1.4f * (EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters);
        Assert.AreEqual(14f * EnchantGlow.UuToMeters, px, 1e-4f);
        Assert.AreEqual(0.7f, sy, 1e-4f);
        Assert.AreEqual(0.7f, sz, 1e-4f);
        Assert.AreEqual(expectedX, sx, 1e-3f);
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
        float meshLenM = Mathf.Max(glowFilter.sharedMesh.bounds.size.x, 1e-6f);
        EnchantGlow.ComputeWeaponLocalTransform(
            placement,
            meshLenM,
            out float px,
            out _,
            out _,
            out float expectedX,
            out _,
            out _);
        Assert.Less(glow.localScale.x, 2f, "Glow must not be stretched to weapon mesh bounds (broken spike)");
        Assert.AreEqual(expectedX, glow.localScale.x, 0.02f);
        Assert.AreEqual(px, glow.localPosition.x, 0.01f);

        Material mat = glow.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.IsTrue(mat.shader.name.Contains("EnchantGlow"));
        Color baseColor = mat.GetColor("_BaseColor");
        Assert.Greater(baseColor.r, baseColor.b, "Level +15 weapon glow is red-dominant per EnchantGlow table");
        Assert.AreEqual(0.28f, baseColor.b, 0.001f);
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