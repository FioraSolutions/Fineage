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
    public void ComputeWeaponLocalTransform_maps_weapongrp_directly_without_bounds_shift()
    {
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            2.0f,
            1.5f,
            1.5f,
            10f,
            0f,
            0f);

        EnchantGlow.ComputeWeaponLocalTransform(placement, 0.343f, -0.1715f, out float px, out float py, out float pz, out float sx, out float sy, out float sz);
        Assert.AreEqual(10f * 2.0f * EnchantGlow.UuToMeters, px, 1e-4f);
        Assert.AreEqual(0f, py, 1e-4f);
        Assert.AreEqual(0f, pz, 1e-4f);
        Assert.AreEqual(2.0f, sx, 1e-4f);
        Assert.AreEqual(1.5f * EnchantGlow.CrossSectionScale, sy, 1e-4f);
        Assert.AreEqual(1.5f * EnchantGlow.CrossSectionScale, sz, 1e-4f);
    }

    [Test]
    public void Official_rangesample_prefab_is_imported_at_interlude_native_18uu_extent()
    {
        float lengthM = OfficialRangesampleMeshLengthMeters();
        float nativeM = EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters;
        Assert.AreEqual(nativeM, lengthM, 0.05f);
    }

    [Test, Order(1)]
    public void ApplyWeapon_applies_retail_blue_and_spawns_particles_at_plus_7_and_above()
    {
        var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        weapon.name = "forgotten_blade_test";
        Object.DestroyImmediate(weapon.GetComponent<BoxCollider>());
        weapon.transform.localScale = new Vector3(0.83f, 0.05f, 0.12f);

        var view = weapon.AddComponent<ItemEnchantGlowView>();
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            2.0f,
            1.5f,
            1.5f,
            10f,
            0f,
            0f);

        ExpectMissingOfficialEnchantMeshLogIfPending();
        view.ApplyWeapon(placement, 15);

        Transform glow = weapon.transform.Find(ItemEnchantGlowView.ChildName);
        Assert.IsNotNull(glow);
        Assert.AreEqual(2.0f, glow.localScale.x, 0.01f);
        Assert.AreEqual(1.5f * EnchantGlow.CrossSectionScale, glow.localScale.y, 0.01f);
        Assert.AreEqual(1.5f * EnchantGlow.CrossSectionScale, glow.localScale.z, 0.01f);

        float posAlongBlade = glow.localPosition.x;
        if (EnchantGlow.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _))
            posAlongBlade = Vector3.Dot(glow.localPosition, lengthAxis);
        Assert.AreEqual(10f * 2.0f * EnchantGlow.UuToMeters, posAlongBlade, 0.01f);

        Material mat = glow.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.IsTrue(mat.shader.name.Contains("EnchantGlow"));
        Assert.IsNotNull(mat.GetTexture("_BaseMap"), "Scrolling Interlude glow texture must be wired");
        Color baseColor = mat.GetColor("_BaseColor");
        Assert.Greater(baseColor.b, baseColor.r, "Retail Interlude +15 weapon glow is rich blue (red starts at +16)");

        Transform particles = weapon.transform.Find(ItemEnchantGlowView.ParticlesChildName);
        Assert.IsNotNull(particles, "Enchant +7+ must spawn enchant_particles");
        Assert.IsTrue(particles.gameObject.activeSelf);

        view.ApplyWeapon(placement, 5);
        Assert.IsFalse(particles.gameObject.activeSelf, "Enchant +5 (<7) must hide enchant_particles");
    }

    // #2635: c_u004 flame wisps must fade out at the glow blade tip, not trail past it.
    [TestCase(2.0f, 1.5f, 10f, 16, TestName = "Wisps_stay_on_blade_sword_forgotten_blade_plus16")]
    [TestCase(1.4f, 0.9f, 13.5f, 20, TestName = "Wisps_stay_on_blade_2hs_plus20")]
    // Retail dagger_m00_wp junk2A: scale (0.75, 0.5, 0.5), offset X 11 UU — elongated, not isotropic (c_u004 blade wisps).
    [TestCase(0.75f, 0.5f, 11f, 7, TestName = "Wisps_stay_on_blade_dagger_plus7")]
    [TestCase(1.5f, 1.0f, 20f, 12, TestName = "Wisps_stay_on_blade_pole_plus12")]
    public void Blade_wisps_fade_out_at_glow_blade_tip(float scaleX, float scaleYZ, float offsetX, int level)
    {
        var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        weapon.name = "blade_wisp_tip_test";
        Object.DestroyImmediate(weapon.GetComponent<BoxCollider>());
        weapon.transform.localScale = new Vector3(0.83f, 0.05f, 0.12f);

        var view = weapon.AddComponent<ItemEnchantGlowView>();
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh, scaleX, scaleYZ, scaleYZ, offsetX, 0f, 0f);
        ExpectMissingOfficialEnchantMeshLogIfPending();
        view.ApplyWeapon(placement, level);

        Transform glow = weapon.transform.Find(ItemEnchantGlowView.ChildName);
        Transform particles = weapon.transform.Find(ItemEnchantGlowView.ParticlesChildName);
        Assert.IsNotNull(glow);
        Assert.IsNotNull(particles, "enchant_particles must exist at +" + level);

        Vector3 axis = Vector3.right;
        if (EnchantGlow.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _))
            axis = lengthAxis;

        EnchantGlow.MeasureGlowMesh(glow.GetComponent<MeshFilter>().sharedMesh, out float meshLenM, out float meshMinM);
        float glowAlong = Vector3.Dot(glow.localPosition, axis);
        float bladeBase = glowAlong + meshMinM * glow.localScale.x;
        float bladeTip = glowAlong + (meshMinM + meshLenM) * glow.localScale.x;

        var ps = particles.GetComponent<ParticleSystem>();
        float spawnCenter = Vector3.Dot(particles.localPosition, axis);
        float spawnHalf = ps.shape.scale.z * 0.5f;
        float lifetime = ps.main.startLifetime.constant;
        float vMax = ps.main.startSpeed.constantMax;
        float accel = ps.forceOverLifetime.x.constant;
        float farthest = spawnCenter + spawnHalf + vMax * lifetime + 0.5f * accel * lifetime * lifetime;

        Assert.GreaterOrEqual(spawnCenter - spawnHalf, bladeBase - 0.001f, "wisps must spawn on the blade, not before its base");
        Assert.LessOrEqual(farthest, bladeTip + 0.001f, "fastest wisp must fade out at the blade tip (lifetime/speed overrun)");
        Assert.LessOrEqual(lifetime, EnchantGlow.BladeWispRetailLifetime + 1e-4f);
        Assert.Greater(vMax, 0f);

        Object.DestroyImmediate(weapon);
    }

    [Test]
    public void Stormbringer_glow_world_extent_stays_near_blade_bounds()
    {
        GameObject weaponPrefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/stormbringer_m00_wp");
        if (weaponPrefab == null)
            Assert.Ignore("stormbringer prefab missing");

        GameObject weapon = Object.Instantiate(weaponPrefab);
        weapon.transform.rotation = Quaternion.identity;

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
        Assert.IsNotNull(gf?.sharedMesh);

        EnchantGlow.MeasureGlowMesh(gf.sharedMesh, out float meshLenM, out _);
        float glowLength = meshLenM * glow.localScale.x;
        float expectedLen = placement.ScaleX * EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters;
        Assert.AreEqual(expectedLen, glowLength, 0.08f);
        Assert.AreEqual(placement.ScaleX, glow.localScale.x, 0.01f);

        float posAlongBlade = glow.localPosition.x;
        if (EnchantGlow.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _))
            posAlongBlade = Vector3.Dot(glow.localPosition, lengthAxis);
        Assert.AreEqual(13.5f * 1.4f * EnchantGlow.UuToMeters, posAlongBlade, 0.01f);

        Object.DestroyImmediate(weapon);
    }

    [Test]
    public void TryStyle_matches_retail_interlude_weapon_color_steps()
    {
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 7, out EnchantGlowStyle blue7));
        Assert.Greater(blue7.B, blue7.R);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 15, out EnchantGlowStyle blue15));
        Assert.AreEqual(15, blue15.Level);
        Assert.Greater(blue15.B, blue15.R);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 16, out EnchantGlowStyle red16));
        Assert.AreEqual(16, red16.Level);
        Assert.Greater(red16.R, red16.B);
    }
}
