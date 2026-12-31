using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3053 PR2 (C+D): spawn/defer charge packets, attach fallback audio, beast mesh soulshot alias guard.</summary>
public sealed class WeaponCharge3053Pr2EditModeTests
{
    const int SummonId = 620_031;
    const int BeastSoulSkillId = 2033;
    const int BeastSpiritSkillId = 2008;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly AudioClip StubClip = AudioClip.Create("weapon-charge-pr2-stub", 4410, 1, 44100, false);

    int _castPlays;
    int _shotPlays;
    Func<string, AudioClip> _prevLoad;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void BindAudio()
    {
        _castPlays = 0;
        _shotPlays = 0;
        WeaponChargeSkillPlayback.TestActivationPlayCount = 0;
        WeaponChargeSkillPlayback.TestLastImpactSkillId = 0;
        _prevLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
        {
            if (path != null)
            {
                if (path.IndexOf("cast", StringComparison.OrdinalIgnoreCase) >= 0)
                    _castPlays++;
                if (path.IndexOf("shot", StringComparison.OrdinalIgnoreCase) >= 0)
                    _shotPlays++;
            }

            return StubClip;
        };
    }

    [TearDown]
    public void RestoreAudio() => InterludeSfxBridge.LoadClip = _prevLoad;

    /// <summary>
    /// Symptom 1 trace: MagicSkillUse(2033) arrives before NpcInfo spawn completes → TryDeferCastUse queues the charge;
    /// OnEntityRegistered → FlushPendingCastPackets must run WeaponChargeApply (not melee consume / cast shot audio).
    /// Before PR2, Play() returned early when soulshot1 was missing (no activation cast SFX), leaving only later melee consume
    /// (shot token) audible — wrong retail phase.
    /// </summary>
    [Test]
    public void Symptom1_deferred_beast_charge_before_spawn_plays_activation_cast_not_impact_shot()
    {
        Vector3 spawnPos = new Vector3(10f, 0f, 5f);
        using SpawnDeferFixture fx = new SpawnDeferFixture(SummonId, spawnPos);
        MagicSkillUseDto charge = BeastChargeFromNet(BeastSoulSkillId, SummonId);
        fx.Apply.NoteExpectedSpawn(SummonId);
        fx.Apply.MagicSkillUse(charge);
        Assert.AreEqual(1, fx.PendingCastEventCount(SummonId));
        fx.SetCastEventArrival(SummonId, 0, Time.realtimeSinceStartupAsDouble - 0.02d);

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[WeaponCharge\\] cannot attach"));
        fx.RegisterSummon();

        Assert.IsTrue(fx.Entity.IsSoulshotCharged);
        Assert.Greater(_castPlays, 0, "activation must play SkillSoundGrp cast token at summon position");
        Assert.AreEqual(0, _shotPlays, "activation must not play shot/consume token");
        Assert.AreEqual(0, WeaponChargeSkillPlayback.TestLastImpactSkillId);
    }

    [Test]
    public void Missing_soulshot_alias_logs_once_plays_activation_at_summon_position_skips_vfx()
    {
        MonsterEntity summon = SummonAt(SummonId, new Vector3(4f, 0f, 2f));
        try
        {
            var effectsGo = new GameObject("effects");
            var effects = effectsGo.AddComponent<EffectManager>();
            ControllerPacketServices.Bind(effects: effects);
            int effectId = WeaponChargeSkill.EffectId(ShotUser.Beast, WeaponChargeShot.Soulshot, BeastSoulSkillId);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[WeaponCharge\\] cannot attach"));
            MagicSkillUseDto dto = BeastChargeFromNet(BeastSoulSkillId, SummonId);
            WeaponChargeSkillPlayback.Play(effects, summon, dto);
            Assert.Greater(_castPlays, 0);
            Assert.AreEqual(0, effects.transform.childCount, "missing attach must skip charge VFX parenting");
        }
        finally
        {
            ControllerPacketServices.Bind(effects: null);
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Late_deferred_charge_sets_flags_without_replaying_activation_sound()
    {
        MonsterEntity summon = SummonAt(SummonId, Vector3.one);
        try
        {
            MagicSkillUseDto dto = BeastChargeFromNet(BeastSpiritSkillId, SummonId);
            _castPlays = 0;
            WeaponChargeSkillPlayback.TestActivationPlayCount = 0;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[WeaponCharge\\] cannot attach"));
            Assert.IsTrue(WeaponChargeApply.TryApplyDeferred(summon, dto, WeaponChargeDeferRules.LateActivationThresholdMs));
            Assert.IsTrue(summon.IsSpiritshotCharged);
            Assert.AreEqual(0, WeaponChargeSkillPlayback.TestActivationPlayCount);
            Assert.AreEqual(0, _castPlays);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Stale_deferred_charge_dropped_when_already_consumed()
    {
        MonsterEntity summon = SummonAt(SummonId, Vector3.zero);
        try
        {
            MagicSkillUseDto dto = BeastChargeFromNet(BeastSoulSkillId, SummonId);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[WeaponCharge\\] cannot attach"));
            WeaponChargeApply.Apply(summon, dto);
            WeaponChargePresentation.PlayMeleeSoulshotConsume(summon);
            Assert.IsFalse(summon.IsSoulshotCharged);
            _castPlays = 0;
            Assert.IsFalse(
                WeaponChargeApply.TryApplyDeferred(summon, dto, WeaponChargeDeferRules.StaleDropMs + 1),
                "stale replay after consume must drop, not re-charge silently");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(summon.gameObject);
        }
    }

    [Test]
    public void Two_deferred_same_skill_charges_both_removed_from_queue_and_apply_state()
    {
        using SpawnDeferFixture fx = new SpawnDeferFixture(SummonId, Vector3.up * 2f);
        fx.Apply.NoteExpectedSpawn(SummonId);
        fx.Apply.MagicSkillUse(BeastChargeFromNet(BeastSoulSkillId, SummonId));
        fx.Apply.MagicSkillUse(BeastChargeFromNet(BeastSoulSkillId, SummonId));
        Assert.AreEqual(2, fx.PendingCastEventCount(SummonId));
        double now = Time.realtimeSinceStartupAsDouble;
        fx.SetCastEventArrival(SummonId, 0, now - 0.08d);
        fx.SetCastEventArrival(SummonId, 1, now - 0.04d);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[WeaponCharge\\] cannot attach"));
        fx.RegisterSummon();
        Assert.AreEqual(0, fx.PendingCastEventCount(SummonId));
        Assert.IsTrue(fx.Entity.IsSoulshotCharged);
    }

    [Test]
    public void All_pet_and_summon_prefabs_expose_soulshot_alias_or_report()
    {
        string npcgrp = WeaponChargeBeastMeshCatalog.ReadNpcgrpText();
        Assume.That(!string.IsNullOrEmpty(npcgrp), "Npcgrp.txt missing");
        string indexPath = Path.Combine(Application.streamingAssetsPath, NpcPrefabIndex.RelativePath);
        Assume.That(File.Exists(indexPath), "NpcPrefabIndex.json missing");
        NpcPrefabIndex.ClearForTests();

        var missing = new List<string>();
        foreach (string mesh in WeaponChargeBeastMeshCatalog.EnumerateBeastChargeMeshes(npcgrp))
        {
            if (!NpcPrefabIndex.TryGetResourcesPath(mesh, out string resourcesPath))
            {
                missing.Add(mesh + " (no prefab index entry)");
                continue;
            }

            GameObject prefab = Resources.Load<GameObject>(resourcesPath);
            if (prefab == null)
            {
                missing.Add(mesh + " (Resources.Load failed: " + resourcesPath + ")");
                continue;
            }

            if (!WeaponChargeBeastMeshCatalog.HierarchyHasSoulshotAlias(prefab.transform))
                missing.Add(mesh + " (" + resourcesPath + ")");
        }

        if (missing.Count == 0)
            return;

        var report = new StringBuilder();
        report.Append("[WeaponCharge] beast/pet meshes missing soulshot1/soulshot2 (activation audio still plays at pawn position):");
        for (int i = 0; i < missing.Count; i++)
            report.Append(" | ").Append(missing[i]);
        Debug.LogError(report.ToString());
    }

    static MagicSkillUseDto BeastChargeFromNet(int skillId, int objectId) =>
        MagicSkillUseDto.FromNet(new MagicSkillUseNetMsg
        {
            CasterObjectId = objectId,
            TargetObjectId = objectId,
            SkillId = skillId,
            SkillLevel = 1,
        });

    static MonsterEntity SummonAt(int objectId, Vector3 pos)
    {
        var go = new GameObject("summon-" + objectId);
        go.transform.position = pos;
        var summon = go.AddComponent<MonsterEntity>();
        summon.Identity = new EntityIdentity { Id = objectId, Owned = true };
        return summon;
    }

    sealed class SpawnDeferFixture : IDisposable
    {
        public readonly MonsterEntity Entity;
        public readonly WorldPacketApply Apply;
        public readonly World World;

        readonly GameObject _worldGo;
        readonly GameObject _mgrGo;
        readonly WorldEntityRegistry<Entity> _entities;
        readonly EntityActionMachine _actions;

        public SpawnDeferFixture(int objectId, Vector3 spawnPos)
        {
            _entities = new WorldEntityRegistry<Entity>();
            _mgrGo = new GameObject("gm");
            var manager = _mgrGo.AddComponent<GameManager>();
            manager.WorldSpawnReady = true;

            _worldGo = new GameObject("world");
            World = _worldGo.AddComponent<World>();
            typeof(World).GetField("_entities", Inst).SetValue(World, _entities);
            typeof(World).GetField("_pendingAsyncNpcSpawns", Inst).SetValue(World, new HashSet<int> { objectId });

            _actions = new EntityActionMachine(null, null, null, null, null);
            ControllerPacketServices.Bind(gameWorld: World);
            EntityActionPacketServices.Bind(actions: _actions);
            var effectsGo = new GameObject("effects");
            effectsGo.AddComponent<EffectManager>();
            ControllerPacketServices.Bind(effects: effectsGo.GetComponent<EffectManager>());

            Apply = new WorldPacketApply(null, null, null, null, new MonsterWorldApply(_actions), null, manager, null, null);
            typeof(World).GetField("_worldApply", Inst).SetValue(World, Apply);
            WorldApplyPacketServices.Bind(gameWorld: World, manager: manager, worldApply: Apply);

            var mobGo = new GameObject("summon");
            mobGo.transform.position = spawnPos;
            Entity = mobGo.AddComponent<MonsterEntity>();
            Entity.Identity = new EntityIdentity { Id = objectId, Owned = true };
            Entity.Status = new Status();
            Entity.Stats = new Stats();
            Entity.Status.SetHp(100);
        }

        public void RegisterSummon()
        {
            _entities.RegisterNpc(Entity.Identity.Id, Entity);
            typeof(World).GetField("_pendingAsyncNpcSpawns", Inst).GetValue(World);
            var pending = (HashSet<int>)typeof(World).GetField("_pendingAsyncNpcSpawns", Inst).GetValue(World);
            pending.Remove(Entity.Identity.Id);
            Apply.NoteExpectedSpawn(Entity.Identity.Id);
            World.RegisterNpc(Entity);
            Apply.CompleteAsyncNpcSpawn(Entity.Identity.Id);
        }

        public int PendingCastEventCount(int objectId)
        {
            FieldInfo tracks = typeof(WorldPacketApply).GetField("_pendingCastTracks", Inst);
            var dict = (IDictionary)tracks.GetValue(Apply);
            if (!dict.Contains(objectId))
                return 0;
            object track = dict[objectId];
            FieldInfo events = track.GetType().GetField("Events", Inst);
            var list = (IList)events.GetValue(track);
            return list.Count;
        }

        public void SetCastEventArrival(int objectId, int index, double realtime)
        {
            FieldInfo tracks = typeof(WorldPacketApply).GetField("_pendingCastTracks", Inst);
            var dict = (IDictionary)tracks.GetValue(Apply);
            object track = dict[objectId];
            FieldInfo events = track.GetType().GetField("Events", Inst);
            var list = (IList)events.GetValue(track);
            object entry = list[index];
            FieldInfo arrival = entry.GetType().GetField("ArrivalRealtime", Inst);
            arrival.SetValue(entry, realtime);
        }

        public void Dispose()
        {
            ControllerPacketServices.Bind(effects: null);
            WorldApplyPacketServices.Bind(gameWorld: null, worldApply: null);
            EntityActionPacketServices.Bind(actions: null);
            ControllerPacketServices.Bind(gameWorld: null);
            if (Entity != null)
                UnityEngine.Object.DestroyImmediate(Entity.gameObject);
            if (_worldGo != null)
                UnityEngine.Object.DestroyImmediate(_worldGo);
            if (_mgrGo != null)
                UnityEngine.Object.DestroyImmediate(_mgrGo);
        }
    }
}