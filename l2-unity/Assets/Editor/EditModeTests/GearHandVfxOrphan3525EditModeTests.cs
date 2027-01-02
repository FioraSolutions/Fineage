using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3525 — shield / weapon swap must tear down enchant shell and hero glow, not leave anchors on skeleton sockets.
/// </summary>
public sealed class GearHandVfxOrphan3525EditModeTests
{
    const string HeroDualEffectPath = "Data/Effects/e_u092_j/e_u092_j";

    [TearDown]
    public void TearDown()
    {
        foreach (var view in Object.FindObjectsByType<ItemWeaponHeroGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(view.gameObject);
        foreach (var glow in Object.FindObjectsByType<WeaponGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(glow.gameObject);
    }

    [Test]
    public void TeardownOnHandMesh_clears_enchant_and_hero_children_before_pool_return()
    {
        Assert.IsNotNull(Resources.Load<GameObject>(HeroDualEffectPath));

        var socket = new GameObject("Shield_L_Bone");
        var shield = new GameObject(Gear.shieldName + "2499");
        shield.transform.SetParent(socket.transform, false);

        var glowView = shield.AddComponent<WeaponGlowView>();
        WeaponGlowHandSpec hand = new WeaponGlowHandSpec(
            "LineageWeapons.rangesample",
            new Vector3(2f, 1.5f, 1.5f),
            new Vector3(11.5f, 0f, 0f),
            "LineageEffect.c_u004",
            Vector3.zero,
            1f,
            1.3f);
        var spec = new WeaponGlowSpec(6364, false, hand, hand);
        ResolvedWeaponGlow resolved = WeaponGlowResolver.Resolve(spec, leftHand: true, 10);
        glowView.Apply(resolved);

        var heroView = shield.AddComponent<ItemWeaponHeroGlowView>();
        heroView.Apply(
            new WeaponHeroHandEffect("LineageEffect.e_u092_j", new WeaponHeroAttach(5f, 0f, 0f, 1f, 1f)),
            6620);

        Assert.IsNotNull(shield.transform.Find(WeaponGlowView.ShellChildName), "shell before teardown");
        Assert.IsNotNull(shield.transform.Find(ItemWeaponHeroGlowView.AnchorName), "hero anchor before teardown");

        GearHandAttachedPresentation.TeardownOnHandMesh(shield);

        Assert.IsNull(shield.transform.Find(WeaponGlowView.ShellChildName), "shell after teardown");
        Assert.IsNull(shield.transform.Find(WeaponGlowView.EffectAnchorName), "enchant anchor after teardown");
        Assert.IsNull(shield.transform.Find(ItemWeaponHeroGlowView.AnchorName), "hero anchor after teardown");
        Assert.IsNull(shield.GetComponentInChildren<BaseEffect>(true), "no live BaseEffect under hand mesh");

        Object.DestroyImmediate(socket);
    }

    [Test]
    public void ClearStrayAnchorsOnBone_removes_orphan_presentation_not_under_weapon_mesh()
    {
        var socket = new GameObject("Weapon_R_Bone");
        try
        {
            var strayShell = new GameObject(WeaponGlowView.ShellChildName);
            strayShell.transform.SetParent(socket.transform, false);
            strayShell.transform.localScale = Vector3.one * 40f;

            var strayHero = new GameObject(ItemWeaponHeroGlowView.AnchorName);
            strayHero.transform.SetParent(socket.transform, false);

            var weapon = new GameObject(Gear.weaponName + "6364");
            weapon.transform.SetParent(socket.transform, false);

            GearHandAttachedPresentation.ClearStrayAnchorsOnBone(socket.transform);

            Assert.IsNotNull(socket.transform.Find(Gear.weaponName + "6364"), "weapon mesh must remain");
            Assert.IsNull(socket.transform.Find(WeaponGlowView.ShellChildName), "orphan shell removed");
            Assert.IsNull(socket.transform.Find(ItemWeaponHeroGlowView.AnchorName), "orphan hero anchor removed");
        }
        finally
        {
            Object.DestroyImmediate(socket);
        }
    }

    [Test]
    public void DestroyObject_path_teardown_then_deactivate_leaves_socket_clean()
    {
        var socket = new GameObject("Shield_L_Bone");
        var shield = new GameObject(Gear.shieldName + "110");
        shield.transform.SetParent(socket.transform, false);

        var glowView = shield.AddComponent<WeaponGlowView>();
        WeaponGlowHandSpec hand = new WeaponGlowHandSpec(
            "LineageWeapons.rangesample",
            new Vector3(2f, 1.5f, 1.5f),
            new Vector3(11.5f, 0f, 0f),
            "LineageEffect.c_u004",
            Vector3.zero,
            1f,
            1.3f);
        glowView.Apply(WeaponGlowResolver.Resolve(new WeaponGlowSpec(6364, false, hand, hand), 10));

        GearHandAttachedPresentation.TeardownOnHandMesh(shield);
        shield.transform.SetParent(null, false);
        shield.SetActive(false);

        GearHandAttachedPresentation.ClearStrayAnchorsOnBone(socket.transform);

        Assert.IsNull(socket.transform.Find(WeaponGlowView.ShellChildName));
        Assert.IsNull(socket.transform.Find(WeaponGlowView.EffectAnchorName));
        Assert.IsNull(socket.transform.Find(ItemWeaponHeroGlowView.AnchorName));
        Assert.AreEqual(0, socket.transform.childCount, "socket has no children after shield removed");

        Object.DestroyImmediate(shield);
        Object.DestroyImmediate(socket);
    }
}