using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
/// <summary>#3027 PR2: mob skill body mapping, cast speed, and locomotion recovery after cast.</summary>
public sealed class MobMagicSkillCastPr2EditModeTests
{
    const int ObjectId = 930281;
    const int BabyBuffaloNpcId = 16020;
    const int BabyBuffaloSkill = 5186;
    const string MonsterControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";
    const string BabyBuffaloOverridePath =
        "Assets/Resources/Data/Animations/Animator/Monster/baby_buffalo.overrideController";

    [OneTimeSetUp]
    public void LoadTables()
    {
        EditModeSkillgrp.Bind();
        MobSkillAnimgrpTable.Instance.Initialize();
        AnimTweenTable.Instance.Initialize();
        InterludeSkeletalMeshAnimationTable.EnsureLoaded();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void Shared_catalog_maps_spwait01_to_spwait_state()
    {
        Assert.IsTrue(MobSkillAnimgrpSequenceCatalog.TryAnimatorStateName("spwait01", out string state));
        Assert.AreEqual("spwait", state);
    }

    [Test]
    public void Baby_buffalo_spatk02_row_loads_shipped_clip()
    {
        Npcgrp grp = TablePacketServices.NpcGrps.GetNpcgrp(BabyBuffaloNpcId);
        Assert.NotNull(grp);
        string meshStem = "baby_buffalo_m00";
        string meshAnim = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation(meshStem, null);
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureSkillSequence(
            meshStem, meshStem, meshAnim, "spatk02", null);
        Assert.IsNotNull(clip, "baby_buffalo shipped spatk02 must resolve");
    }

    [Test]
    public void Mob_skill_body_clips_clone_per_cast_without_mutating_shared_locomotion_cache()
    {
        AnimatorOverrideController source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(BabyBuffaloOverridePath);
        Assert.NotNull(source, BabyBuffaloOverridePath);
        AnimatorOverrideController spawnTemplate = Object.Instantiate(source);

        const string meshStem = "baby_buffalo_m00";
        string meshAnim = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation(meshStem, null);
        AnimationClip spatk02 = InterludeAnimationClipResolver.TryLoadCreatureSkillSequence(
            meshStem, meshStem, meshAnim, "spatk02", null);
        AnimationClip spatk03 = InterludeAnimationClipResolver.TryLoadCreatureSkillSequence(
            meshStem, meshStem, meshAnim, "spatk03", null);
        Assert.NotNull(spatk02, "spatk02 clip");
        Assert.NotNull(spatk03, "spatk03 clip");
        Assert.AreNotSame(spatk02, spatk03);

        AnimatorOverrideController locomotion = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
            spawnTemplate,
            meshStem,
            null,
            draft => NpcAnimationClipBinder.PopulateLocomotionOverrides(draft, meshStem, null, spawnTemplate));

        AnimationClip templateSpatk02 = CreatureSkillBodyClipResolver.TemplateClipForState(spawnTemplate, "spatk02");
        AnimationClip templateSpatk03 = CreatureSkillBodyClipResolver.TemplateClipForState(spawnTemplate, "spatk03");
        Assert.NotNull(templateSpatk02);
        Assert.NotNull(templateSpatk03);

        Assert.IsFalse(
            TryOverrideValue(locomotion, templateSpatk02, out AnimationClip locomotionSpatk02)
            && locomotionSpatk02 == spatk02,
            "shared locomotion cache must not store a mob-skill clip on spatk02");

        AnimatorOverrideController skillSpatk02 = AnimatorOverrideControllerRuntime.BuildMobSkillBodyOverride(
            locomotion, templateSpatk02, spatk02);
        AnimatorOverrideController skillSpatk03 = AnimatorOverrideControllerRuntime.BuildMobSkillBodyOverride(
            locomotion, templateSpatk03, spatk03);

        Assert.AreNotSame(locomotion, skillSpatk02);
        Assert.AreNotSame(locomotion, skillSpatk03);
        Assert.IsTrue(TryOverrideValue(skillSpatk02, templateSpatk02, out AnimationClip bound02) && bound02 == spatk02);
        Assert.IsTrue(TryOverrideValue(skillSpatk03, templateSpatk03, out AnimationClip bound03) && bound03 == spatk03);

        AnimatorOverrideController skillAOnSlot = AnimatorOverrideControllerRuntime.BuildMobSkillBodyOverride(
            locomotion, templateSpatk02, spatk02);
        AnimatorOverrideController skillBOnSlot = AnimatorOverrideControllerRuntime.BuildMobSkillBodyOverride(
            locomotion, templateSpatk02, spatk03);

        Assert.IsTrue(TryOverrideValue(skillAOnSlot, templateSpatk02, out AnimationClip clipA) && clipA == spatk02);
        Assert.IsTrue(TryOverrideValue(skillBOnSlot, templateSpatk02, out AnimationClip clipB) && clipB == spatk03);
        Assert.AreNotSame(clipA, clipB);

        Object.DestroyImmediate(skillSpatk02);
        Object.DestroyImmediate(skillSpatk03);
        Object.DestroyImmediate(skillAOnSlot);
        Object.DestroyImmediate(skillBOnSlot);
        Object.DestroyImmediate(spawnTemplate);
    }

    static bool TryOverrideValue(AnimatorOverrideController controller, AnimationClip key, out AnimationClip value)
    {
        value = null;
        if (controller == null || key == null)
            return false;
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(controller.overridesCount);
        controller.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Key != key)
                continue;
            value = pairs[i].Value;
            return value != null;
        }

        return false;
    }

    [Test]
    public void Magic_cast_applies_matkspd_to_network_controller()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        Assert.NotNull(controllerAsset, MonsterControllerPath);

        var go = new GameObject("matk");
        var animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = controllerAsset;
        var nac = go.AddComponent<NetworkAnimationController>();
        nac.Initialize();

        var entity = go.AddComponent<MonsterEntity>();
        entity.Stats = new PlayerStats { MAtkSpd = 400 };
        var field = typeof(Entity).GetField(
            "_networkAnimationReceive", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(entity, nac);

        const float spAtk01ClipLength = 1000f;
        const int mAtkSpd = 400;
        float converted = StatsConverterPacketServices.Converter.ConvertStat(Stat.MAGIC_ATTACK_SPEED, mAtkSpd);
        float expectedMatkParam = spAtk01ClipLength / converted;

        entity.UpdateNpcMAtkSpd(mAtkSpd);
        Assert.AreEqual(expectedMatkParam, nac.GetFloat("matkspd"), 1e-4f,
            "UpdateNpcMAtkSpd must drive Monster_Basic matkspd on the network animation controller");

        Object.DestroyImmediate(go);
    }
}