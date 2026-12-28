using System.Collections.Generic;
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
        _fx.HoldHp(_fx.Target, TargetA, 55);
        _fx.PresentWeaponRows(PowerStrike, rows);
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
        _fx.HoldHp(_fx.Target, TargetA, 70);
        _fx.HoldHp(second, TargetB, 50);
        _fx.PresentWeaponRows(PowerStrike, rows);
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

    sealed class SkillSwingFixture : System.IDisposable
    {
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

        public void PresentWeaponRows(int skillId, Hit[] rows)
        {
            DeferredTargetHp.ClearAll();
            Rec.Reactions.Clear();
            Rec.Cues.Clear();
            Hits.PresentSkillHitRows(Caster, skillId, 1, rows, "cl6-shot-plan");
            var packet = new AttackDto();
            packet.InitFromNet(CasterId, rows[0].TargetId, rows[0].Damage, rows[0].Flags, 0, 0, 0, 0, 0, 0);
            packet.SetHitList(rows);
            LastPacket = packet;
        }

        void SetWorldField(string name, object value) =>
            typeof(World).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(_world, value);

        void SetHitsField(string name, object value) =>
            typeof(HitManager).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(Hits, value);

        public void HoldHp(Entity entity, int id, int hpAfterHit) =>
            DeferredTargetHp.TryHoldHpDrop(entity, id, hpAfterHit, 0f);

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
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }

            if (_worldGo != null)
                Object.DestroyImmediate(_worldGo);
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