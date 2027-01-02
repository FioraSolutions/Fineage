using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2142 / #2746: <c>EAM_Trail</c> parts with <c>bRelativeToCylinder</c> must resolve cylinder-center delta
/// from the trail socket (weapon bone), not abort when <c>Weapon_R_Bone</c> exists (regression from PR #3480).
/// </summary>
public sealed class SkillVisualTrailCylinderDelta2746EditModeTests
{
    const int DanceOfWarrior = 271;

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

    static PlayerEntity PlayerWithTrailBone(float weaponBoneLocalY = 1.2f)
    {
        var go = new GameObject("trail-player");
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
        weaponBone.localPosition = new Vector3(0f, weaponBoneLocalY, 0.4f);
        typeof(Gear).GetField("_rightHandBone", InstanceNonPublic)?.SetValue(gear, weaponBone);
        typeof(Entity).GetField("_gear", InstanceNonPublic)?.SetValue(pawn, gear);
        return pawn;
    }

    [Test]
    public void TryGetCylinderCenterDelta_reports_trail_socket_to_center_when_weapon_r_bone_exists()
    {
        PlayerEntity pawn = PlayerWithTrailBone();
        try
        {
            Assert.IsTrue(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    pawn, pawn.transform, EffectAttachmentPoint.CasterTrail, out Vector3 delta));
            RetailPawnCylinder.TryGet(pawn, pawn.transform, out _, out float halfHeight, out _);
            float centerY = RetailPawnCylinder.CenterWorld(pawn.transform, halfHeight).y;
            float boneY = pawn.transform.position.y + 1.2f;
            Assert.AreEqual(centerY - boneY, delta.y, 0.02f,
                "trail anchor is Weapon_R_Bone; delta must bridge socket to retail cylinder center");
            Assert.AreNotEqual(0f, delta.sqrMagnitude, 0.0001f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn.gameObject);
        }
    }

    [Test]
    public void Dance_of_warrior_ta_relative_cylinder_offset_resolves_with_trail_socket()
    {
        PlayerEntity pawn = PlayerWithTrailBone();
        try
        {
            SkillVisualAction ta = Find(LoadCatalog().Resolve(DanceOfWarrior, 1, Present), "ph_dance_of_warrior_ta");
            Assert.IsTrue(ta.OnTarget);
            Assert.AreEqual(EffectAttachmentPoint.TargetTrail, ta.Attachment);
            Assert.IsTrue(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    pawn, pawn.transform, ta.Attachment, out Vector3 delta));
            Assert.IsTrue(ta.RelativeToCylinder);
            Assert.AreEqual(0f, ta.OffsetX, 0.001f);
            Assert.AreEqual(0f, ta.OffsetY, 0.001f);
            Assert.AreEqual(-1f, ta.OffsetZ, 0.001f);

            Assert.IsTrue(
                SkillVisualPlayback.TryResolveOffset(ta, pawn, DanceOfWarrior, out Vector3 offset),
                "PR #3480 regression: non-zero (0,0,-1) cylinder units must not fail when Weapon_R_Bone exists");
            Assert.AreNotEqual(Vector3.zero, offset);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn.gameObject);
        }
    }

    [Test]
    public void Shot_ta_relative_cylinder_uses_target_center_anchor_not_weapon_trail_socket()
    {
        PlayerEntity target = PlayerWithTrailBone(1.0f);
        try
        {
            var action = new SkillVisualAction
            {
                AttachOn = 9,
                Attachment = EffectAttachmentPoint.TargetCenter,
                RelativeToCylinder = true,
                OffsetZ = -1f,
                Phase = "shot",
                EffectClass = "el_wind_strike_ta",
            };

            Assert.IsTrue(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    target, target.transform, EffectAttachmentPoint.TargetCenter, out Vector3 delta));
            Assert.AreEqual(0f, delta.sqrMagnitude, 0.001f, "_ta shot anchors on cylinder center");
            Assert.IsTrue(
                SkillVisualPlayback.TryResolveOffset(action, target, 1177, out Vector3 offset));
            Assert.Less(offset.y, 0f, "feet offset from center");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(target.gameObject);
        }
    }

    [Test]
    public void Trail_without_socket_falls_back_to_capsule_center_zero_delta()
    {
        var go = new GameObject("bare-pawn");
        var npc = go.AddComponent<MonsterEntity>();
        npc.Identity = new EntityIdentity { EntityType = EntityType.Monster };
        npc.Appearance = new Appearance { CollisionRadius = 0.2f, CollisionHeight = 0.5f };
        CharacterController cc = go.AddComponent<CharacterController>();
        cc.height = 0.85f;
        cc.center = new Vector3(0f, 0.5f, 0f);

        try
        {
            Assert.IsTrue(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    npc, go.transform, EffectAttachmentPoint.CasterTrail, out Vector3 delta));
            Assert.AreEqual(0f, delta.sqrMagnitude, 0.001f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Weapon_socket_attachment_still_has_no_cylinder_origin()
    {
        PlayerEntity pawn = PlayerWithTrailBone();
        try
        {
            Assert.IsFalse(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    pawn, pawn.transform, EffectAttachmentPoint.WeaponSocket, out _));
            Assert.IsFalse(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    pawn, pawn.transform, EffectAttachmentPoint.LeftWeaponSocket, out _));
            Assert.IsFalse(
                DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(
                    pawn, pawn.transform, EffectAttachmentPoint.TargetOverHead, out _));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn.gameObject);
        }
    }
}