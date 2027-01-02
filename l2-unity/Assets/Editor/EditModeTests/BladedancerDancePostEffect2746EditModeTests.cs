using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2746: BD phenomenon dances use Interlude EAM_Trail on the cast pawn (ph_dance_*_ta) and fixed-duration
/// emitters must outlive the dance animation detach so the red-sword post phase can fade.
/// </summary>
public sealed class BladedancerDancePostEffect2746EditModeTests
{
    const int DanceOfWarrior = 271;
    const float RetailDanceCastHitSeconds = 2.5f;

    const string DanceWarriorPrefab =
        "Assets/Resources/Data/Effects/viz_271/ph_dance_of_warrior_ta/ph_dance_of_warrior_ta.prefab";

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
    public void Dance_of_warrior_cast_ta_uses_weapon_trail_not_cylinder_center()
    {
        SkillVisualResolution r = LoadCatalog().Resolve(DanceOfWarrior, 1, Present);
        SkillVisualAction ta = null;
        for (int i = 0; i < r.Actions.Count; i++)
        {
            if (string.Equals(r.Actions[i].EffectClass, "ph_dance_of_warrior_ta", System.StringComparison.OrdinalIgnoreCase))
                ta = r.Actions[i];
        }

        Assert.NotNull(ta);
        Assert.IsTrue(ta.OnTarget);
        Assert.AreEqual(EffectAttachmentPoint.TargetTrail, ta.Attachment);
        Assert.IsTrue(ta.RelativeToCylinder);
        Assert.IsTrue(ta.Follow);
    }

    [Test]
    public void Self_targeted_negative_cast_range_phenomenon_dance_builds_cast_parts_on_caster_weapon()
    {
        PlayerEntity pawn = PlayerWithTrailBone();
        try
        {
            Skillgrp grp = TablePacketServices.SkillGrps.GetSkill(DanceOfWarrior, 1);
            Assert.NotNull(grp);
            Assert.Less(grp.CastRange, 0, "phenomenon dances are AoE/self aura; VFX target resolves to caster");

            int targetId = SkillVisualEffectDispatch.ResolveEffectTargetId(pawn, pawn.Identity.Id, grp);
            Assert.AreEqual(pawn.Identity.Id, targetId);

            SkillVisualResolution resolution = LoadCatalog().Resolve(DanceOfWarrior, 1, Present);
            Assert.IsTrue(
                SkillVisualPlayback.TryBuildParts(pawn, resolution, targetId, out CompositePart[] parts),
                "trail-relative cast _ta must not be skipped");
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

        SkillVisualResolution resolution = LoadCatalog().Resolve(DanceOfWarrior, 1, Present);
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(RetailDanceCastHitSeconds, resolution);
        Assert.Greater(life, RetailDanceCastHitSeconds + 1f);
        Assert.GreaterOrEqual(life, 10f);
    }

    [UnityTest]
    public IEnumerator Detach_animation_leaves_fixed_duration_dance_emitters_visible_for_outlive()
    {
        var director = new SkillCastProductionVisualDirector(BuildMagic(DanceOfWarrior), null, null);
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

            Assert.IsTrue(anyFixed, "dance post-effect relies on fixed-duration emitter outlive past animation detach");
        }
        finally
        {
            if (root != null)
                Object.DestroyImmediate(root);
            live.Clear();
        }
    }

    static PlayerEntity PlayerWithTrailBone()
    {
        var go = new GameObject("bd-dance");
        var pawn = go.AddComponent<PlayerEntity>();
        pawn.Identity = new EntityIdentity { Id = 900271, EntityType = EntityType.Player, PlayerClass = 0 };
        pawn.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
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