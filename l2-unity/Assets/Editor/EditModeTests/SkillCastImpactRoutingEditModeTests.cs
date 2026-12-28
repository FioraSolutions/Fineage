using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// EditMode routing for #2862: local impact/explode SFX at target in 3D; backup timer follows anchored target entity.
/// </summary>
public sealed class SkillCastImpactRoutingEditModeTests
{
    const int LocalCasterId = 2862001;
    const int NpcCasterId = 2862002;
    const int TargetId = 2862003;

    struct RangedPlay
    {
        public Vector3 Pos;
        public bool Listener;
        public float InnerRadiusUu;
    }

    readonly List<(float delay, Action action)> _delayed = new List<(float, Action)>();
    readonly List<RangedPlay> _ranged = new List<RangedPlay>();
    readonly List<AudioClip> _plays2D = new List<AudioClip>();
    readonly List<AudioClip> _playCast = new List<AudioClip>();

    Action<float, Action> _prevDelayed;
    Action<AudioClip, Vector3, AudioCategory, float, bool, float> _prevRanged;
    Action<AudioClip, AudioCategory, float> _prev2D;
    Action<AudioClip, float> _prevCast;
    Func<string, AudioClip> _prevLoad;
    PlayerEntity _prevLocal;
    World _prevWorldApply;

    GameObject _worldGo;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    GameObject _casterGo;
    PlayerEntity _localCaster;
    GameObject _npcCasterGo;
    NpcEntity _npcCaster;
    GameObject _targetGo;
    NpcEntity _target;

    static readonly AudioClip StubClip = AudioClip.Create("impact-routing-stub", 4410, 1, 44100, false);

    [SetUp]
    public void SetUp()
    {
        _delayed.Clear();
        _ranged.Clear();
        _plays2D.Clear();
        _playCast.Clear();

        _prevDelayed = InterludeSfxBridge.PlayDelayed;
        _prevRanged = InterludeSfxBridge.PlayClipAtRanged;
        _prev2D = InterludeSfxBridge.PlayClip2D;
        _prevCast = InterludeSfxBridge.PlayCastClip;
        _prevLoad = InterludeSfxBridge.LoadClip;
        _prevLocal = DomainPacketServices.LocalPlayer;
        _prevWorldApply = WorldApplyPacketServices.GameWorld;

        InterludeSfxBridge.PlayDelayed = (delay, action) => _delayed.Add((delay, action));
        InterludeSfxBridge.PlayClipAtRanged = (clip, pos, category, vol, listener, innerRadiusUu) =>
        {
            _ranged.Add(new RangedPlay { Pos = pos, Listener = listener, InnerRadiusUu = innerRadiusUu });
        };
        InterludeSfxBridge.PlayClip2D = (clip, category, vol) => _plays2D.Add(clip);
        InterludeSfxBridge.PlayCastClip = clip => _playCast.Add(clip);
        InterludeSfxBridge.LoadClip = _ => StubClip;

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("impact-routing-world");
        _world = _worldGo.AddComponent<World>();
        InjectWorldEntities(_world, _entities);
        WorldApplyPacketServices.Bind(gameWorld: _world);

        _casterGo = new GameObject("local-caster");
        _localCaster = _casterGo.AddComponent<PlayerEntity>();
        _localCaster.Identity = new EntityIdentity { Id = LocalCasterId };
        _entities.RegisterPlayer(LocalCasterId, _localCaster);
        DomainPacketServices.Bind(localPlayer: _localCaster);

        _npcCasterGo = new GameObject("npc-caster");
        _npcCaster = _npcCasterGo.AddComponent<NpcEntity>();
        _npcCaster.Identity = new EntityIdentity { Id = NpcCasterId };
        _entities.RegisterNpc(NpcCasterId, _npcCaster);

        _targetGo = new GameObject("target");
        _target = _targetGo.AddComponent<NpcEntity>();
        _target.Identity = new EntityIdentity { Id = TargetId };
        _target.Status = new Status();
        _target.Status.SetHp(100);
        _entities.RegisterNpc(TargetId, _target);
        _localCaster.ActionSlot.Target = _target;
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.PlayDelayed = _prevDelayed;
        InterludeSfxBridge.PlayClipAtRanged = _prevRanged;
        InterludeSfxBridge.PlayClip2D = _prev2D;
        InterludeSfxBridge.PlayCastClip = _prevCast;
        InterludeSfxBridge.LoadClip = _prevLoad;
        SkillCastSound.EndCast(LocalCasterId);
        SkillCastSound.EndCast(NpcCasterId);
        DomainPacketServices.Bind(localPlayer: _prevLocal);
        WorldApplyPacketServices.Bind(gameWorld: _prevWorldApply);

        if (_casterGo != null)
            UnityEngine.Object.DestroyImmediate(_casterGo);
        if (_npcCasterGo != null)
            UnityEngine.Object.DestroyImmediate(_npcCasterGo);
        if (_targetGo != null)
            UnityEngine.Object.DestroyImmediate(_targetGo);
        if (_worldGo != null)
            UnityEngine.Object.DestroyImmediate(_worldGo);
    }

    [OneTimeSetUp]
    public void BindTables() => EditModeSkillgrp.Bind();

    static void InjectWorldEntities(World world, WorldEntityRegistry<Entity> entities)
    {
        FieldInfo field = typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "World._entities");
        field.SetValue(world, entities);
    }

    static MagicSkillUseDto Use(int casterId, int skillId, int hitMs, int targetId)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(casterId, targetId, skillId, 1, hitMs, hitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    void BeginLocalCast(int skillId, int hitMs = 2500)
    {
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] voice missing skillId=" + skillId + " "));
        SkillCastSound.OnMagicSkillUse(_localCaster, Use(LocalCasterId, skillId, hitMs, TargetId));
    }

    void RunReleaseTimer()
    {
        Assert.GreaterOrEqual(_delayed.Count, 1, "RELEASE timer");
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] voice missing "));
        _delayed[0].action.Invoke();
    }

    static void AssertRangedAt(RangedPlay play, Vector3 expected, float expectedRad, string label)
    {
        Assert.IsFalse(play.Listener, label + " listener");
        Assert.AreEqual(expectedRad, play.InnerRadiusUu, 0.01f, label + " radius UU");
        Assert.That(play.Pos.x, Is.EqualTo(expected.x).Within(0.05f), label + " X");
        Assert.That(play.Pos.y, Is.EqualTo(expected.y).Within(0.05f), label + " Y");
        Assert.That(play.Pos.z, Is.EqualTo(expected.z).Within(0.05f), label + " Z");
    }

    [Test]
    public void Local_orb_impact_plays_explode_in_3D_at_hit_with_table_radius()
    {
        float expectedRad = SkillCastSound.ExplodeCueRadiusForTests(1175);
        Assert.AreEqual(80f, expectedRad, "skill 1175 explode rad from skillsoundgrp");

        Vector3 hit = new Vector3(12f, 0f, 40f);
        BeginLocalCast(1175);
        RunReleaseTimer();

        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        SkillCastSound.OnProjectileImpact(LocalCasterId, hit);

        Assert.GreaterOrEqual(_ranged.Count, 1, "explode routed through PlayClipAtRanged");
        AssertRangedAt(_ranged[0], hit, expectedRad, "local explode");
    }

    [Test]
    public void Backup_timer_uses_live_target_position_after_target_moves()
    {
        Vector3 start = new Vector3(1f, 0f, 2f);
        Vector3 moved = new Vector3(50f, 0f, -8f);
        _targetGo.transform.position = start;

        BeginLocalCast(1177);
        Assert.IsTrue(
            SkillCastSound.TryGetPendingImpactAnchorForTests(LocalCasterId, out _, out Entity anchored, out Vector3 fallback),
            "impact anchor stored");
        Assert.AreEqual(_target, anchored);
        Assert.That(fallback.x, Is.EqualTo(start.x).Within(0.01f));

        _targetGo.transform.position = moved;
        RunReleaseTimer();

        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        Action explodeTimer = _delayed[1].action;
        explodeTimer.Invoke();

        Assert.GreaterOrEqual(_ranged.Count, 1);
        float rad = SkillCastSound.ExplodeCueRadiusForTests(1177);
        AssertRangedAt(_ranged[0], moved, rad, "timer after move");
    }

    [Test]
    public void Backup_timer_falls_back_when_target_id_reused_by_another_entity()
    {
        Vector3 fallbackPos = new Vector3(3f, 0f, 7f);
        Vector3 reusedMobPos = new Vector3(99f, 0f, -40f);
        _targetGo.transform.position = fallbackPos;

        BeginLocalCast(1175);
        Assert.IsTrue(SkillCastSound.TryGetPendingImpactAnchorForTests(LocalCasterId, out _, out Entity original, out _));
        Assert.AreEqual(_target, original);

        _entities.Unregister(TargetId);
        UnityEngine.Object.DestroyImmediate(_targetGo);

        var reusedGo = new GameObject("reused-id-mob");
        var reused = reusedGo.AddComponent<NpcEntity>();
        reused.Identity = new EntityIdentity { Id = TargetId };
        reusedGo.transform.position = reusedMobPos;
        _entities.RegisterNpc(TargetId, reused);

        RunReleaseTimer();
        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        _delayed[1].action.Invoke();

        Assert.GreaterOrEqual(_ranged.Count, 1);
        float rad = SkillCastSound.ExplodeCueRadiusForTests(1175);
        AssertRangedAt(_ranged[0], fallbackPos, rad, "reused id must not chase new mob");
        Assert.That(_ranged[0].Pos.x, Is.Not.EqualTo(reusedMobPos.x).Within(0.05f));

        UnityEngine.Object.DestroyImmediate(reusedGo);
    }

    [Test]
    public void Exp_effects_on_impact_use_3D_routing()
    {
        const int skillId = 5015;
        Vector3 hit = new Vector3(8f, 0f, 22f);
        BeginLocalCast(skillId, hitMs: 3000);
        RunReleaseTimer();

        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        SkillCastSound.OnProjectileImpact(LocalCasterId, hit);

        Assert.GreaterOrEqual(_ranged.Count, 2, "explode + expEffects each 3D");
        for (int i = 0; i < _ranged.Count; i++)
        {
            Assert.IsFalse(_ranged[i].Listener, "exp effect index " + i);
            Assert.That(_ranged[i].Pos.x, Is.EqualTo(hit.x).Within(0.05f));
        }
    }

    [Test]
    public void Npc_caster_impact_still_uses_3D_routing()
    {
        Vector3 hit = new Vector3(-4f, 0f, 11f);
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] voice missing skillId=1177 "));
        SkillCastSound.OnMagicSkillUse(_npcCaster, Use(NpcCasterId, 1177, 2500, TargetId));

        RunReleaseTimer();
        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        SkillCastSound.OnProjectileImpact(NpcCasterId, hit);

        Assert.GreaterOrEqual(_ranged.Count, 1);
        float rad = SkillCastSound.ExplodeCueRadiusForTests(1177);
        AssertRangedAt(_ranged[0], hit, rad, "npc explode");
    }

    [Test]
    public void Local_cast_and_shot_remain_2D_on_release()
    {
        BeginLocalCast(1175);
        _plays2D.Clear();
        _playCast.Clear();
        RunReleaseTimer();

        Assert.Greater(_playCast.Count, 0, "cast uses PlayCast (2D channel)");
        Assert.Greater(_plays2D.Count, 0, "local shot uses PlayClip2D");
        Assert.AreEqual(0, _ranged.Count, "release must not play ranged shot for local caster");
    }

    [Test]
    public void ResolveImpactWorldPosition_uses_entity_anchor_not_caster_target_switch()
    {
        Vector3 anchorPos = new Vector3(11f, 0f, 13f);
        Vector3 otherPos = new Vector3(70f, 0f, 70f);
        _targetGo.transform.position = anchorPos;

        BeginLocalCast(1175);
        Assert.IsTrue(SkillCastSound.TryGetPendingImpactAnchorForTests(LocalCasterId, out int id, out Entity entity, out Vector3 fallback));
        Assert.AreEqual(TargetId, id);
        Assert.AreEqual(_target, entity);

        var otherGo = new GameObject("other-target");
        var other = otherGo.AddComponent<NpcEntity>();
        other.Identity = new EntityIdentity { Id = TargetId + 1 };
        otherGo.transform.position = otherPos;
        _localCaster.ActionSlot.Target = other;

        Vector3 resolved = SkillCastSound.ResolveImpactWorldPositionForTests(id, entity, fallback);
        Assert.That(resolved.x, Is.EqualTo(anchorPos.x).Within(0.01f), "must not follow caster.Target after switch");

        UnityEngine.Object.DestroyImmediate(otherGo);
    }
}