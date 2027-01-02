using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2707 — potion MagicSkillUse plays skillsoundgrp cast once via WorldPacketApply.ApplyMagicSkillUseNow.</summary>
public sealed class PotionUseSoundEditModeTests
{
    const int LocalHeroId = 2_707_001;
    const int RemoteUserId = 2_707_002;
    const int DeferredNpcId = 2_707_003;

    static readonly AudioClip StubClip = AudioClip.Create("potion-use-2707-stub", 800, 1, 8000, false);
    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;

    readonly List<(int casterId, Vector3 pos, bool isHero, AudioClip clip, float vol)> _castPlays =
        new List<(int, Vector3, bool, AudioClip, float)>();

    Func<string, AudioClip> _prevLoad;
    Action<int, Vector3, bool, AudioClip, float> _prevPlayCast;
    EffectManager _prevEffects;
    PlayerEntity _prevLocal;

    World _world;
    WorldEntityRegistry<Entity> _entities;
    WorldPacketApply _apply;
    GameObject _effectsGo;
    GameObject _heroGo;
    GameObject _mgrGo;

    [OneTimeSetUp]
    public void BindTables()
    {
        EditModeSkillgrp.Bind();
        MethodInfo ensureGrp = typeof(SkillCastSound).GetMethod(
            "EnsureGrpLoaded", BindingFlags.Static | BindingFlags.NonPublic);
        ensureGrp?.Invoke(null, null);
    }

    [SetUp]
    public void SetUp()
    {
        _castPlays.Clear();
        _prevLoad = InterludeSfxBridge.LoadClip;
        _prevPlayCast = InterludeSfxBridge.PlayCastForCaster;
        InterludeSfxBridge.LoadClip = _ => StubClip;
        InterludeSfxBridge.PlayCastForCaster = (casterId, pos, isHero, clip, vol) =>
            _castPlays.Add((casterId, pos, isHero, clip, vol));

        _entities = new WorldEntityRegistry<Entity>();
        _mgrGo = new GameObject("potion-2707-gm");
        _mgrGo.AddComponent<GameManager>().WorldSpawnReady = true;

        var worldGo = new GameObject("potion-2707-world");
        _world = worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", Inst).SetValue(_world, _entities);
        if (typeof(World).GetField("_pendingAsyncNpcSpawns", Inst).GetValue(_world) == null)
            typeof(World).GetField("_pendingAsyncNpcSpawns", Inst).SetValue(_world, new HashSet<int>());

        _prevLocal = DomainPacketServices.LocalPlayer;
        var playerApply = new PlayerWorldApply();
        _apply = new WorldPacketApply(
            null, null, playerApply, null, new MonsterWorldApply(new EntityActionMachine(null, null, null, null, null)),
            new UserWorldApply(new EntityActionMachine(null, null, null, null, null)), null, null, null);
        _effectsGo = new GameObject("potion-2707-effects");
        var effects = _effectsGo.AddComponent<EffectManager>();
        _prevEffects = ControllerPacketServices.Effects;
        ControllerPacketServices.Bind(gameWorld: _world, effects: effects);
        WorldApplyPacketServices.Bind(gameWorld: _world, worldApply: _apply);
        typeof(World).GetField("_worldApply", Inst).SetValue(_world, _apply);

        _heroGo = new GameObject("local-hero");
        var hero = _heroGo.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = LocalHeroId };
        hero.Status = new Status();
        hero.Status.SetHp(100);
        hero.transform.position = new Vector3(1f, 0f, 2f);
        _entities.RegisterPlayer(LocalHeroId, hero);
        DomainPacketServices.Bind(localPlayer: hero);
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.LoadClip = _prevLoad;
        InterludeSfxBridge.PlayCastForCaster = _prevPlayCast;
        DomainPacketServices.Bind(localPlayer: _prevLocal);
        ControllerPacketServices.Bind(gameWorld: null, effects: _prevEffects);
        WorldApplyPacketServices.Bind(gameWorld: null, worldApply: null);
        if (_effectsGo != null)
            UnityEngine.Object.DestroyImmediate(_effectsGo);
        if (_heroGo != null)
            UnityEngine.Object.DestroyImmediate(_heroGo);
        if (_world != null)
            UnityEngine.Object.DestroyImmediate(_world.gameObject);
        if (_mgrGo != null)
            UnityEngine.Object.DestroyImmediate(_mgrGo);
        _world = null;
        _entities = null;
        _apply = null;
        _effectsGo = null;
        _heroGo = null;
        _mgrGo = null;
    }

    static MagicSkillUseDto PotionUse(int casterId, int skillId, int level = 1)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(casterId, casterId, skillId, level, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    [TestCase(2031)]
    [TestCase(2032)]
    [TestCase(2037)]
    public void Healing_potions_play_cast_cue_exactly_once_per_use(int skillId)
    {
        _apply.MagicSkillUse(PotionUse(LocalHeroId, skillId));
        Assert.AreEqual(1, _castPlays.Count, "skillId=" + skillId);
        Assert.AreEqual(LocalHeroId, _castPlays[0].casterId);
        Assert.IsTrue(_castPlays[0].isHero);
        Assert.AreSame(StubClip, _castPlays[0].clip);
        Assert.AreEqual(_heroGo.transform.position, _castPlays[0].pos);
    }

    [TestCase(2031, "SkillSound.potion")]
    [TestCase(2032, "SkillSound.potion")]
    [TestCase(2037, "SkillSound.potion")]
    public void Healing_potion_skillsoundgrp_cast_resolves_interlude_token(int skillId, string expectedToken)
    {
        MethodInfo tryGetRow = typeof(SkillCastSound).GetMethod(
            "TryGetRow", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(tryGetRow, "SkillCastSound.TryGetRow");
        object[] args = { skillId, 1, null };
        Assert.IsTrue((bool)tryGetRow.Invoke(null, args), "skillsoundgrp row skillId=" + skillId + " level=1");
        object row = args[2];
        Assert.NotNull(row);
        FieldInfo castCueField = row.GetType().GetField("CastCue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(castCueField);
        object castCue = castCueField.GetValue(row);
        FieldInfo tokenField = castCue.GetType().GetField("Token", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        FieldInfo clipField = castCue.GetType().GetField("Clip", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(tokenField);
        Assert.NotNull(clipField);
        Assert.AreEqual(expectedToken, tokenField.GetValue(castCue));
        Assert.AreEqual("potion", clipField.GetValue(castCue));
    }

    [Test]
    public void Rapid_successive_potion_uses_each_play_cast_once()
    {
        _apply.MagicSkillUse(PotionUse(LocalHeroId, 2031));
        _apply.MagicSkillUse(PotionUse(LocalHeroId, 2032));
        _apply.MagicSkillUse(PotionUse(LocalHeroId, 2037));
        Assert.AreEqual(3, _castPlays.Count);
    }

    [Test]
    public void Remote_caster_plays_at_caster_world_position()
    {
        var remoteGo = new GameObject("remote-user");
        var remote = remoteGo.AddComponent<UserEntity>();
        remote.Identity = new EntityIdentity { Id = RemoteUserId };
        remote.transform.position = new Vector3(9f, 0f, -4f);
        _entities.TryRegisterUser(RemoteUserId, remote);

        _apply.MagicSkillUse(PotionUse(RemoteUserId, 2031));

        Assert.AreEqual(1, _castPlays.Count);
        Assert.AreEqual(RemoteUserId, _castPlays[0].casterId);
        Assert.AreEqual(remote.transform.position, _castPlays[0].pos);
        Assert.IsFalse(_castPlays[0].isHero);
        UnityEngine.Object.DestroyImmediate(remoteGo);
    }

    [Test]
    public void Unknown_potion_skill_logs_missing_skillsoundgrp_row()
    {
        const int catalogPotionWithoutGrp = 2060;
        var hero = DomainPacketServices.LocalPlayer;
        MagicSkillUseDto dto = PotionUse(LocalHeroId, catalogPotionWithoutGrp);
        Assert.AreEqual(MagicSkillUseKind.Potion, dto.Kind);
        LogAssert.Expect(LogType.Error, new Regex("\\[PotionUse\\] SkillSoundGrp missing skillId=2060"));
        SkillCastSound.PlayPotionUse(hero, dto);
        Assert.AreEqual(0, _castPlays.Count);
    }

    [Test]
    public void PresentLocal_does_not_play_potion_cast_audio()
    {
        var hero = DomainPacketServices.LocalPlayer;
        MagicSkillPresentation.PresentLocal(hero, PotionUse(LocalHeroId, 2031));
        Assert.AreEqual(0, _castPlays.Count);
    }

    [Test]
    public void Deferred_potion_does_not_replay_stale_use_sound_after_spawn()
    {
        var pending = new HashSet<int> { DeferredNpcId };
        typeof(World).GetField("_pendingAsyncNpcSpawns", Inst).SetValue(_world, pending);

        _apply.NoteExpectedSpawn(DeferredNpcId);
        _apply.MagicSkillUse(PotionUse(DeferredNpcId, 2031));
        Assert.AreEqual(0, _castPlays.Count, "deferred use must not play before spawn");
        Assert.AreEqual(1, PendingCastEventCount(DeferredNpcId), "potion use must queue until spawn");

        var mobGo = new GameObject("deferred-mob");
        try
        {
            var mob = mobGo.AddComponent<MonsterEntity>();
            mob.Identity = new EntityIdentity { Id = DeferredNpcId };
            mob.Status = new Status();
            mob.Status.SetHp(100);
            mob.transform.position = Vector3.zero;
            _entities.RegisterNpc(DeferredNpcId, mob);
            pending.Remove(DeferredNpcId);
            SetCastEventArrival(DeferredNpcId, 0, Time.realtimeSinceStartupAsDouble - 0.2d);
            _apply.OnEntityRegistered(DeferredNpcId);

            Assert.AreEqual(0, _castPlays.Count, "stale deferred potion must not play cast SFX");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mobGo);
        }
    }

    [Test]
    public void Only_ApplyMagicSkillUseNow_invokes_PlayPotionUse_in_game_assemblies()
    {
        string[] callers = CallersOf(m =>
            m.DeclaringType == typeof(SkillCastSound) && m.Name == nameof(SkillCastSound.PlayPotionUse));
        CollectionAssert.AreEqual(
            new[] { "WorldPacketApply.ApplyMagicSkillUseNow" },
            callers,
            "potion cast SFX is scheduled only from ApplyMagicSkillUseNow:\n  " + string.Join("\n  ", callers));
    }

    [Test]
    public void Every_catalog_potion_with_skillsoundgrp_cast_is_audited()
    {
        string grpJson = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/SkillSoundGrp.json"));
        var grpRoot = JsonUtility.FromJson<SkillSoundGrpDto>(grpJson);
        var byKey = new Dictionary<(int id, int lv), SkillSoundGrpEntryDto>();
        foreach (SkillSoundGrpEntryDto row in grpRoot.entries)
            byKey[(row.skillId, row.level)] = row;

        var missing = new List<int>();
        foreach (int skillId in CatalogPotionIds())
        {
            if (!byKey.TryGetValue((skillId, 1), out SkillSoundGrpEntryDto row) || string.IsNullOrEmpty(row.cast))
                missing.Add(skillId);
        }

        CollectionAssert.AreEqual(
            new[] { 2060, 2278, 2279, 10001 },
            missing.OrderBy(x => x).ToArray(),
            "catalog potions without level-1 cast token in SkillSoundGrp.json (runtime logs LogError)");
    }

    static IEnumerable<int> CatalogPotionIds()
    {
        string path = Path.Combine(Application.streamingAssetsPath, MagicSkillUseKindCatalog.RelativePath);
        var root = JsonUtility.FromJson<MagicSkillUseKindsDto>(File.ReadAllText(path));
        foreach (MagicSkillUseKindPotionDto row in root.potion)
            yield return row.skillId;
    }

    int PendingCastEventCount(int objectId)
    {
        FieldInfo tracks = typeof(WorldPacketApply).GetField("_pendingCastTracks", Inst);
        var dict = (IDictionary)tracks.GetValue(_apply);
        if (dict == null || !dict.Contains(objectId))
            return 0;
        object track = dict[objectId];
        FieldInfo events = track.GetType().GetField("Events", Inst);
        var list = (IList)events.GetValue(track);
        return list.Count;
    }

    void SetCastEventArrival(int objectId, int index, double realtime)
    {
        FieldInfo tracks = typeof(WorldPacketApply).GetField("_pendingCastTracks", Inst);
        var dict = (IDictionary)tracks.GetValue(_apply);
        Assert.IsTrue(dict.Contains(objectId), "expected a pending cast track for objectId=" + objectId);
        object track = dict[objectId];
        FieldInfo events = track.GetType().GetField("Events", Inst);
        var list = (IList)events.GetValue(track);
        object entry = list[index];
        FieldInfo arrival = entry.GetType().GetField("ArrivalRealtime", Inst);
        arrival.SetValue(entry, realtime);
    }

    static string[] CallersOf(Func<MethodInfo, bool> target) =>
        CastDataSingleWriterEditModeTests.Refs()
            .Where(r => (r.op == OpCodes.Call || r.op == OpCodes.Callvirt || r.op == OpCodes.Ldftn || r.op == OpCodes.Ldvirtftn)
                        && r.target is MethodInfo m
                        && target(m))
            .Select(r => CastDataSingleWriterEditModeTests.OwnerOf(r.method))
            .Distinct()
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();

    [Serializable]
    sealed class SkillSoundGrpDto
    {
        public SkillSoundGrpEntryDto[] entries;
    }

    [Serializable]
    sealed class SkillSoundGrpEntryDto
    {
        public int skillId;
        public int level;
        public string cast;
    }

    [Serializable]
    sealed class MagicSkillUseKindsDto
    {
        public MagicSkillUseKindPotionDto[] potion;
    }

    [Serializable]
    sealed class MagicSkillUseKindPotionDto
    {
        public int skillId;
    }
}