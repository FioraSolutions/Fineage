using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3096 PR2 — <see cref="AudioService.PlayClipAt"/> integration for mix exemptions and eviction.</summary>
public sealed class WorldClipMixPlayClipAt3096EditModeTests
{
    const int LocalHeroId = 1001;
    const int TargetMobId = 2002;
    const float RadiusUu = 50f;
    const float DistantMeters = 20f;

    static readonly BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    GameObject _cameraHost;
    GameObject _audioHost;
    GameObject _playerHost;
    GameObject _mobHost;
    AudioService _audio;
    AudioClip _clip;
    PlayerEntity _hero;
    TargetManager _targets;

    [SetUp]
    public void SetUp()
    {
        _clip = AudioClip.Create("mix_test_clip", 8000, 1, 8000, false);

        _cameraHost = new GameObject("MainCamera");
        _cameraHost.tag = "MainCamera";
        _cameraHost.AddComponent<Camera>();

        _playerHost = new GameObject("LocalHero");
        _hero = _playerHost.AddComponent<PlayerEntity>();
        _hero.Identity = new EntityIdentity { Id = LocalHeroId };
        _playerHost.transform.position = Vector3.zero;
        DomainPacketServices.Bind(localPlayer: _hero);

        _mobHost = new GameObject("TargetMob");
        MonsterEntity mob = _mobHost.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = TargetMobId };
        _mobHost.transform.position = new Vector3(DistantMeters, 0f, 0f);

        _targets = new GameObject("TargetManager3096").AddComponent<TargetManager>();
        TargetPacketServices.Bind(targets: _targets);
        _targets.SetTarget(new ObjectData(_mobHost), "FFFFFF");

        _audioHost = new GameObject("AudioService3096");
        _audio = _audioHost.AddComponent<AudioService>();
        typeof(AudioService).GetMethod("Awake", Priv).Invoke(_audio, null);
        _audio.EnsureClipHierarchy();
    }

    [TearDown]
    public void TearDown()
    {
        TargetPacketServices.Bind(targets: null);
        DomainPacketServices.UnbindGameScope();
        if (_audioHost != null)
            Object.DestroyImmediate(_audioHost);
        if (_targets != null)
            Object.DestroyImmediate(_targets.gameObject);
        if (_mobHost != null)
            Object.DestroyImmediate(_mobHost);
        if (_playerHost != null)
            Object.DestroyImmediate(_playerHost);
        if (_cameraHost != null)
            Object.DestroyImmediate(_cameraHost);
        if (_clip != null)
            Object.DestroyImmediate(_clip);
    }

    [Test]
    public void PlayClipAt_evicts_distant_copy_for_nearby_caster()
    {
        long evictionsBefore = UnityClipMixMetrics.MixEvictions;
        int clipId = _clip.GetInstanceID();
        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
        {
            Assert.IsTrue(PlayWorld(_clip, DistantPos(), ownerId: 500 + i), "distant fill #" + i);
        }

        AudioEmitterPool pool = GetPool();
        WorldClipMixLedger ledger = GetLedger();
        Assert.AreEqual(WorldClipMixPolicy.MaxSimultaneousPerClip, pool.ActiveWorld);
        Assert.AreEqual(WorldClipMixPolicy.MaxSimultaneousPerClip, ledger.CappedActiveCountForClip(clipId));

        Assert.IsTrue(PlayWorld(_clip, new Vector3(3f, 0f, 0f), ownerId: 900));
        Assert.AreEqual(WorldClipMixPolicy.MaxSimultaneousPerClip, pool.ActiveWorld);
        Assert.AreEqual(WorldClipMixPolicy.MaxSimultaneousPerClip, ledger.CappedActiveCountForClip(clipId));
        Assert.Greater(UnityClipMixMetrics.MixEvictions, evictionsBefore);
    }

    [Test]
    public void PlayClipAt_current_target_play_is_not_blocked_by_per_clip_cap()
    {
        int clipId = _clip.GetInstanceID();
        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
            Assert.IsTrue(PlayWorld(_clip, DistantPos(), ownerId: 600 + i));

        AudioEmitterPool pool = GetPool();
        WorldClipMixLedger ledger = GetLedger();
        int cappedBefore = ledger.CappedActiveCountForClip(clipId);
        int worldBefore = pool.ActiveWorld;

        Assert.IsTrue(PlayWorld(_clip, DistantPos(), ownerId: TargetMobId));
        Assert.AreEqual(cappedBefore, ledger.CappedActiveCountForClip(clipId), "target is cap-exempt");
        Assert.Greater(pool.ActiveWorld, worldBefore);
        Assert.Greater(ledger.ActiveCountForClip(clipId), cappedBefore);
    }

    [Test]
    public void PlayClipAt_voice_category_is_not_blocked_and_does_not_touch_ledger()
    {
        int clipId = _clip.GetInstanceID();
        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
            Assert.IsTrue(PlayWorld(_clip, DistantPos(), ownerId: 700 + i));

        WorldClipMixLedger ledger = GetLedger();
        AudioEmitterPool pool = GetPool();
        int cappedBefore = ledger.CappedActiveCountForClip(clipId);
        int ledgerTotalBefore = ledger.ActiveCountForClip(clipId);
        int voiceBefore = pool.ActiveVoice;

        Assert.IsTrue(PlayWorld(_clip, DistantPos(), ownerId: 701, AudioCategory.Voice));
        Assert.AreEqual(cappedBefore, ledger.CappedActiveCountForClip(clipId));
        Assert.AreEqual(ledgerTotalBefore, ledger.ActiveCountForClip(clipId), "voice must not register in the mix ledger");
        Assert.Greater(pool.ActiveVoice, voiceBefore);
    }

    bool PlayWorld(AudioClip clip, Vector3 worldPos, int ownerId, AudioCategory category = AudioCategory.Sfx) =>
        _audio.PlayClipAt(
            clip,
            worldPos,
            category,
            volumeScale: 1f,
            atListener: false,
            idForLog: "mix-test",
            innerRadiusUu: RadiusUu,
            ownerId: ownerId,
            soundSlot: Ue2SoundAudibility.SlotMisc);

    static Vector3 DistantPos() => new Vector3(DistantMeters, 0f, 0f);

    AudioEmitterPool GetPool() =>
        (AudioEmitterPool)typeof(AudioService).GetField("_pool", Priv).GetValue(_audio);

    WorldClipMixLedger GetLedger() =>
        (WorldClipMixLedger)typeof(AudioService).GetField("_clipMixLedger", Priv).GetValue(_audio);
}