using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>CL-6: weapon skill rows must carry a shot plan with the packet (PresentSkillHitRows).</summary>
public sealed class AttackSkillShotPlanEditModeTests
{
    const int CasterId = 973001;
    const int TargetA = 973002;
    const int TargetB = 973003;
    const int PowerStrike = 3;
    const int PowerShot = 56;

    SkillSwingFixture _fx;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp() => _fx = new SkillSwingFixture();

    [TearDown]
    public void TearDown()
    {
        _fx?.Dispose();
        _fx = null;
    }

    [Test]
    public void Weapon_skill_one_target_presents_once_and_releases_held_hp()
    {
        Hit[] rows = { new Hit(TargetA, 33, 0) };
        _fx.PresentWeaponRows(PowerStrike, rows, () => _fx.HoldHp(_fx.Target, TargetA, 55));
        Assert.AreEqual(1, AttackHitPresentation.ShotPlan(_fx.LastPacket).ShotCount);
        Assert.AreEqual(1, _fx.Rec.Reactions.Count);
        Assert.AreEqual(55, _fx.Target.Status.GetHp());
    }

    [Test]
    public void Weapon_skill_multi_target_one_shot_each_victim_once()
    {
        Entity second = _fx.RegisterSecondTarget(TargetB);
        Hit[] rows =
        {
            new Hit(TargetA, 10, 0),
            new Hit(TargetB, 20, 0)
        };
        _fx.PresentWeaponRows(PowerStrike, rows, () =>
        {
            _fx.HoldHp(_fx.Target, TargetA, 70);
            _fx.HoldHp(second, TargetB, 50);
        });
        Assert.AreEqual(1, AttackHitPresentation.ShotPlan(_fx.LastPacket).ShotCount);
        Assert.AreEqual(2, _fx.Rec.Reactions.Count);
        Assert.AreEqual(70, _fx.Target.Status.GetHp());
        Assert.AreEqual(50, second.Status.GetHp());
    }

    [Test]
    public void Bow_weapon_skill_builds_shot_plan_without_nre()
    {
        Hit[] rows = { new Hit(TargetA, 44, 0) };
        _fx.PresentWeaponRows(PowerShot, rows);
        Assert.AreEqual(1, AttackHitPresentation.ShotPlan(_fx.LastPacket).ShotCount);
        Assert.AreEqual(1, _fx.Rec.Reactions.Count);
    }

    sealed class SkillSwingFixture : IDisposable
    {
        static readonly BindingFlags InstAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Type RemoteMeleeHitType =
            typeof(HitManager).GetNestedType("RemoteMeleeHit", BindingFlags.Public | BindingFlags.NonPublic);
        static readonly MethodInfo BookDeferredHpRows =
            typeof(HitManager).GetMethod("BookDeferredHpRows", InstAny, binder: null, new[] { RemoteMeleeHitType }, modifiers: null);
        static readonly MethodInfo PresentAllRows =
            typeof(HitManager).GetMethod("PresentAllRows", InstAny, binder: null, new[] { RemoteMeleeHitType, typeof(string) }, modifiers: null);
        static readonly MethodInfo PresentSpellRows =
            typeof(HitManager).GetMethod("PresentSpellRows", InstAny, binder: null, new[] { typeof(Entity), typeof(int), typeof(Hit[]) }, modifiers: null);

        public readonly PlayerEntity Caster;
        public readonly Entity Target;
        public readonly HitManager Hits;
        public AttackDto LastPacket;
        internal readonly SkillRec Rec = new SkillRec();

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly List<GameObject> _spawned = new List<GameObject>();

        public SkillSwingFixture()
        {
            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(Rec, Rec, () => Rec.Now));

            _worldGo = new GameObject("skill-shot-world");
            _world = _worldGo.AddComponent<World>();
            SetWorldField("_entities", _entities);

            var casterGo = new GameObject("caster");
            Caster = casterGo.AddComponent<PlayerEntity>();
            Caster.Identity = new EntityIdentity { Id = CasterId };
            _entities.RegisterPlayer(CasterId, Caster);
            Target = SpawnUser(TargetA);

            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            SetHitsField("_world", _world);
            HitPacketServices.Bind(hits: Hits);
        }

        public Entity RegisterSecondTarget(int objectId) => SpawnUser(objectId);

        Entity SpawnUser(int objectId)
        {
            var go = new GameObject("user-" + objectId);
            var entity = go.AddComponent<UserEntity>();
            entity.Identity = new EntityIdentity { Id = objectId };
            entity.Appearance = new Appearance { CollisionHeight = 24f };
            entity.Status = new Status();
            entity.Status.SetHp(100);
            _entities.TryRegisterUser(objectId, entity);
            _spawned.Add(go);
            return entity;
        }

        /// <summary>
        /// Books weapon skill rows like <see cref="HitManager.PresentSkillHitRows"/>, runs
        /// <paramref name="afterBookBeforePresent"/> (e.g. deferred HP holds), then presents.
        /// </summary>
        public void PresentWeaponRows(int skillId, Hit[] rows, Action afterBookBeforePresent = null)
        {
            DeferredTargetHp.ClearAll();
            Rec.Reactions.Clear();
            Rec.Cues.Clear();

            AttackDto packet = BuildSkillHitPacket(rows);
            LastPacket = packet;
            CombatPipelineRuntime.OnAttackPacket(Caster, packet);

            SkillHitPresentation kind = SkillHitPresentationResolver.Resolve(Caster, skillId, 1, out _);
            if (kind == SkillHitPresentation.Spell)
            {
                PresentSpellRows.Invoke(Hits, new object[] { Caster, skillId, rows });
                return;
            }

            Entity target = _entities.GetOrNull(rows[0].TargetId);
            object swing = Activator.CreateInstance(
                RemoteMeleeHitType,
                InstAny,
                binder: null,
                args: new object[] { Hits },
                culture: null);
            RemoteMeleeHitType.GetField("AttackerId", InstAny).SetValue(swing, CasterId);
            RemoteMeleeHitType.GetField("Attacker", InstAny).SetValue(swing, Caster);
            RemoteMeleeHitType.GetField("Target", InstAny).SetValue(swing, target);
            RemoteMeleeHitType.GetField("SkillId", InstAny).SetValue(swing, skillId);
            RemoteMeleeHitType.GetField("BookedFrame", InstAny).SetValue(swing, Time.frameCount);
            RemoteMeleeHitType.GetProperty("Packet", InstAny).SetValue(swing, packet);
            RemoteMeleeHitType.GetField("HitCount", InstAny).SetValue(swing, rows.Length);
            RemoteMeleeHitType.GetField("Ranged", InstAny)
                .SetValue(swing, CombatStyleEntity.IsRanged(Caster));

            BookDeferredHpRows.Invoke(Hits, new[] { swing });
            afterBookBeforePresent?.Invoke();
            PresentAllRows.Invoke(Hits, new object[] { swing, "cl6-shot-plan" });
        }

        static AttackDto BuildSkillHitPacket(Hit[] rows)
        {
            var packet = new AttackDto();
            Hit first = rows[0];
            packet.InitFromNet(CasterId, first.TargetId, first.Damage, first.Flags, 0, 0, 0, 0, 0, 0);
            packet.SetHitList(rows);
            return packet;
        }

        void SetWorldField(string name, object value) =>
            typeof(World).GetField(name, InstAny).SetValue(_world, value);

        void SetHitsField(string name, object value) =>
            typeof(HitManager).GetField(name, InstAny).SetValue(Hits, value);

        public void HoldHp(Entity entity, int id, int hpAfterHit) =>
            DeferredTargetHp.TryHoldHpDrop(entity, id, hpAfterHit, 0f);

        public void Dispose()
        {
            HitPacketServices.Bind(hits: null);
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            DeferredTargetHp.ClearAll();
            if (Caster != null)
                UnityEngine.Object.DestroyImmediate(Caster.gameObject);
            if (Target != null)
                UnityEngine.Object.DestroyImmediate(Target.gameObject);
            if (Hits != null)
                UnityEngine.Object.DestroyImmediate(Hits.gameObject);
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }

            if (_worldGo != null)
                UnityEngine.Object.DestroyImmediate(_worldGo);
        }

        internal sealed class SkillRec : ICombatSoundSink, ICombatReactionSink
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
        }
    }
}