using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Attack rows booked on a remote swing: interrupt before AnimNotify_AttackShot is normal; passing shot time without
/// firing is a data/playback error.
/// </summary>
public sealed class AttackClipInterruptEditModeTests
{
    const int AttackerId = 293691;
    const int TargetId = 293692;
    const float GremlinAtk01Shot = 0.361818165f;

    readonly List<GameObject> _roots = new List<GameObject>();
    World _world;
    WorldEntityRegistry<Entity> _entities;
    HitManager _hits;
    Recorder _rec;

    [SetUp]
    public void SetUp()
    {
        _rec = new Recorder();
        CombatPipelineRuntime.BindPipelineForEditModeTests(
            new CombatEventPipeline(_rec, _rec, () => _rec.Now));

        var worldGo = new GameObject("attack-interrupt-world");
        _roots.Add(worldGo);
        _world = worldGo.AddComponent<World>();
        _entities = new WorldEntityRegistry<Entity>();
        SetWorldField("_entities", _entities);

        var hitsGo = new GameObject("hits");
        _roots.Add(hitsGo);
        _hits = hitsGo.AddComponent<HitManager>();
        SetHitsField("_world", _world);
        HitPacketServices.Bind(hits: _hits);
    }

    [TearDown]
    public void TearDown()
    {
        DeferredTargetHp.ClearAll();
        HitPacketServices.Bind(hits: null);
        CombatPipelineRuntime.BindPipelineForEditModeTests(null);
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    [Test]
    public void Run_interrupt_before_shot_presents_hit_once_without_log_error()
    {
        MonsterEntity attacker = SpawnGremlin();
        Entity target = SpawnTarget();
        BookHit(attacker, target);
        AnimNotifyPlayback notify = attacker.GetComponent<AnimNotifyPlayback>();

        InvokeReleaseAttackClip(
            notify,
            nextClip: "Run_gremlin",
            lastNormalized: 0.12f,
            shotNormalized: GremlinAtk01Shot,
            shotFired: false);

        Assert.AreEqual(0, RemoteHitCount(), "swing consumed");
        Assert.Greater(_rec.Count(CombatCueKind.Impact), 0, "hit presented on interrupt");
    }

    [Test]
    public void Death_before_shot_drops_swing_and_releases_deferred_hp_without_log_error()
    {
        MonsterEntity attacker = SpawnGremlin();
        Entity target = SpawnTarget();
        BookHit(attacker, target);
        Assert.IsTrue(DeferredTargetHp.TryHoldHpDrop(target, TargetId, 50, 0f), "HP held while swing pending");
        attacker.Status.SetHp(0);

        _hits.OnAttackClipInterrupted(
            attacker,
            "LineageMonsters/gremlin_anim/atk01 (atk01)",
            "death",
            0.1f,
            GremlinAtk01Shot,
            Time.frameCount - 1,
            attackerDead: true,
            attackerMoving: false);

        Assert.AreEqual(0, RemoteHitCount());
        Assert.IsFalse(DeferredTargetHp.TryHoldHpDrop(target, TargetId, 40, 0f),
            "deferred HP released when swing dropped");
    }

    [Test]
    public void Clip_passes_shot_time_without_firing_still_logs_error()
    {
        MonsterEntity attacker = SpawnGremlin();
        Entity target = SpawnTarget();
        BookHit(attacker, target);
        AnimNotifyPlayback notify = attacker.GetComponent<AnimNotifyPlayback>();

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"attack clip left before its AnimNotify_AttackShot fired"));
        InvokeReleaseAttackClip(
            notify,
            nextClip: "wait",
            lastNormalized: GremlinAtk01Shot + 0.05f,
            shotNormalized: GremlinAtk01Shot,
            shotFired: false);
    }

    [TestCase(0.12f, false)]                    // interrupted before the shot
    [TestCase(GremlinAtk01Shot + 0.05f, false)] // past the shot, not fired
    [TestCase(GremlinAtk01Shot + 0.05f, true)]  // shot already fired
    public void Swing_booked_on_release_frame_stays_for_the_new_clip(float last, bool fired)
    {
        MonsterEntity attacker = SpawnGremlin();
        BookHit(attacker, SpawnTarget());
        SetPendingBookedFrame(attacker, Time.frameCount);

        InvokeReleaseAttackClip(attacker.GetComponent<AnimNotifyPlayback>(),
            "atk02", last, GremlinAtk01Shot, fired);

        Assert.AreEqual(1, RemoteHitCount());
        Assert.AreEqual(0, _rec.Count(CombatCueKind.Impact));
    }

    [Test]
    public void Attack_shot_presents_one_hit_without_error()
    {
        MonsterEntity attacker = SpawnGremlin();
        Entity target = SpawnTarget();
        BookHit(attacker, target);

        _hits.PresentHitAtAttackShot(attacker);
        Assert.AreEqual(0, RemoteHitCount());
        Assert.AreEqual(1, _rec.Count(CombatCueKind.Impact));
    }

    MonsterEntity SpawnGremlin()
    {
        var go = new GameObject("gremlin-" + AttackerId);
        _roots.Add(go);
        go.AddComponent<Animator>();
        go.AddComponent<MeshRenderer>();
        var monster = go.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = AttackerId };
        monster.Status = new Status();
        monster.Status.SetHp(100);
        monster.Appearance = new Appearance { CollisionHeight = 24f };
        _entities.RegisterNpc(AttackerId, monster);
        var notify = go.AddComponent<AnimNotifyPlayback>();
        notify.AnimationHint = "gremlin_anim";
        return monster;
    }

    Entity SpawnTarget()
    {
        var go = new GameObject("target-" + TargetId);
        _roots.Add(go);
        var entity = go.AddComponent<MonsterEntity>();
        entity.Identity = new EntityIdentity { Id = TargetId };
        entity.Status = new Status();
        entity.Status.SetHp(100);
        entity.Appearance = new Appearance { CollisionHeight = 24f };
        _entities.RegisterNpc(TargetId, entity);
        return entity;
    }

    void BookHit(Entity attacker, Entity target)
    {
        Hit[] rows = { new Hit(target.Identity.Id, 12, 0) };
        var dto = new AttackDto();
        dto.SetHitList(rows);
        _hits.ArmRemoteMeleeHit(attacker, target, dto);
        Assert.AreEqual(1, RemoteHitCount());
        // Interrupt paths ignore swings booked on the clip-release frame (BookedFrame >= bookedBeforeFrame).
        SetPendingBookedFrame(attacker, Time.frameCount - 1);
    }

    void SetPendingBookedFrame(Entity attacker, int frame)
    {
        FieldInfo field = typeof(HitManager).GetField("_remoteHits", BindingFlags.Instance | BindingFlags.NonPublic);
        var map = (System.Collections.IDictionary)field.GetValue(_hits);
        object pending = map[attacker.Identity.Id];
        Assert.IsNotNull(pending, "expected remote melee hit for attacker " + attacker.Identity.Id);
        FieldInfo booked = pending.GetType().GetField(
            "BookedFrame",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(booked, "RemoteMeleeHit.BookedFrame");
        booked.SetValue(pending, frame);
    }

    static void InvokeReleaseAttackClip(
        AnimNotifyPlayback notify,
        string nextClip,
        float lastNormalized,
        float shotNormalized,
        bool shotFired)
    {
        SetField(notify, "_attackClipId", "atk01");
        SetField(notify, "_ownerAnimation", "gremlin_anim");
        SetField(notify, "_sequence", "atk01");
        SetField(notify, "_lastNormalized", lastNormalized);
        SetField(notify, "_hasLast", true);
        SetField(notify, "_nextAttackShotNormalized", shotNormalized);
        SetField(notify, "_shotFiredThisClip", shotFired);
        MethodInfo release = typeof(AnimNotifyPlayback).GetMethod(
            "ReleaseAttackClip",
            BindingFlags.Instance | BindingFlags.NonPublic);
        release.Invoke(notify, new object[] { nextClip });
    }

    int RemoteHitCount()
    {
        FieldInfo field = typeof(HitManager).GetField("_remoteHits", BindingFlags.Instance | BindingFlags.NonPublic);
        var map = (System.Collections.IDictionary)field.GetValue(_hits);
        return map.Count;
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(target, value);
    }

    void SetWorldField(string name, object value)
    {
        FieldInfo field = typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(_world, value);
    }

    void SetHitsField(string name, object value)
    {
        FieldInfo field = typeof(HitManager).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(_hits, value);
    }

    sealed class Recorder : ICombatSoundSink, ICombatReactionSink
    {
        public readonly List<CombatSoundCue> Cues = new List<CombatSoundCue>();
        public float Now;

        public bool Play(CombatSoundCue cue)
        {
            Cues.Add(cue);
            return true;
        }

        public void ShowHitReaction(object target, int targetId, bool crit, bool shielded) { }

        public int Count(CombatCueKind kind)
        {
            int n = 0;
            for (int i = 0; i < Cues.Count; i++)
            {
                if (Cues[i].Kind == kind)
                    n++;
            }

            return n;
        }
    }
}