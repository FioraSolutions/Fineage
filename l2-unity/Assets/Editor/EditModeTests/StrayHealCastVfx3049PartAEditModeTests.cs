using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3049 Part A: stray heal cast VFX / cross-cast orb flush / BuildContext target latch.</summary>
public sealed class StrayHealCastVfx3049PartAEditModeTests
{
    const int CasterId = 930491;
    const int FriendId = 930492;
    const int MobId = 930493;
    const int StaleTargetOnCaster = 930494;
    const int SkillHeal = 1011;
    const int SkillWind = 1177;
    const int SkillSelfNegativeRange = 21;
    const int SkillBlessBody = 1045;
    const ulong GenHeal = 11UL;
    const ulong GenAttack = 12UL;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly FieldInfo SpawnedField = typeof(CompositeEffectV2).GetField("_spawned", Inst);
    static readonly FieldInfo MissingTagLoggedField =
        typeof(SkillCastVisualTag).GetField("s_loggedMissingTag", BindingFlags.NonPublic | BindingFlags.Static);

    readonly List<GameObject> _spawned = new List<GameObject>();
    World _world;
    World _prevWorldApply;
    WorldEntityRegistry<Entity> _entities;
    EffectManager _effects;
    EffectManager _prevEffects;
    PlayerEntity _caster;
    PlayerEntity _friend;
    MonsterEntity _mob;

    [OneTimeSetUp]
    public void BindTables() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _spawned.Clear();
        ClearLiveVisualHandles();
        SkillCastEndLedger.ClearAll();

        _entities = new WorldEntityRegistry<Entity>();
        var worldGo = new GameObject("fin3049-world");
        _spawned.Add(worldGo);
        _world = worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", Inst)?.SetValue(_world, _entities);
        ControllerPacketServices.Bind(gameWorld: _world);
        _prevWorldApply = WorldApplyPacketServices.GameWorld;
        WorldApplyPacketServices.Bind(gameWorld: _world);

        _caster = SpawnPlayer(CasterId, "caster");
        _friend = SpawnPlayer(FriendId, "friend");
        _mob = SpawnMob(MobId, "mob");
        _caster.TargetId = StaleTargetOnCaster;

        _effects = CreateEffectManager();
        _prevEffects = ServicePacketServices.Effects;
        ServicePacketServices.Bind(effects: _effects);
    }

    [TearDown]
    public void TearDown()
    {
        ServicePacketServices.Bind(effects: _prevEffects);
        ControllerPacketServices.Bind(gameWorld: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        WorldApplyPacketServices.Bind(gameWorld: _prevWorldApply);
        SkillCastEndLedger.ClearAll();
        ClearLiveVisualHandles();
        ClearSkillCastVisualMissingTagDedupe();
        foreach (GameObject go in _spawned)
        {
            if (go != null)
                Object.DestroyImmediate(go);
        }
        _spawned.Clear();
    }

    [Test]
    public void Cancelled_heal_then_attack_release_leaves_no_heal_fx_under_caster()
    {
        GameObject healRoot = SpawnTaggedCompositeUnderCaster(GenHeal, SkillHeal, HealImmediateCaParts());
        InstallLiveVisualHandle(healRoot, new SkillCastId(CasterId, GenHeal));
        PlayComposite(healRoot, SkillHeal, FriendId);
        Assert.Greater(SpawnedPartCount(healRoot), 0, "precondition: heal cast spawned caster-attached parts");

        SkillCastEndLedger.BindPipelineCast(CasterId, GenHeal, SkillHeal);
        SkillCastEndLedger.ForPipelineCast(CasterId, GenHeal).SuppressPendingParts = true;
        EndVisualCast(new SkillCastId(CasterId, GenHeal), SkillCastEndReason.Cancelled);
        Assert.IsTrue(healRoot == null, "cancelled cast visual root is destroyed");
        Assert.AreEqual(0, CountDescendantsNamed(_caster.transform, "wh_heal_ca"), "cancel must not leave wh_heal_ca on pawn");

        GameObject attackRoot = SpawnTaggedCompositeUnderCaster(GenAttack, SkillWind, LoadWindDelayedParts());
        PlayComposite(attackRoot, SkillWind, MobId);
        int before = SpawnedPartCount(attackRoot);
        MagicSkillOrbLaunch.ForceAtRelease(_caster, SkillWind, GenAttack);
        Assert.AreEqual(0, CountDescendantsNamed(_caster.transform, "wh_heal_ca"));
        Assert.GreaterOrEqual(SpawnedPartCount(attackRoot), before, "attack cast may flush its own pending parts");
    }

    [Test]
    public void Overlapping_cast_release_forces_only_matching_generation()
    {
        GameObject genA = SpawnTaggedCompositeUnderCaster(GenHeal, SkillHeal, HealImmediateCaParts());
        GameObject genB = SpawnTaggedCompositeUnderCaster(GenAttack, SkillWind, LoadWindDelayedParts());
        PlayComposite(genA, SkillHeal, FriendId);
        PlayComposite(genB, SkillWind, MobId);

        int spawnedABefore = SpawnedPartCount(genA);
        int spawnedBBefore = SpawnedPartCount(genB);

        MagicSkillOrbLaunch.ForceAtRelease(_caster, SkillWind, GenAttack);

        Assert.AreEqual(spawnedABefore, SpawnedPartCount(genA), "older heal composite must not flush on newer release");
        Assert.GreaterOrEqual(SpawnedPartCount(genB), spawnedBBefore, "current cast composite is eligible for release flush");
    }

    [Test]
    public void Self_buff_friend_buff_and_attack_attach_to_correct_targets()
    {
        AssertTargetWorld(FriendId, ResolveThroughDispatch(SkillBlessBody, FriendId).TargetEntity, "friend buff");
        AssertTargetWorld(CasterId, ResolveThroughDispatch(SkillSelfNegativeRange, 0).TargetEntity, "self buff");
        AssertTargetWorld(MobId, ResolveThroughDispatch(SkillWind, MobId).TargetEntity, "attack on mob");
    }

    [Test]
    public void Mob_debuff_on_player_does_not_latch_caster_stale_combat_target_for_zero_packet_target()
    {
        _mob.TargetId = CasterId;
        MagicCastData debuffCast = MakeCastData(0);
        EffectResolveContext ctx = CompositeEffectUtilities.BuildContext(_mob.transform, debuffCast);
        Assert.IsNull(ctx.TargetEntity, "genuine TargetObjectId=0 must not reuse caster.TargetId for VFX");
        Assert.AreEqual(0, ctx.TargetUserId);
    }

    [Test]
    public void BuildContext_with_zero_target_ignores_caster_TargetId()
    {
        MagicCastData cast = MakeCastData(0);
        EffectResolveContext ctx = CompositeEffectUtilities.BuildContext(_caster.transform, cast);
        Assert.IsNull(ctx.TargetEntity);
        Assert.AreEqual(0, ctx.TargetUserId);
    }

    [Test]
    public void Untagged_composite_does_not_play_or_force_flush()
    {
        var go = new GameObject("untagged-composite");
        _spawned.Add(go);
        go.transform.SetParent(_caster.transform, false);
        CompositeEffectV2 composite = go.AddComponent<CompositeEffectV2>();
        composite.AssignResolvedParts(new[]
        {
            new StationaryPart
            {
                name = "wh_heal_ca",
                prefab = LoadHealCaPrefab(),
                spawnTiming = CompositePartSpawnTiming.Immediate,
            }
        });
        composite.Setup(ScriptableObject.CreateInstance<EffectParticle>(), MakeCastData(FriendId), _caster.transform);

        var missingTagLog = new Regex("\\[SkillCastVisual\\] effect missing SkillCastVisualTag go=untagged-composite");
        LogAssert.Expect(LogType.Error, missingTagLog);
        composite.Play();
        Assert.AreEqual(0, SpawnedPartCount(go));

        ClearSkillCastVisualMissingTagDedupe();
        LogAssert.Expect(LogType.Error, missingTagLog);
        MagicSkillOrbLaunch.ForceAtRelease(_caster, SkillHeal, GenHeal);
        Assert.AreEqual(0, SpawnedPartCount(go));
    }

    static void AssertTargetWorld(int expectedObjectId, Entity actual, string label)
    {
        Assert.NotNull(actual, label + " needs a resolved target entity");
        Assert.NotNull(actual.Identity, label);
        Assert.AreEqual(expectedObjectId, actual.Identity.Id, label);
    }

    EffectResolveContext ResolveThroughDispatch(int skillId, int packetTargetId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(CasterId, packetTargetId, skillId, 1, 500, 1500, 0, 0, 0, 0, 0, 0, 0);
        int targetId = SkillVisualEffectDispatch.ResolveEffectTargetId(_caster, use);
        MagicCastData cast = MakeCastData(targetId > 0 ? targetId : 0);
        return CompositeEffectUtilities.BuildContext(_caster.transform, cast);
    }

    GameObject SpawnTaggedCompositeUnderCaster(ulong generation, int skillId, CompositePart[] parts)
    {
        var go = new GameObject("skill-visual-" + skillId + "-g" + generation);
        _spawned.Add(go);
        go.transform.SetParent(_caster.transform, false);
        CompositeEffectV2 composite = go.AddComponent<CompositeEffectV2>();
        SkillCastVisualTag.Stamp(go, CasterId, generation);
        composite.AssignResolvedParts(parts);
        return go;
    }

    void PlayComposite(GameObject root, int skillId, int targetId)
    {
        CompositeEffectV2 composite = root.GetComponent<CompositeEffectV2>();
        ulong generation = SkillCastVisualTag.GenerationOf(root, CasterId);
        SkillCastVisualTag.BeginStarting(CasterId, generation);
        try
        {
            var settings = ScriptableObject.CreateInstance<EffectParticle>();
            settings.defaultLifeTime = 5f;
            MagicCastData cast = MakeCastData(targetId);
            cast.SkillId = skillId;
            _effects.PlayResolvedVisual(composite, settings, cast, _caster.transform);
        }
        finally
        {
            SkillCastVisualTag.EndStarting();
            SkillCastVisualTag.StampTree(root, CasterId, generation);
        }
    }

    void EndVisualCast(SkillCastId castId, SkillCastEndReason reason)
    {
        var director = new SkillCastProductionVisualDirector(null, null, null);
        director.EndCast(castId, reason);
    }

    static CompositePart[] HealImmediateCaParts() => new CompositePart[]
    {
        new StationaryPart
        {
            name = "wh_heal_ca",
            prefab = LoadHealCaPrefab(),
            spawnTiming = CompositePartSpawnTiming.Immediate,
            follow = true,
        }
    };

    static CompositePart[] LoadWindDelayedParts() => new[]
    {
        new IndependentEffectPart
        {
            name = "wind_delayed_shot",
            prefab = LoadHealCaPrefab(),
            spawnTiming = CompositePartSpawnTiming.OnAnimationShoot,
        }
    };

    static BaseEffect LoadHealCaPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Effects/wh_heal_v1045/wh_heal_ca/wh_heal_ca.prefab");
        Assert.NotNull(prefab);
        return prefab.GetComponent<BaseEffect>();
    }

    static MagicCastData MakeCastData(int targetObjectId)
    {
        var cast = new MagicCastData();
        cast.Setup(
            new SkillPlanTiming(500, 0f, SkillPlanPhaseLength.Clips(System.Array.Empty<float>()), 0f, 1, false, 0, 1500),
            spawnShotVisualsImmediately: false);
        cast.TargetObjectId = targetObjectId;
        return cast;
    }

    static int SpawnedPartCount(GameObject compositeRoot)
    {
        if (compositeRoot == null)
            return 0;
        CompositeEffectV2 composite = compositeRoot.GetComponent<CompositeEffectV2>();
        if (composite == null || SpawnedField == null)
            return 0;
        return ((IDictionary)SpawnedField.GetValue(composite))?.Count ?? 0;
    }

    static int CountDescendantsNamed(Transform root, string name)
    {
        if (root == null)
            return 0;
        int count = 0;
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name)
                count++;
        }
        return count;
    }

    PlayerEntity SpawnPlayer(int objectId, string label)
    {
        var go = new GameObject(label);
        _spawned.Add(go);
        var player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = objectId };
        player.Appearance = new Appearance { CollisionHeight = 24f };
        player.Status = new Status();
        player.Status.SetHp(100);
        _entities.TryRegisterUser(objectId, player);
        return player;
    }

    MonsterEntity SpawnMob(int objectId, string label)
    {
        var go = new GameObject(label);
        _spawned.Add(go);
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = objectId, NpcId = 21106 };
        mob.Status = new Status();
        mob.Status.SetHp(100);
        _entities.RegisterNpc(objectId, mob);
        return mob;
    }

    static EffectManager CreateEffectManager()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database);
        var go = new GameObject("fin3049-fx");
        go.SetActive(false);
        var manager = go.AddComponent<EffectManager>();
        manager.database = database;
        go.SetActive(true);
        return manager;
    }

    static void InstallLiveVisualHandle(GameObject root, SkillCastId castId)
    {
        FieldInfo liveField = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);
        System.Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
            "SkillCastVisualHandle", BindingFlags.NonPublic);
        object handle = System.Activator.CreateInstance(
            handleType,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new object[] { castId },
            null);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        object dict = liveField?.GetValue(null);
        dict?.GetType().GetMethod("set_Item").Invoke(dict, new object[] { castId, handle });
    }

    static void ClearLiveVisualHandles()
    {
        FieldInfo liveField = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);
        if (liveField?.GetValue(null) is IDictionary dict)
            dict.Clear();
    }

    static void ClearSkillCastVisualMissingTagDedupe()
    {
        if (MissingTagLoggedField?.GetValue(null) is HashSet<string> logged)
            logged.Clear();
    }
}