using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>#2970: combat hit presentation must not spawn floating damage/miss/crit text; pipeline + deferred HP unchanged.</summary>
public sealed class NoFloatingCombatDamageEditModeTests
{
    const int AttackerId = 971001;
    const int TargetId = 971002;
    const int GoneTargetId = 971003;
    const int SecondTargetId = 971004;
    const int Hurricane = 1239;

    const byte FlagCrit = 0x20;
    const byte FlagMiss = 0x80;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;

    CombatFixture _fx;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp() => _fx = new CombatFixture(AttackerId, TargetId);

    [TearDown]
    public void TearDown()
    {
        _fx?.Dispose();
        _fx = null;
    }

    [Test]
    public void Normal_hit_spawns_no_float_text_runs_pipeline_and_deferred_hp_once()
    {
        MonsterEntity mob = _fx.SpawnMonster(971005);
        AssertNoNewFloatUi(() => _fx.PresentRemoteHit(mob, _fx.Target, damage: 42, flags: 0));
        Assert.AreEqual(1, _fx.Rec.WeaponImpactCount());
        Assert.AreEqual(1, _fx.Rec.Reactions.Count);
        Assert.AreEqual(58, _fx.Target.Status.GetHp(), "deferred HP applies with the presented row");
    }

    [Test]
    public void Critical_hit_spawns_no_float_text_and_one_crit_impact()
    {
        MonsterEntity mob = _fx.SpawnMonster(971006);
        AssertNoNewFloatUi(() => _fx.PresentRemoteHit(mob, _fx.Target, damage: 99, flags: FlagCrit));
        Assert.AreEqual(1, _fx.Rec.WeaponImpactCount());
        Assert.IsTrue(_fx.Rec.HasImpactCrit());
        Assert.AreEqual(1, _fx.Rec.Reactions.Count);
    }

    [Test]
    public void Miss_hit_spawns_no_float_text_and_one_miss_cue()
    {
        MonsterEntity mob = _fx.SpawnMonster(971007);
        AssertNoNewFloatUi(() => _fx.PresentRemoteHit(mob, _fx.Target, damage: 0, flags: FlagMiss));
        Assert.AreEqual(1, _fx.Rec.Count(CombatCueKind.Miss));
        Assert.AreEqual(0, _fx.Rec.WeaponImpactCount());
    }

    [Test]
    public void Spell_hit_row_spawns_no_float_text_and_runs_spell_pipeline_once()
    {
        Hit[] rows = { new Hit(TargetId, 51, 0) };
        SkillDeliveryPlan delivery = _fx.SpellDelivery();
        AssertNoNewFloatUi(() => _fx.Hits.DeliverSkillCastRows(_fx.Caster, Hurricane, 1, rows, delivery));
        Assert.AreEqual(0, _fx.Rec.WeaponImpactCount());
        Assert.AreEqual(1, _fx.Rec.Reactions.Count);
        Assert.AreEqual(1, _fx.Rec.Count(CombatCueKind.TargetDamageVoice));
    }

    [Test]
    public void Dual_hit_presents_twice_without_float_ui()
    {
        Hit[] rows = AttackHitPresentation.BuildHitListFromAttackState(
            TargetId,
            4,
            0,
            new[] { new Fineage.Net.Contract.AttackHitNet { Damage = 7, Flags = FlagCrit } });
        var packet = new AttackDto();
        packet.SetHitList(rows);
        MonsterEntity mob = _fx.SpawnMonster(971008);
        int impactsBefore = _fx.Rec.WeaponImpactCount();
        AssertNoNewFloatUi(() =>
        {
            _fx.Hits.ArmRemoteMeleeHit(mob, _fx.Target, packet);
            _fx.Hits.PresentHitAtAttackShot(mob);
            _fx.Hits.PresentHitAtAttackShot(mob);
        });
        Assert.AreEqual(impactsBefore + 2, _fx.Rec.WeaponImpactCount());
        Assert.AreEqual(2, _fx.Rec.Reactions.Count);
    }

    [Test]
    public void Bow_booked_swing_flush_presents_without_float_ui()
    {
        MonsterEntity mob = _fx.SpawnBowMonster(971010);
        Hit[] rows = { new Hit(TargetId, 15, 0) };
        var packet = new AttackDto();
        packet.SetHitList(rows);
        _fx.Hits.ArmRemoteMeleeHit(mob, _fx.Target, packet);
        int impactsBefore = _fx.Rec.WeaponImpactCount();
        AssertNoNewFloatUi(() => _fx.FlushPendingSwing(mob.Identity.Id));
        Assert.AreEqual(impactsBefore + 1, _fx.Rec.WeaponImpactCount());
    }

    [Test]
    public void Multi_target_spell_rows_present_each_target_without_float_ui()
    {
        _fx.RegisterSecondTarget(SecondTargetId);
        Hit[] rows =
        {
            new Hit(TargetId, 10, 0),
            new Hit(SecondTargetId, 20, FlagCrit),
        };
        SkillDeliveryPlan delivery = _fx.SpellDelivery();
        AssertNoNewFloatUi(() => _fx.Hits.DeliverSkillCastRows(_fx.Caster, Hurricane, 1, rows, delivery));
        Assert.AreEqual(2, _fx.Rec.Reactions.Count);
    }

    [Test]
    public void Spell_row_with_missing_target_skips_without_float_ui_or_throw()
    {
        Hit[] rows = { new Hit(GoneTargetId, 33, 0) };
        SkillDeliveryPlan delivery = _fx.SpellDelivery();
        AssertNoNewFloatUi(() => _fx.Hits.DeliverSkillCastRows(_fx.Caster, Hurricane, 1, rows, delivery));
        Assert.AreEqual(0, _fx.Rec.Reactions.Count);
    }

    [Test]
    public void Spell_rows_with_null_hit_throw_without_spawning_float_ui()
    {
        SkillDeliveryPlan delivery = _fx.SpellDelivery();
        int reactionsBefore = _fx.Rec.Reactions.Count;
        Assert.Throws<System.ArgumentException>(() =>
            DeliverSpellRowsNoFloatUi(_fx.Hits, _fx.Caster, Hurricane, 1, new Hit[] { null }, delivery));
        Assert.AreEqual(reactionsBefore, _fx.Rec.Reactions.Count);
        Assert.Throws<System.ArgumentException>(() =>
            DeliverSpellRowsNoFloatUi(
                _fx.Hits, _fx.Caster, Hurricane, 1, new Hit[] { new Hit(TargetId, 5, 0), null }, delivery));
        Assert.AreEqual(reactionsBefore, _fx.Rec.Reactions.Count);
    }

    [Test]
    public void Missing_melee_target_logs_and_still_returns_true_for_damage_row()
    {
        Hit[] rows = { new Hit(GoneTargetId, 12, 0) };
        var packet = new AttackDto();
        packet.SetHitList(rows);
        bool ok = false;
        AssertNoNewFloatUi(() => ok = PresentPacketHitDirect(null, packet, 0));
        Assert.IsTrue(ok);
    }

    static void AssertNoNewFloatUi(System.Action action)
    {
        int canvasBefore = CountFloatCapableCanvases();
        int textBefore = CountUiTexts();
        action();
        Assert.AreEqual(canvasBefore, CountFloatCapableCanvases(), "unexpected Canvas spawned for combat float text");
        Assert.AreEqual(textBefore, CountUiTexts(), "unexpected uGUI Text spawned for combat float text");
    }

    static int CountFloatCapableCanvases()
    {
        int n = 0;
        foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>(true))
        {
            if (canvas == null)
                continue;
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay || canvas.renderMode == RenderMode.ScreenSpaceCamera)
                n++;
        }

        return n;
    }

    static int CountUiTexts() => Object.FindObjectsOfType<Text>(true).Length;

    static void DeliverSpellRowsNoFloatUi(
        HitManager hits,
        Entity caster,
        int skillId,
        int skillLevel,
        Hit[] rows,
        SkillDeliveryPlan delivery)
    {
        int canvasBefore = CountFloatCapableCanvases();
        int textBefore = CountUiTexts();
        try
        {
            hits.DeliverSkillCastRows(caster, skillId, skillLevel, rows, delivery);
        }
        finally
        {
            Assert.AreEqual(canvasBefore, CountFloatCapableCanvases());
            Assert.AreEqual(textBefore, CountUiTexts());
        }
    }

    bool PresentPacketHitDirect(Entity target, AttackDto packet, int hitIndex)
    {
        MethodInfo method = typeof(HitManager).GetMethod("TryPresentMeleeHitFromAttackPacket", Inst);
        return (bool)method.Invoke(_fx.Hits, new object[] { _fx.Caster, target, packet, hitIndex, false, true });
    }

    sealed class CombatFixture
    {
        public readonly PlayerEntity Caster;
        public readonly UserEntity Target;
        public readonly HitManager Hits;
        public readonly CombatPipelineRecorder Rec = new CombatPipelineRecorder();

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly List<GameObject> _spawned = new List<GameObject>();

        public CombatFixture(int casterId, int targetId)
        {
            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(Rec, Rec, () => Rec.Now));

            _worldGo = new GameObject("no-float-combat-world");
            _world = _worldGo.AddComponent<World>();
            SetWorldField("_entities", _entities);

            var casterGo = new GameObject("caster");
            Caster = casterGo.AddComponent<PlayerEntity>();
            Caster.Identity = new EntityIdentity { Id = casterId };
            _entities.RegisterPlayer(casterId, Caster);

            Target = SpawnUser(targetId);
            Target.Status = new Status();
            Target.Status.SetHp(100);

            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            SetHitsField("_world", _world);
            HitPacketServices.Bind(hits: Hits);
        }

        public Entity RegisterSecondTarget(int objectId) => SpawnUser(objectId);

        public MonsterEntity SpawnMonster(int objectId)
        {
            var go = new GameObject("monster-" + objectId);
            var monster = go.AddComponent<MonsterEntity>();
            monster.Identity = new EntityIdentity { Id = objectId };
            monster.Appearance = new Appearance { CollisionHeight = 24f };
            monster.Status = new Status();
            monster.Status.SetHp(100);
            _entities.RegisterNpc(objectId, monster);
            _spawned.Add(go);
            return monster;
        }

        public MonsterEntity SpawnBowMonster(int objectId)
        {
            MonsterEntity monster = SpawnMonster(objectId);
            var gear = monster.gameObject.AddComponent<MonsterGear>();
            gear.Initialize(objectId, CharacterRaceAnimation.MOrc);
            SetEntityGear(monster, gear);
            CombatStyleProfile bow = CombatStyleProfileResolver.ResolveForWeaponType(WeaponType.bow);
            typeof(Gear).GetMethod("ApplyCombatStyleProfile", Inst).Invoke(gear, new object[] { bow });
            return monster;
        }

        public void PresentRemoteHit(MonsterEntity attacker, Entity target, int damage, byte flags)
        {
            DeferredTargetHp.ClearAll();
            int targetId = target.Identity.Id;
            Hit[] rows = { new Hit(targetId, damage, flags) };
            var packet = new AttackDto();
            packet.SetHitList(rows);
            Hits.ArmRemoteMeleeHit(attacker, target, packet);
            if (flags != FlagMiss && damage > 0)
                DeferredTargetHp.TryHoldHpDrop(target, targetId, target.Status.GetHp() - damage, 0f);
            FlushPendingSwing(attacker.Identity.Id);
        }

        UserEntity SpawnUser(int objectId)
        {
            var go = new GameObject("target-" + objectId);
            var entity = go.AddComponent<UserEntity>();
            entity.Identity = new EntityIdentity { Id = objectId };
            entity.Appearance = new Appearance { CollisionHeight = 24f };
            entity.Status = new Status();
            entity.Status.SetHp(100);
            _entities.TryRegisterUser(objectId, entity);
            _spawned.Add(go);
            return entity;
        }

        public SkillDeliveryPlan SpellDelivery()
        {
            MagicSkillUseDto use = new MagicSkillUseDto();
            use.InitFromNet(Caster.Identity.Id, Target.Identity.Id, Hurricane, 1, 1200, 2200, 0, 0, 0, 0, 0, 0, 0);
            using var timing = new SkillPlanRealTiming(use.AttackerObjId, "MMagic");
            SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
            AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
            SkillExecutionPlan plan = timing.Build(use, kind, combo.GetAnimCycle(), () => DualBody(timing));
            SkillCastSnapshot snap = SkillCastSnapshot.Capture(
                new SkillCastId(use.AttackerObjId, 1),
                use,
                new SkillActorProfile(new EntityHandle(use.AttackerObjId, 1), "MMagic", timing.WeaponToken, false),
                () => SkillCastTargetCapture.FromMagic(use, use.AttackerObjId));
            return SkillTimelinePlanResolver.Build(snap, plan).Delivery;
        }

        static SkillBodyProfile DualBody(SkillPlanRealTiming fixture) =>
            new SkillBodyProfile(
                new EntityHandle(fixture.ObjectId, 1), fixture.Race, fixture.WeaponToken, _ => true, _ => null,
                new SkillAnimationMissLog(new UnityConsoleMissSink()));

        public void FlushPendingSwing(int attackerId)
        {
            MethodInfo flush = typeof(HitManager).GetMethod("PresentRemainingHits", Inst);
            flush.Invoke(Hits, new object[] { attackerId, "editmode-test", null });
        }

        void SetWorldField(string name, object value) =>
            typeof(World).GetField(name, Inst).SetValue(_world, value);

        void SetHitsField(string name, object value) =>
            typeof(HitManager).GetField(name, Inst).SetValue(Hits, value);

        static void SetEntityGear(Entity entity, Gear gear) =>
            typeof(Entity).GetField("_gear", Inst).SetValue(entity, gear);

        public void Dispose()
        {
            HitPacketServices.Bind(hits: null);
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            DeferredTargetHp.ClearAll();
            if (Caster != null)
                Object.DestroyImmediate(Caster.gameObject);
            if (Target != null)
                Object.DestroyImmediate(Target.gameObject);
            if (Hits != null)
                Object.DestroyImmediate(Hits.gameObject);
            if (_worldGo != null)
                Object.DestroyImmediate(_worldGo);
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }

            _spawned.Clear();
        }

        internal sealed class CombatPipelineRecorder : ICombatSoundSink, ICombatReactionSink
        {
            public readonly List<CombatSoundCue> Cues = new List<CombatSoundCue>();
            public readonly List<string> Reactions = new List<string>();
            public float Now;

            public bool Play(CombatSoundCue cue)
            {
                Cues.Add(cue);
                return true;
            }

            public void ShowHitReaction(object target, int targetId, bool crit, bool shielded) =>
                Reactions.Add(targetId + (crit ? ":crit" : ""));

            public int WeaponImpactCount()
            {
                int n = 0;
                foreach (CombatSoundCue cue in Cues)
                {
                    if (cue.Kind is CombatCueKind.Impact or CombatCueKind.ImpactCrit or CombatCueKind.ShieldBlock)
                        n++;
                }

                return n;
            }

            public bool HasImpactCrit()
            {
                foreach (CombatSoundCue cue in Cues)
                {
                    if (cue.Kind == CombatCueKind.ImpactCrit)
                        return true;
                }

                return false;
            }

            public int Count(CombatCueKind kind)
            {
                int n = 0;
                foreach (CombatSoundCue cue in Cues)
                {
                    if (cue.Kind == kind)
                        n++;
                }

                return n;
            }
        }
    }
}