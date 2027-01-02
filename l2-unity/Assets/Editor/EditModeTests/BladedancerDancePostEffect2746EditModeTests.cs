using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2746: Original symptom was cast-end VFX drain (fixed #3388: DetachAnimation must not stop
/// fixed-duration emitters; presentation lifetime from UC). Jan 2026 playtest regression on dev (#3572)
/// forced casting _ta to cylinder center and broke cast/post sword; placement says casting attach 9 = trail.
/// </summary>
public sealed class BladedancerDancePostEffect2746EditModeTests
{
    const float RetailDanceCastHitSeconds = 2.5f;

    const string DanceWarriorPrefab =
        "Assets/Resources/Data/Effects/viz_271/ph_dance_of_warrior_ta/ph_dance_of_warrior_ta.prefab";

    static readonly (int SkillId, string EffectClass, bool SpawnOnTarget, EffectAttachmentPoint Anchor)[] InterludeDanceCastRows =
    {
        (271, "ph_dance_of_warrior_ta", true, EffectAttachmentPoint.TargetTrail),
        (272, "ph_dance_of_inspiration_ta", true, EffectAttachmentPoint.TargetTrail),
        (273, "ph_dance_of_mystic_ta", true, EffectAttachmentPoint.TargetTrail),
        (274, "ph_dance_of_fire_ta", true, EffectAttachmentPoint.TargetTrail),
        (275, "ph_dance_of_fury_ta", true, EffectAttachmentPoint.TargetTrail),
        (276, "ph_dance_of_concentration_ta", true, EffectAttachmentPoint.TargetTrail),
        (277, "ph_dance_of_light_ta", true, EffectAttachmentPoint.TargetTrail),
        (367, "ph_dance_of_medusa_ta", false, EffectAttachmentPoint.CasterTrail),
    };

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    static bool Present(string assetKey) => true;

    static SkillVisualCatalog LoadCatalog()
    {
        string table = File.ReadAllText(
            Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt"));
        string h5 = File.ReadAllText(
            Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt"));
        string skillgrp = File.ReadAllText(
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "dats/skillgrp.tsv")));
        string placement = File.ReadAllText(
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "skills/skill-effect-placement.tsv")));
        Assert.IsTrue(
            SkillVisualCatalog.TryParse(skillgrp, placement, table, h5, out SkillVisualCatalog catalog, out string error),
            error);
        return catalog;
    }

    [Test]
    public void H5_dances_307_309_310_311_unresolved_no_phenomenon_casting_ta_placement_row()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        foreach (int skillId in new[] { 307, 309, 310, 311 })
        {
            SkillVisualResolution r = catalog.Resolve(skillId, 1, Present);
            Assert.AreEqual(SkillVisualStatus.Unresolved, r.Status, "skill " + skillId);
        }
    }

    [Test]
    public void Skill_365_reuses_visual_271_and_trail_cast_anchor()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        SkillVisualResolution r365 = catalog.Resolve(365, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r365.Status);
        Assert.AreEqual("skill.phenomenon.271", r365.VisualKey);
        SkillVisualAction ta = FindAction(r365, "ph_dance_of_warrior_ta");
        Assert.AreEqual(EffectAttachmentPoint.TargetTrail, ta.Attachment);
    }

    [Test]
    public void All_interlude_phenomenon_dance_casting_ta_rows_use_trail_anchor_from_placement()
    {
        SkillVisualCatalog catalog = LoadCatalog();
        foreach ((int skillId, string effectClass, bool spawnOnTarget, EffectAttachmentPoint anchor) in InterludeDanceCastRows)
        {
            SkillVisualResolution r = catalog.Resolve(skillId, 1, Present);
            Assert.AreEqual(SkillVisualStatus.Ready, r.Status, "skill " + skillId);
            SkillVisualAction ta = FindAction(r, effectClass);
            Assert.AreEqual(9, ta.AttachOn, effectClass);
            Assert.AreEqual("casting", ta.Phase, effectClass);
            Assert.AreEqual(spawnOnTarget, ta.OnTarget, effectClass);
            Assert.AreEqual(anchor, ta.Attachment, skillId + " " + effectClass);
            Assert.IsTrue(ta.RelativeToCylinder, effectClass);
            Assert.AreEqual(-1f, ta.OffsetZ, 0.001f, effectClass);
            Assert.IsTrue(ta.Follow, effectClass);
        }
    }

    [Test]
    public void Dance_of_warrior_negative_cast_range_builds_trail_offset_on_self_target()
    {
        const int danceOfWarrior = 271;
        PlayerEntity pawn = PlayerWithTrailBone();
        try
        {
            Skillgrp grp = TablePacketServices.SkillGrps.GetSkill(danceOfWarrior, 1);
            Assert.NotNull(grp);
            Assert.Less(grp.CastRange, 0, "phenomenon dances are AoE/self aura; VFX target resolves to caster");

            int targetId = SkillVisualEffectDispatch.ResolveEffectTargetId(pawn, pawn.Identity.Id, grp);
            Assert.AreEqual(pawn.Identity.Id, targetId);

            SkillVisualResolution resolution = LoadCatalog().Resolve(danceOfWarrior, 1, Present);
            Assert.IsTrue(
                SkillVisualPlayback.TryBuildParts(pawn, resolution, targetId, out CompositePart[] parts),
                "casting _ta + b_relative_to_cylinder must not skip when trail socket exists");
            Assert.AreEqual(1, parts.Length);
            Assert.AreEqual(EffectAttachmentPoint.TargetTrail, parts[0].spawnAttachmentPoint);
            Assert.AreNotEqual(Vector3.zero, parts[0].spawnOffset);
        }
        finally
        {
            Object.DestroyImmediate(pawn.gameObject);
        }
    }

    [Test]
    public void Dance_cast_presentation_outlives_server_hit_for_post_cast_fade()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DanceWarriorPrefab);
        Assert.IsNotNull(prefab);
        float emitterEnd =
            CastEmitterPlaybackWindow.MaxCastPresentationSeconds(RetailDanceCastHitSeconds, prefab.transform);
        Assert.Greater(emitterEnd, RetailDanceCastHitSeconds + 1f);

        SkillVisualResolution resolution = LoadCatalog().Resolve(271, 1, Present);
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(RetailDanceCastHitSeconds, resolution);
        Assert.Greater(life, RetailDanceCastHitSeconds + 1f);
        Assert.GreaterOrEqual(life, 10f);
    }

    [UnityTest]
    public IEnumerator Detach_animation_leaves_fixed_duration_dance_emitters_visible_for_outlive()
    {
        var director = new SkillCastProductionVisualDirector(BuildMagic(271), null, null);
        var live = (System.Collections.IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DanceWarriorPrefab);
        GameObject root = Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, new SkillCastId(82746, 1UL), root, RetailDanceCastHitSeconds, 10f);
            director.DetachAnimation(new SkillCastId(82746, 1UL));
            yield return null;
            ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
            Assert.Greater(groups.Length, 0);
            bool anyFixed = false;
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null && groups[i].HasFixedDuration)
                {
                    anyFixed = true;
                    Assert.IsTrue(groups[i].gameObject.activeInHierarchy);
                }
            }

            Assert.IsTrue(anyFixed, "original #2746 post phase: emitters outlive stance detach (#3388)");
        }
        finally
        {
            if (root != null)
                Object.DestroyImmediate(root);
            live.Clear();
        }
    }

    static SkillVisualAction FindAction(SkillVisualResolution r, string effectClass)
    {
        Assert.NotNull(r);
        for (int i = 0; i < r.Actions.Count; i++)
        {
            if (string.Equals(r.Actions[i].EffectClass, effectClass, System.StringComparison.OrdinalIgnoreCase))
                return r.Actions[i];
        }

        Assert.Fail("missing " + effectClass);
        return null;
    }

    /// <summary>Retail male player cylinder: CH=23 UU, R=9 UU (<see cref="RetailPawnCylinderVfxHeightEditModeTests"/>).</summary>
    static PlayerEntity PlayerWithTrailBone()
    {
        const float chUu = 23f;
        const float rUu = 9f;
        var go = new GameObject("bd-dance");
        var pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity { Id = 900271, EntityType = EntityType.Player, PlayerClass = 0 };
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = chUu, CollisionRadius = rUu };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, pawn.Appearance);
        var gearGo = new GameObject("gear");
        gearGo.transform.SetParent(go.transform, false);
        var gear = gearGo.AddComponent<PlayerGear>();
        gear.Initialize(900271, CharacterRaceAnimation.MMagic);
        var weaponBone = new GameObject("Weapon_R_Bone").transform;
        weaponBone.SetParent(gearGo.transform, false);
        weaponBone.localPosition = new Vector3(0f, 1.2f, 0.4f);
        typeof(Gear).GetField("_rightHandBone", InstanceNonPublic)?.SetValue(gear, weaponBone);
        typeof(Entity).GetField("_gear", InstanceNonPublic)?.SetValue(pawn, gear);
        return pawn;
    }

    static MagicSkillUseDto BuildMagic(int skillId)
    {
        MagicSkillUseDto dto = new MagicSkillUseDto();
        dto.InitFromNet(900271, 0, skillId, 1, 80, 80, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    static void RegisterHandle(
        System.Collections.IDictionary live,
        SkillCastId castId,
        GameObject root,
        float serverHitSeconds,
        float presentationLifeSeconds)
    {
        System.Type directorType = typeof(SkillCastProductionVisualDirector);
        System.Type handleType = directorType.GetNestedType(
            "SkillCastVisualHandle",
            BindingFlags.NonPublic);
        object handle = System.Activator.CreateInstance(handleType, castId);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        handleType.GetField("ServerHitSeconds").SetValue(handle, serverHitSeconds);
        handleType.GetField("PresentationLifeSeconds").SetValue(handle, presentationLifeSeconds);
        live[castId] = handle;
    }
}