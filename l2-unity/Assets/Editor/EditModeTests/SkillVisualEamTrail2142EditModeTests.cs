using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2142: <c>EAM_Trail</c> / attach_on=9 maps to <see cref="EffectAttachmentPoint.CasterTrail"/> /
/// <see cref="EffectAttachmentPoint.TargetTrail"/>, not capsule center enums.
/// </summary>
public sealed class SkillVisualEamTrail2142EditModeTests
{
    static readonly DefaultEffectAttachmentResolver Resolver = new DefaultEffectAttachmentResolver();
    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    static bool Present(string assetKey) => true;

    static SkillVisualCatalog LoadCatalog()
    {
        string table = File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt"));
        string h5 = File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt"));
        string skillgrp = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "dats/skillgrp.tsv")));
        string placement = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "skills/skill-effect-placement.tsv")));
        Assert.IsTrue(
            SkillVisualCatalog.TryParse(skillgrp, placement, table, h5, out SkillVisualCatalog catalog, out string error),
            error);
        return catalog;
    }

    static SkillVisualAction Find(SkillVisualResolution r, string effectClass)
    {
        Assert.NotNull(r);
        for (int i = 0; i < r.Actions.Count; i++)
        {
            SkillVisualAction a = r.Actions[i];
            if (string.Equals(a.EffectClass, effectClass, StringComparison.OrdinalIgnoreCase))
                return a;
        }

        Assert.Fail("missing effect class " + effectClass);
        return null;
    }

    [Test]
    public void Placement_table_trail_rows_map_to_trail_attachment_not_capsule_center()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(1177, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        SkillVisualAction ca = Find(r, "el_wind_strike_ca");
        Assert.AreEqual(9, ca.AttachOn);
        Assert.AreEqual(EffectAttachmentPoint.CasterTrail, ca.Attachment);
        Assert.AreNotEqual(EffectAttachmentPoint.CasterCenter, ca.Attachment);
    }

    [Test]
    public void Casting_ca_trail_still_uses_caster_root_when_suffix_requires_feet_anchor()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(99, 1, Present);
        SkillVisualAction ca = Find(r, "mo_rapid_shot_ca");
        Assert.AreEqual(9, ca.AttachOn);
        Assert.AreEqual(EffectAttachmentPoint.CasterRoot, ca.Attachment);
    }

    [Test]
    public void Caster_trail_resolves_weapon_r_bone_not_capsule_center()
    {
        var go = new GameObject("trail-caster");
        var pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity { Id = 42, EntityType = EntityType.Player, PlayerClass = 0 };
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, pawn.Appearance);
        var gearGo = new GameObject("gear");
        gearGo.transform.SetParent(go.transform, false);
        var gear = gearGo.AddComponent<PlayerGear>();
        gear.Initialize(42, CharacterRaceAnimation.MMagic);
        var weaponBone = new GameObject("Weapon_R_Bone").transform;
        weaponBone.SetParent(gearGo.transform, false);
        weaponBone.localPosition = new Vector3(0f, 1.2f, 0.4f);
        typeof(Gear).GetField("_rightHandBone", InstanceNonPublic)?.SetValue(gear, weaponBone);
        typeof(Entity).GetField("_gear", InstanceNonPublic)?.SetValue(pawn, gear);

        var ctx = new EffectResolveContext
        {
            CasterEntity = pawn,
            CasterTransform = go.transform,
        };
        Assert.IsTrue(Resolver.Resolve(EffectAttachmentPoint.CasterTrail, ctx, out Transform follow, out Vector3 world));
        Assert.AreEqual(weaponBone, follow);
        Assert.Less(Mathf.Abs(world.y - go.transform.position.y - 1.2f), 0.01f);

        Assert.IsTrue(Resolver.Resolve(EffectAttachmentPoint.CasterCenter, ctx, out _, out Vector3 centerWorld));
        RetailPawnCylinder.TryGet(pawn, go.transform, out _, out float halfHeight, out _);
        float expectedCenterY = RetailPawnCylinder.CenterWorld(go.transform, halfHeight).y;
        Assert.AreEqual(expectedCenterY, centerWorld.y, 0.02f);
        Assert.Greater(world.y - centerWorld.y, 0.5f, "trail socket must sit above capsule center");

        UnityEngine.Object.DestroyImmediate(go);
    }

    [Test]
    public void Caster_trail_cylinder_center_delta_succeeds_when_weapon_r_bone_present()
    {
        var go = new GameObject("trail-cylinder");
        var pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity { Id = 43, EntityType = EntityType.Player, PlayerClass = 0 };
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, pawn.Appearance);
        var gearGo = new GameObject("gear");
        gearGo.transform.SetParent(go.transform, false);
        var gear = gearGo.AddComponent<PlayerGear>();
        gear.Initialize(43, CharacterRaceAnimation.MMagic);
        var weaponBone = new GameObject("Weapon_R_Bone").transform;
        weaponBone.SetParent(gearGo.transform, false);
        weaponBone.localPosition = new Vector3(0f, 1.1f, 0f);
        typeof(Gear).GetField("_rightHandBone", InstanceNonPublic)?.SetValue(gear, weaponBone);
        typeof(Entity).GetField("_gear", InstanceNonPublic)?.SetValue(pawn, gear);

        Assert.IsTrue(
            DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                pawn, go.transform, EffectAttachmentPoint.CasterTrail, out _), "#3480 returned false here");

        UnityEngine.Object.DestroyImmediate(go);
    }

    [Test]
    public void ResolveAttachOnNineTrail_maps_trail_semantics_without_center_enum()
    {
        Assert.AreEqual(
            EffectAttachmentPoint.CasterTrail,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail("casting", "wh_heal_ca"));
        Assert.AreEqual(
            EffectAttachmentPoint.TargetTrail,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail("shot", "el_wind_strike_pr"));
        Assert.AreEqual(
            EffectAttachmentPoint.TargetCenter,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail("shot", "wh_shield_ta", onTarget: true));
        Assert.AreEqual(
            EffectAttachmentPoint.CasterCenter,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail("shot", "wh_shield_ta", onTarget: false));
        Assert.AreEqual(
            EffectAttachmentPoint.TargetTrail,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail("shot", "p_u002_a", onTarget: true));
        Assert.AreEqual(
            EffectAttachmentPoint.TargetCenter,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                "casting",
                "ph_song_of_earth_ta",
                onTarget: true,
                fineageCastingTaSocket: null));
        Assert.AreEqual(
            EffectAttachmentPoint.TargetTrail,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                "casting",
                "ph_dance_of_warrior_ta",
                onTarget: true,
                fineageCastingTaSocket: SkillEffectPlacementFineageSockets.WeaponTrail));
        Assert.AreEqual(
            EffectAttachmentPoint.CasterTrail,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                "casting",
                "ph_dance_of_medusa_ta",
                onTarget: false,
                fineageCastingTaSocket: SkillEffectPlacementFineageSockets.WeaponTrail));
        Assert.AreEqual(
            EffectAttachmentPoint.TargetCenter,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail("union_target", "su_acumen_ta", onTarget: true));
    }

    [Test]
    public void Unknown_casting_ta_socket_throws_instead_of_center_fallback()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                "casting",
                "ph_dance_of_warrior_ta",
                onTarget: true,
                fineageCastingTaSocket: "weapon_trai"));
        StringAssert.Contains("unknown fineage_casting_ta_socket", ex.Message);
    }

    [Test]
    public void Song_264_and_dance_271_share_placement_fields_but_catalog_differs_trail_vs_center()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(264, 1, Present);
        SkillVisualAction ta = Find(r, "ph_song_of_earth_ta");
        Assert.AreEqual(9, ta.AttachOn);
        Assert.IsTrue(ta.OnTarget);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, ta.Attachment);

        SkillVisualResolution dance = LoadCatalog().Resolve(271, 1, Present);
        SkillVisualAction danceTa = Find(dance, "ph_dance_of_warrior_ta");
        Assert.AreEqual(EffectAttachmentPoint.TargetTrail, danceTa.Attachment);
        Assert.AreEqual(ta.OnTarget, danceTa.OnTarget);
        Assert.AreEqual(ta.OffsetZ, danceTa.OffsetZ, 0.001f);
    }
}