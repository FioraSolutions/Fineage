using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3277 / #3278: archer skill VFX attach_on=9 trail rules and H5 RelativeRotation from serialized_props.
/// </summary>
public sealed class ArcherSkillVfx3277_3278EditModeTests
{
    static readonly DefaultEffectAttachmentResolver Resolver = new DefaultEffectAttachmentResolver();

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

    static float SpawnHeightAboveRoot(SkillVisualAction action, Entity entity, int skillId)
    {
        Assert.IsTrue(SkillVisualPlayback.TryResolveOffset(action, entity, skillId, out Vector3 offset));
        var ctx = new EffectResolveContext
        {
            CasterEntity = entity,
            CasterTransform = entity.transform,
        };
        Assert.IsTrue(Resolver.Resolve(action.Attachment, ctx, out _, out Vector3 anchorWorld));
        Transform root = entity.transform;
        return anchorWorld.y + root.TransformVector(offset).y - root.position.y;
    }

    [Test]
    public void Rapid_shot_99_cast_trail_anchors_at_caster_feet_root()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(99, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        SkillVisualAction ca = Find(r, "mo_rapid_shot_ca");
        Assert.AreEqual("casting", ca.Phase);
        Assert.AreEqual(9, ca.AttachOn);
        Assert.IsFalse(ca.OnTarget);
        Assert.AreEqual(
            EffectAttachmentPoint.CasterRoot,
            ca.Attachment,
            "attach_on=9 casting _ca trail must use pawn root (feet), not cylinder center");
    }

    [Test]
    public void Lethal_shot_343_emits_apply_h5_relative_rotation_for_bow_charge_parts()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(343, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source);

        SkillVisualAction castGlow = Find(r, "s_u509_a");
        Assert.AreEqual(0f, castGlow.RotationPitch, 0.01f);
        Assert.AreEqual(16384f, castGlow.RotationYaw, 0.01f);
        Assert.AreEqual(16384f, castGlow.RotationRoll, 0.01f);

        SkillVisualAction release = Find(r, "s_u509_b");
        Assert.AreEqual(0f, release.RotationPitch, 0.01f);
        Assert.AreEqual(16384f, release.RotationYaw, 0.01f);
        Assert.AreEqual(0f, release.RotationRoll, 0.01f);
    }

    [Test]
    public void Hamstring_shot_354_shares_lethal_shot_visual_rotation_rows()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(354, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        SkillVisualAction castGlow = Find(r, "s_u509_a");
        Assert.AreEqual(16384f, castGlow.RotationYaw, 0.01f);
        Assert.AreEqual(16384f, castGlow.RotationRoll, 0.01f);
    }

    [Test]
    public void H5_serialized_props_relative_rotation_parser_matches_lineage_dump()
    {
        const string props =
            "AttachOn=3;bSpawnOnTarget=0;bRelativeToCylinder=0;RelativeRotation=(pitch=0,yaw=16384,roll=16384);EffectClass=s_u509_a";
        Assert.IsTrue(
            SkillVisualAttachOnRules.TryParseRelativeRotation(props, out float p, out float y, out float r),
            "parser must read RelativeRotation from serialized_props");
        Assert.AreEqual(0f, p, 0.01f);
        Assert.AreEqual(16384f, y, 0.01f);
        Assert.AreEqual(16384f, r, 0.01f);
    }

    [Test]
    public void Rapid_shot_cast_spawn_height_matches_feet_on_local_player()
    {
        var go = new GameObject("rapid-shot-caster");
        var p = go.AddComponent<PlayerEntity>();
        p.Identity = new EntityIdentity { Id = 900099, EntityType = EntityType.Player, PlayerClass = 0 };
        p.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, p.Appearance);

        SkillVisualResolution r = LoadCatalog().Resolve(99, 1, Present);
        SkillVisualAction ca = Find(r, "mo_rapid_shot_ca");
        Assert.AreEqual(0f, SpawnHeightAboveRoot(ca, p, 99), 0.002f);

        UnityEngine.Object.DestroyImmediate(go);
    }
}