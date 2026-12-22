using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Fixes #2254: targeted skill casts turn the caster toward the target (Sonic Blaster / Mix06 and peers).
/// </summary>
public sealed class SkillCastFacingEditModeTests
{
    const int CasterId = 501;
    const int MobId = 777;
    const int SonicBlaster = 6;

    SkillgrpTable _skills;
    readonly List<GameObject> _spawned = new List<GameObject>();

    CombatFacingService _facing;
    CombatFacingService _previousFacing;
    PlayerEntity _previousLocal;
    GameObject _facingGo;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    [OneTimeSetUp]
    public void LoadSkillgrp()
    {
        _skills = new SkillgrpTable();
        _skills.Initialize();
        SkillgrpTable.Bind(_skills);
    }

    [OneTimeTearDown]
    public void UnbindSkillgrp() => SkillgrpTable.Unbind();

    [SetUp]
    public void SetUpFacing()
    {
        _previousFacing = CombatPacketServices.Facing;
        _previousLocal = DomainPacketServices.LocalPlayer;

        _facingGo = new GameObject("SkillCastFacingTestFacing");
        _facing = _facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", InstanceNonPublic)
            ?.SetValue(_facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: _facing);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Object.DestroyImmediate(_spawned[i]);
        }

        _spawned.Clear();
        CombatPacketServices.Bind(facing: _previousFacing);
        DomainPacketServices.Bind(localPlayer: _previousLocal);
        if (_facingGo != null)
            Object.DestroyImmediate(_facingGo);
    }

    static MagicSkillUseDto Use(int skillId, int targetId, int hitTimeMs)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(CasterId, targetId, skillId, 1, hitTimeMs, hitTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    T SpawnEntity<T>(string name, int objectId, Vector3 pos) where T : Entity
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        _spawned.Add(go);
        T entity = go.AddComponent<T>();
        entity.Identity = new EntityIdentity { Id = objectId };
        return entity;
    }

    PawnFacingTracker TrackerUnderTest()
    {
        PawnFacingTracker tracker = (PawnFacingTracker)typeof(CombatFacingService)
            .GetField("_tracker", InstanceNonPublic)
            ?.GetValue(_facing);
        if (tracker == null)
        {
            tracker = (PawnFacingTracker)typeof(CombatFacingService)
                .GetProperty("Tracker", InstanceNonPublic)
                ?.GetValue(_facing);
        }

        Assert.NotNull(tracker, "SkillCastFacing.Apply must register on CombatFacingService's tracker");
        return tracker;
    }

    void StepFacing(float deltaSeconds, bool localMoving = false)
    {
        int localId = DomainPacketServices.LocalPlayer?.Identity?.Id ?? 0;
        TrackerUnderTest().Step(deltaSeconds, localId, localMoving);
    }

    static float Yaw(Transform t) => t.eulerAngles.y;

    [Test]
    public void Sonic_blaster_targeted_phys_mix_keeps_follow_through_hit_time()
    {
        MagicSkillUseDto magic = Use(SonicBlaster, MobId, 1900);
        var caster = SpawnEntity<PlayerEntity>("caster", CasterId, Vector3.zero);

        Assert.IsTrue(SkillCastFacing.NeedsFollowDuringCast(caster, magic),
            "PHYS Mix06 casts carry a server wind-up and must follow the target until the shot");
        Assert.IsFalse(SkillCastFacing.IsSelfCast(caster, magic, null));
    }

    [Test]
    public void Instant_physical_skill_uses_turn_once_policy()
    {
        MagicSkillUseDto magic = Use(3, MobId, 0);
        var caster = SpawnEntity<PlayerEntity>("caster", CasterId, Vector3.zero);

        Assert.IsFalse(SkillCastFacing.NeedsFollowDuringCast(caster, magic),
            "instant physical swings snap once at swing start");
    }

    [Test]
    public void Self_cast_registers_no_target_and_skips_follow()
    {
        MagicSkillUseDto magic = Use(SonicBlaster, CasterId, 1900);
        var caster = SpawnEntity<PlayerEntity>("caster", CasterId, Vector3.zero);

        Assert.IsTrue(SkillCastFacing.IsSelfCast(caster, magic, caster));
    }

    [Test]
    public void ResolveTarget_falls_back_to_attack_target_when_world_has_no_entry()
    {
        var caster = SpawnEntity<PlayerEntity>("caster", CasterId, Vector3.zero);
        var mob = SpawnEntity<MonsterEntity>("mob", MobId, new Vector3(8f, 0f, 0f));
        caster.AttackTarget = mob.transform;

        MagicSkillUseDto magic = Use(SonicBlaster, MobId, 1900);
        Entity resolved = SkillCastFacing.ResolveTarget(caster, magic);

        Assert.AreSame(mob, resolved);
    }

    [Test]
    public void ApplyLocalHero_turns_local_caster_toward_attack_target()
    {
        var caster = SpawnEntity<PlayerEntity>("hero", CasterId, Vector3.zero);
        var mob = SpawnEntity<MonsterEntity>("mob", MobId, new Vector3(5f, 0f, 0f));
        caster.AttackTarget = mob.transform;
        DomainPacketServices.Bind(localPlayer: caster);

        MagicSkillUseDto magic = Use(SonicBlaster, MobId, 1900);
        SkillCastFacing.ApplyLocalHero(caster, magic);

        Assert.IsTrue(_facing.HasFollow(CasterId), "wind-up physical skill must follow the target");
        StepFacing(0.5f);
        Assert.AreEqual(90f, Yaw(caster.transform), 0.5f);
    }

    [Test]
    public void Apply_turns_remote_monster_caster_toward_resolved_target()
    {
        var caster = SpawnEntity<MonsterEntity>("mob-caster", CasterId, Vector3.zero);
        var target = SpawnEntity<UserEntity>("player-target", MobId, new Vector3(0f, 0f, -6f));
        caster.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

        MagicSkillUseDto magic = Use(SonicBlaster, MobId, 1900);
        SkillCastFacing.Apply(caster, magic, target);

        Assert.IsTrue(_facing.HasFollow(CasterId));
        StepFacing(0.75f);
        Assert.AreEqual(180f, Yaw(caster.transform), 1f);
    }

    [Test]
    public void Self_cast_apply_leaves_yaw_unchanged_without_tracker_entry()
    {
        var caster = SpawnEntity<PlayerEntity>("hero", CasterId, Vector3.zero);
        DomainPacketServices.Bind(localPlayer: caster);
        float before = Yaw(caster.transform);

        MagicSkillUseDto magic = Use(SonicBlaster, CasterId, 1900);
        SkillCastFacing.Apply(caster, magic, caster);

        StepFacing(0.5f);
        Assert.AreEqual(before, Yaw(caster.transform), 0.001f);
        Assert.IsFalse(_facing.HasFollow(CasterId));
        Assert.AreEqual(0, TrackerUnderTest().ActiveCount);
    }

    [Test]
    public void Coincident_target_does_not_nan_or_spin_caster_yaw()
    {
        var caster = SpawnEntity<PlayerEntity>("hero", CasterId, Vector3.zero);
        var mob = SpawnEntity<MonsterEntity>("mob", MobId, Vector3.zero);
        caster.AttackTarget = mob.transform;
        DomainPacketServices.Bind(localPlayer: caster);
        float before = Yaw(caster.transform);

        MagicSkillUseDto magic = Use(SonicBlaster, MobId, 1900);
        SkillCastFacing.ApplyLocalHero(caster, magic);

        for (int i = 0; i < 8; i++)
            StepFacing(0.05f);

        float after = Yaw(caster.transform);
        Assert.IsFalse(float.IsNaN(after), "coincident target must not produce NaN yaw");
        Assert.Less(Mathf.Abs(Mathf.DeltaAngle(before, after)), 5f,
            "coincident target must not spin the caster");
    }

    [Test]
    public void Instant_physical_apply_uses_turn_once_then_clears()
    {
        var caster = SpawnEntity<PlayerEntity>("hero", CasterId, Vector3.zero);
        var mob = SpawnEntity<MonsterEntity>("mob", MobId, new Vector3(5f, 0f, 0f));
        DomainPacketServices.Bind(localPlayer: caster);

        MagicSkillUseDto magic = Use(3, MobId, 0);
        SkillCastFacing.Apply(caster, magic, mob);

        Assert.IsTrue(_facing.HasFollow(CasterId), "TurnOnce registers until aligned");
        StepFacing(1f);
        Assert.AreEqual(90f, Yaw(caster.transform), 0.5f);
        Assert.IsFalse(_facing.HasFollow(CasterId), "one-shot must end when aligned");
    }
}