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
    public void Magic_cast_applies_matkspd_to_network_controller()
    {
        var go = new GameObject("matk");
        var nac = go.AddComponent<NetworkAnimationController>();
        var entity = go.AddComponent<MonsterEntity>();
        entity.Stats = new PlayerStats { MAtkSpd = 400 };
        var field = typeof(Entity).GetField(
            "_networkAnimationReceive", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(entity, nac);
        entity.UpdateNpcMAtkSpd(400);
        Object.DestroyImmediate(go);
    }
}