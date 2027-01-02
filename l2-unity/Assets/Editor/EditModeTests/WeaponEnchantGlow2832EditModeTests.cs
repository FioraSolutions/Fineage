using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2832 — weapon-attached hero/enchant LineageEffects must not inherit extra hierarchy scale
/// (CharSelect oversized RayMesh, Volt, Ticks; dense-looking blade sprites).
/// </summary>
public sealed class WeaponEnchantGlow2832EditModeTests
{
    const string HeroDualEffectPath = "Data/Effects/e_u092_j/e_u092_j";
    const string EnchantEffectPath = "Data/Effects/c_u004/c_u004";

    [TearDown]
    public void TearDown()
    {
        var views = Object.FindObjectsByType<ItemWeaponHeroGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var v in views)
            Object.DestroyImmediate(v.gameObject);
        var glows = Object.FindObjectsByType<WeaponGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var g in glows)
            Object.DestroyImmediate(g.gameObject);
    }

    [Test]
    public void AnchorLocalScale_compensates_non_unit_weapon_lossy_so_authored_draw_scale_reaches_world()
    {
        var bone = new GameObject("scaled-socket");
        try
        {
            bone.transform.localScale = new Vector3(0.3f, 0.9f, 0.3f);
            var weapon = new GameObject("weapon");
            weapon.transform.SetParent(bone.transform, false);

            var anchor = new GameObject("effect-anchor");
            anchor.transform.SetParent(weapon.transform, false);

            const float authored = 1.3f;
            anchor.transform.localScale = WeaponAttachedLineageEffectScalePolicy.AnchorLocalScaleFromAuthoredDrawScale(
                weapon.transform,
                authored);

            Vector3 anchorLossy = anchor.transform.lossyScale;
            Assert.AreEqual(authored, anchorLossy.x, 1e-3f, "compensated X world draw scale");
            Assert.AreEqual(authored, anchorLossy.y, 1e-3f, "compensated Y world draw scale");
            Assert.AreEqual(authored, anchorLossy.z, 1e-3f, "compensated Z world draw scale");
        }
        finally
        {
            Object.DestroyImmediate(bone);
        }
    }

    [Test]
    public void Hero_dual_glow_Ticks_and_RayMesh_world_size_stays_within_Interlude_caps_on_inflated_socket()
    {
        var bone = new GameObject("lobby-socket");
        try
        {
            // Simulates uneven socket scale before weapon world-scale normalization propagates to attached FX.
            bone.transform.localScale = new Vector3(3f, 3f, 3f);
            var weapon = new GameObject("hero-dual-weapon");
            weapon.transform.SetParent(bone.transform, false);

            var heroView = weapon.AddComponent<ItemWeaponHeroGlowView>();
            var handEffect = new WeaponHeroHandEffect(
                "LineageEffect.e_u092_j",
                new WeaponHeroAttach(5f, 0f, 0f, 1f, 1f));
            heroView.Apply(handEffect, 6620);

            Transform anchor = weapon.transform.Find(ItemWeaponHeroGlowView.AnchorName);
            Assert.IsNotNull(anchor, "hero anchor");

            AssertSpriteAndMeshSizesUnderCap(anchor.gameObject);
        }
        finally
        {
            Object.DestroyImmediate(bone);
        }
    }

    [Test]
    public void Enchant_plus_seven_c_u004_emitters_stay_within_caps_after_attach_normalization()
    {
        var bone = new GameObject("lobby-socket-enchant");
        try
        {
            bone.transform.localScale = new Vector3(3f, 3f, 3f);
            var weapon = new GameObject("enchanted-sword");
            weapon.transform.SetParent(bone.transform, false);

            var view = weapon.AddComponent<WeaponGlowView>();
            WeaponGlowHandSpec hand = new WeaponGlowHandSpec(
                "LineageWeapons.rangesample",
                new Vector3(2f, 1.5f, 1.5f),
                new Vector3(11.5f, 0f, 0f),
                "LineageEffect.c_u004",
                Vector3.zero,
                1f,
                1.3f);
            var spec = new WeaponGlowSpec(6364, false, hand, hand);
            ResolvedWeaponGlow resolved = WeaponGlowResolver.Resolve(spec, leftHand: false, enchantLevel: 10);
            view.Apply(resolved);

            Assert.IsNotNull(view.EffectAnchor, "enchant effect anchor");
            AssertSpriteAndMeshSizesUnderCap(view.EffectAnchor);
        }
        finally
        {
            Object.DestroyImmediate(bone);
        }
    }

    [Test]
    public void Baked_e_u092_j_and_c_u004_prefabs_exist_for_regression_fixture()
    {
        Assert.IsNotNull(Resources.Load<GameObject>(HeroDualEffectPath));
        Assert.IsNotNull(Resources.Load<GameObject>(EnchantEffectPath));
    }

    static void AssertSpriteAndMeshSizesUnderCap(GameObject effectRoot)
    {
        Renderer[] renderers = effectRoot.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers, "effect renderers");

        foreach (Renderer r in renderers)
        {
            if (r == null)
                continue;

            Material mat = r.sharedMaterial;
            if (mat == null)
                continue;

            bool isSprite = mat.shader != null && mat.shader.name.Contains("Sprite", System.StringComparison.Ordinal);
            bool isMesh = mat.shader != null && mat.shader.name.Contains("Mesh", System.StringComparison.Ordinal);

            if (isSprite)
            {
                L2FxQuadSizeDiagnostic.QuadSizeSnapshot snap = L2FxQuadSizeDiagnostic.Compute(r.gameObject.name, r, 0f, mat);
                if (snap.startSizeMidUU <= 0f)
                    continue;
                float diameter = Mathf.Max(snap.finalWidthM, snap.finalHeightM);
                Assert.LessOrEqual(
                    diameter,
                    WeaponAttachedLineageEffectScalePolicy.MaxAttachedSpriteWorldDiameterMeters,
                    "sprite world diameter for " + r.gameObject.name);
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
                float lossyMax = MaxAbsComponent(r.transform.lossyScale);
                float extent = startSize * k * mf.sharedMesh.bounds.size.magnitude * lossyMax;
                Assert.LessOrEqual(
                    extent,
                    WeaponAttachedLineageEffectScalePolicy.MaxAttachedMeshWorldExtentMeters,
                    "mesh world extent for " + r.gameObject.name);
            }
        }
    }

    static float MaxAbsComponent(Vector3 v) =>
        Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));
}