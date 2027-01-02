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
    const string GrpResource = "Data/SkillSoundGrp";

    struct RangedPlay
    {
        public Vector3 Pos;
        public bool Listener;
        public int OwnerId;
        public int SoundSlot;
        public float InnerRadiusUu;
    }

    readonly List<(float delay, Action action)> _delayed = new List<(float, Action)>();
    readonly List<RangedPlay> _ranged = new List<RangedPlay>();
    readonly List<AudioClip> _plays2D = new List<AudioClip>();
    readonly List<AudioClip> _playCast = new List<AudioClip>();

    Action<float, Action> _prevDelayed;
    Action<float, Action> _prevDelayedScaled;
    Action<AudioClip, Vector3, AudioCategory, float, bool, int, int, float> _prevRanged;
    Action<AudioClip, AudioCategory, float> _prev2D;
    Action<int, Vector3, bool, AudioClip, float> _prevCast;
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

        EditModeCastSoundScheduleHarness.WireDelayedCapture(_delayed, out _prevDelayedScaled, out _prevDelayed);
        _prevRanged = InterludeSfxBridge.PlayClipAtRanged;
        _prev2D = InterludeSfxBridge.PlayClip2D;
        _prevCast = InterludeSfxBridge.PlayCastForCaster;
        _prevLoad = InterludeSfxBridge.LoadClip;
        _prevLocal = DomainPacketServices.LocalPlayer;
        _prevWorldApply = WorldApplyPacketServices.GameWorld;

        InterludeSfxBridge.PlayClipAtRanged = (clip, pos, category, vol, listener, ownerId, soundSlot, innerRadiusUu) =>
        {
            _ranged.Add(new RangedPlay
            {
                Pos = pos,
                Listener = listener,
                OwnerId = ownerId,
                SoundSlot = soundSlot,
                InnerRadiusUu = innerRadiusUu,
            });
        };
        InterludeSfxBridge.PlayClip2D = (clip, category, vol) => _plays2D.Add(clip);
        InterludeSfxBridge.PlayCastForCaster = (casterId, pos, isHero, clip, volume) => _playCast.Add(clip);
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
        EditModeCastSoundScheduleHarness.RestoreDelayedCapture(_prevDelayedScaled, _prevDelayed);
        InterludeSfxBridge.PlayClipAtRanged = _prevRanged;
        InterludeSfxBridge.PlayClip2D = _prev2D;
        InterludeSfxBridge.PlayCastForCaster = _prevCast;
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

    static MagicSkillUseDto Use(int casterId, int skillId, int hitMs, int targetId, int skillLevel = 1)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(casterId, targetId, skillId, skillLevel, hitMs, hitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    static float EffectiveImpactRadiusFromGrpExplodeRad(float authoredRad) =>
        authoredRad > 0f ? authoredRad : Ue2SoundAudibility.TransientSoundRadiusUu;

    static float ExplodeRadiusFromSkillSoundGrp(int skillId)
    {
        TextAsset asset = Resources.Load<TextAsset>(GrpResource);
        Assert.IsNotNull(asset, GrpResource);
        GrpRoot root = JsonUtility.FromJson<GrpRoot>(asset.text);
        Assert.IsNotNull(root?.entries);
        for (int i = 0; i < root.entries.Length; i++)
        {
            GrpEntry e = root.entries[i];
            if (e != null && e.skillId == skillId)
                return EffectiveImpactRadiusFromGrpExplodeRad(e.explodeCue != null ? e.explodeCue.rad : 0f);
        }

        Assert.Fail("no skillsoundgrp row for skill " + skillId);
        return Ue2SoundAudibility.TransientSoundRadiusUu;
    }

    static void ComputeCastDelays(MagicSkillUseDto dto, Entity caster, out float shotDelaySec, out float explodeDelaySec)
    {
        Transform targetTf = null;
        if (dto.TargetId > 0)
        {
            World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
            Entity target = world != null ? world.GetEntityNoLockSync(dto.TargetId) : null;
            if (target != null)
                targetTf = target.transform;
        }
        if (targetTf == null && caster != null)
            targetTf = caster.Target;

        bool selfCast = SkillCastSound.IsSelfCastTarget(caster, dto.TargetId, targetTf);
        float flightMs = SetupDurationHelper.ResolveMagicFlightTimeMs(dto.SkillId, dto.SkillLvl, selfCast);
        shotDelaySec = Mathf.Max(0f, (dto.HitTime - flightMs) / 1000f);
        explodeDelaySec = Mathf.Max(shotDelaySec + 0.05f, dto.HitTime / 1000f);
    }

    void BeginLocalCast(int skillId, int hitMs = 2500)
    {
        MagicSkillUseDto dto = Use(LocalCasterId, skillId, hitMs, TargetId);
        SkillCastSound.OnMagicSkillUse(_localCaster, dto);
        EditModeCastSoundScheduleHarness.ApplyPlanTimingForDto(_localCaster, dto);
    }

    void InvokeDelayedAction(float expectedDelaySec, string label)
    {
        const float epsilon = 0.02f;
        int index = -1;
        for (int i = 0; i < _delayed.Count; i++)
        {
            if (Mathf.Abs(_delayed[i].delay - expectedDelaySec) <= epsilon)
            {
                index = i;
                break;
            }
        }

        Assert.GreaterOrEqual(index, 0, label + " (expected delay " + expectedDelaySec.ToString("F3") + "s)");
        _delayed[index].action.Invoke();
    }

    void RunReleaseTimer(MagicSkillUseDto dto)
    {
        ComputeCastDelays(dto, _localCaster, out float shotDelay, out _);
        InvokeDelayedAction(shotDelay, "release timer");
    }

    void RunExplodeTimer(MagicSkillUseDto dto)
    {
        ComputeCastDelays(dto, _localCaster, out _, out float explodeDelay);
        InvokeDelayedAction(explodeDelay, "explode backup timer");
    }

    static void AssertRangedAt(RangedPlay play, Vector3 expected, float expectedRad, int expectedOwnerId, string label)
    {
        Assert.IsFalse(play.Listener, label + " listener");
        Assert.AreEqual(expectedOwnerId, play.OwnerId, label + " ownerId");
        Assert.AreEqual(Ue2SoundAudibility.SlotMisc, play.SoundSlot, label + " sound slot");
        Assert.AreEqual(expectedRad, play.InnerRadiusUu, 0.01f, label + " radius UU");
        Assert.That(play.Pos.x, Is.EqualTo(expected.x).Within(0.05f), label + " X");
        Assert.That(play.Pos.y, Is.EqualTo(expected.y).Within(0.05f), label + " Y");
        Assert.That(play.Pos.z, Is.EqualTo(expected.z).Within(0.05f), label + " Z");
    }

    static void SetPendingExplodeCueRad(int casterId, float rad)
    {
        FieldInfo pendingField = typeof(SkillCastSound).GetField("_pending", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(pendingField, "_pending field");
        object dict = pendingField.GetValue(null);
        Assert.IsNotNull(dict);
        MethodInfo tryGet = dict.GetType().GetMethod("TryGetValue");
        Assert.IsNotNull(tryGet);
        object[] args = { casterId, null };
        Assert.IsTrue((bool)tryGet.Invoke(dict, args), "pending cast");
        object pending = args[1];
        Type pendingType = pending.GetType();
        FieldInfo explodeCueField = pendingType.GetField("ExplodeCue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        object cue = explodeCueField.GetValue(pending);
        cue.GetType().GetField("Rad", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?.SetValue(cue, rad);
        explodeCueField.SetValue(pending, cue);
        dict.GetType().GetProperty("Item").SetValue(dict, pending, new object[] { casterId });
    }

    [Test]
    public void Local_orb_impact_plays_explode_in_3D_at_hit_with_table_radius()
    {
        float expectedRad = ExplodeRadiusFromSkillSoundGrp(1175);
        Assert.AreEqual(80f, expectedRad);

        var dto = Use(LocalCasterId, 1175, 2500, TargetId);
        Vector3 hit = new Vector3(12f, 0f, 40f);
        BeginLocalCast(1175);
        Assert.Greater(_playCast.Count, 0, "cast plays at cast start");
        RunReleaseTimer(dto);

        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        SkillCastSound.OnProjectileImpact(LocalCasterId, hit);

        Assert.GreaterOrEqual(_ranged.Count, 1);
        AssertRangedAt(_ranged[0], hit, expectedRad, LocalCasterId, "local explode");
    }

    [Test]
    public void Backup_timer_uses_live_target_position_after_target_moves()
    {
        Vector3 start = new Vector3(1f, 0f, 2f);
        Vector3 moved = new Vector3(50f, 0f, -8f);
        const float halfHeightM = 1.0f;
        _target.Appearance = new Appearance { CollisionRadius = 0.3f, CollisionHeight = halfHeightM };
        _targetGo.transform.position = start;

        var dto = Use(LocalCasterId, 1177, 2500, TargetId);
        BeginLocalCast(1177);
        _targetGo.transform.position = moved;
        RunReleaseTimer(dto);

        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        RunExplodeTimer(dto);

        float rad = ExplodeRadiusFromSkillSoundGrp(1177);
        Vector3 expectedCenter = moved + new Vector3(0f, halfHeightM, 0f);
        Assert.GreaterOrEqual(_ranged.Count, 1);
        AssertRangedAt(_ranged[0], expectedCenter, rad, LocalCasterId, "timer after move (TargetCenter, not feet)");
        Assert.Greater(_ranged[0].Pos.y, moved.y + 0.01f, "explode must not sit on target feet");
    }

    [Test]
    public void Backup_timer_falls_back_when_target_id_reused_by_another_entity()
    {
        Vector3 fallbackPos = new Vector3(3f, 0f, 7f);
        Vector3 reusedMobPos = new Vector3(99f, 0f, -40f);
        _targetGo.transform.position = fallbackPos;

        var dto = Use(LocalCasterId, 1175, 2500, TargetId);
        BeginLocalCast(1175);

        _entities.Unregister(TargetId);
        UnityEngine.Object.DestroyImmediate(_targetGo);
        _targetGo = null;
        _target = null;

        var reusedGo = new GameObject("reused-id-mob");
        var reused = reusedGo.AddComponent<NpcEntity>();
        reused.Identity = new EntityIdentity { Id = TargetId };
        reusedGo.transform.position = reusedMobPos;
        _entities.RegisterNpc(TargetId, reused);

        RunReleaseTimer(dto);
        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        RunExplodeTimer(dto);

        float rad = ExplodeRadiusFromSkillSoundGrp(1175);
        Assert.GreaterOrEqual(_ranged.Count, 1);
        AssertRangedAt(_ranged[0], fallbackPos, rad, LocalCasterId, "reused id must not chase new mob");
        Assert.That(_ranged[0].Pos.x, Is.Not.EqualTo(reusedMobPos.x).Within(0.05f));

        UnityEngine.Object.DestroyImmediate(reusedGo);
    }

    [Test]
    public void Backup_timer_falls_back_when_target_gameobject_reused_with_new_entity_id()
    {
        Vector3 fallbackPos = new Vector3(5f, 0f, 9f);
        Vector3 pooledMobPos = new Vector3(200f, 0f, -15f);
        _targetGo.transform.position = fallbackPos;

        var dto = Use(LocalCasterId, 1175, 2500, TargetId);
        BeginLocalCast(1175);

        _entities.Unregister(TargetId);
        UnityEngine.Object.DestroyImmediate(_target);
        _target = null;

        var pooled = _targetGo.AddComponent<NpcEntity>();
        const int newEntityId = TargetId + 500;
        pooled.Identity = new EntityIdentity { Id = newEntityId };
        _targetGo.transform.position = pooledMobPos;
        _entities.RegisterNpc(newEntityId, pooled);

        RunReleaseTimer(dto);
        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        RunExplodeTimer(dto);

        float rad = ExplodeRadiusFromSkillSoundGrp(1175);
        Assert.GreaterOrEqual(_ranged.Count, 1);
        AssertRangedAt(_ranged[0], fallbackPos, rad, LocalCasterId, "pooled GO new id must use fallback");
        Assert.That(_ranged[0].Pos.x, Is.Not.EqualTo(pooledMobPos.x).Within(0.05f));
    }

    [Test]
    public void Backup_timer_ignores_caster_target_switch()
    {
        Vector3 anchorPos = new Vector3(11f, 0f, 13f);
        Vector3 otherPos = new Vector3(70f, 0f, 70f);
        _targetGo.transform.position = anchorPos;

        var dto = Use(LocalCasterId, 1175, 2500, TargetId);
        BeginLocalCast(1175);

        var otherGo = new GameObject("other-target");
        var other = otherGo.AddComponent<NpcEntity>();
        other.Identity = new EntityIdentity { Id = TargetId + 1 };
        otherGo.transform.position = otherPos;
        _entities.RegisterNpc(other.Identity.Id, other);
        _localCaster.ActionSlot.Target = other;

        RunReleaseTimer(dto);
        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        RunExplodeTimer(dto);

        float rad = ExplodeRadiusFromSkillSoundGrp(1175);
        Assert.GreaterOrEqual(_ranged.Count, 1);
        AssertRangedAt(_ranged[0], anchorPos, rad, LocalCasterId, "must not follow caster.Target after switch");

        UnityEngine.Object.DestroyImmediate(otherGo);
    }

    [Test]
    public void Zero_table_explode_radius_uses_transient_default_not_silent()
    {
        const float expected = Ue2SoundAudibility.TransientSoundRadiusUu;
        var dto = Use(LocalCasterId, 1175, 2500, TargetId);
        BeginLocalCast(1175);
        SetPendingExplodeCueRad(LocalCasterId, 0f);
        RunReleaseTimer(dto);

        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        RunExplodeTimer(dto);

        Assert.GreaterOrEqual(_ranged.Count, 1);
        Assert.AreEqual(expected, _ranged[0].InnerRadiusUu, 0.01f, "rad<=0 must map to TransientSoundRadiusUu");
        Assert.IsFalse(_ranged[0].Listener);
    }

    [Test]
    public void Exp_effects_on_impact_use_3D_routing()
    {
        const int skillId = 5015;
        Vector3 hit = new Vector3(8f, 0f, 22f);
        var dto = Use(LocalCasterId, skillId, 3000, TargetId);
        BeginLocalCast(skillId, hitMs: 3000);
        RunReleaseTimer(dto);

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
        var dto = Use(NpcCasterId, 1177, 2500, TargetId);
        SkillCastSound.OnMagicSkillUse(_npcCaster, dto);

        ComputeCastDelays(dto, _npcCaster, out float shotDelay, out _);
        InvokeDelayedAction(shotDelay, "npc release");

        _ranged.Clear();
        LogAssert.Expect(LogType.Log, new Regex("\\[CastSync\\] PIPELINE.hit EXPLODE "));
        SkillCastSound.OnProjectileImpact(NpcCasterId, hit);

        float rad = ExplodeRadiusFromSkillSoundGrp(1177);
        Assert.GreaterOrEqual(_ranged.Count, 1);
        AssertRangedAt(_ranged[0], hit, rad, NpcCasterId, "npc explode");
    }

    [Test]
    public void Local_cast_and_shot_remain_2D_on_release()
    {
        var dto = Use(LocalCasterId, 1175, 2500, TargetId);
        BeginLocalCast(1175);
        Assert.Greater(_playCast.Count, 0, "cast uses PlayCast at cast start");

        _plays2D.Clear();
        _playCast.Clear();
        RunReleaseTimer(dto);

        Assert.AreEqual(0, _playCast.Count, "cast must not replay on release");
        Assert.Greater(_plays2D.Count, 0, "local shot uses PlayClip2D on release");
        Assert.AreEqual(0, _ranged.Count, "release must not play ranged shot for local caster");
    }

    [Serializable]
    class GrpRoot
    {
        public GrpEntry[] entries;
    }

    [Serializable]
    class GrpEntry
    {
        public int skillId;
        public GrpCue explodeCue;
    }

    [Serializable]
    class GrpCue
    {
        public float rad;
    }
}