using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2567: targeted skill casts turn the caster toward the target (Sonic Blaster / Mix06 and peers).
/// </summary>
public sealed class SkillCastFacingEditModeTests
{
    const int CasterId = 501;
    const int MobId = 777;
    const int SonicBlaster = 6;

    SkillgrpTable _skills;
    readonly List<GameObject> _spawned = new List<GameObject>();
    PawnFacingTracker _tracker;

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
    public void SetUp() => _tracker = new PawnFacingTracker(new L2PawnYaw());

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Object.DestroyImmediate(_spawned[i]);
        }

        _spawned.Clear();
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
    public void Targeted_follow_turns_caster_toward_target_on_step()
    {
        Transform hero = SpawnEntity<PlayerEntity>("hero", CasterId, Vector3.zero).transform;
        Transform mob = SpawnEntity<MonsterEntity>("mob", MobId, new Vector3(5f, 0f, 0f)).transform;
        MagicSkillUseDto magic = Use(SonicBlaster, MobId, 1900);
        var caster = hero.GetComponent<PlayerEntity>();

        Assert.IsTrue(SkillCastFacing.NeedsFollowDuringCast(caster, magic));
        _tracker.BeginFollow(CasterId, hero, mob, L2PawnYaw.MagicRotationRateYaw);
        _tracker.Step(0.5f, CasterId, false);

        Assert.AreEqual(90f, hero.eulerAngles.y, 0.5f);
        Assert.IsTrue(_tracker.Has(CasterId));
    }

    [Test]
    public void Self_cast_applies_no_tracker_entry()
    {
        Transform hero = SpawnEntity<PlayerEntity>("hero", CasterId, Vector3.zero).transform;
        float before = hero.eulerAngles.y;
        MagicSkillUseDto magic = Use(SonicBlaster, CasterId, 1900);
        var caster = hero.GetComponent<PlayerEntity>();

        Assert.IsTrue(SkillCastFacing.IsSelfCast(caster, magic, caster));
        if (!SkillCastFacing.IsSelfCast(caster, magic, caster))
            _tracker.BeginFollow(CasterId, hero, hero, L2PawnYaw.MagicRotationRateYaw);

        Assert.AreEqual(before, hero.eulerAngles.y, 0.001f);
        Assert.AreEqual(0, _tracker.ActiveCount);
    }
}