using NUnit.Framework;
using UnityEngine;

/// <summary>#3096 PR2 — <see cref="AudioService.PlayClipAt"/> integration for mix exemptions and eviction.</summary>
public sealed class WorldClipMixPlayClipAt3096EditModeTests
{
    const int LocalHeroId = 1001;
    const int TargetMobId = 2002;
    const float RadiusUu = 50f;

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
        _mobHost.transform.position = new Vector3(30f, 0f, 0f);

        _targets = new GameObject("TargetManager3096").AddComponent<TargetManager>();
        TargetPacketServices.Bind(targets: _targets);
        _targets.SetTarget(new ObjectData(_mobHost), "FFFFFF");

        _audioHost = new GameObject("AudioService3096");
        _audio = _audioHost.AddComponent<AudioService>();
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
        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
        {
            Assert.IsTrue(PlayWorld(_clip, new Vector3(40f, 0f, 0f), ownerId: 500 + i),
                "distant fill #" + i);
        }

        int playingBefore = CountPlayingPooledWorld();
        Assert.AreEqual(WorldClipMixPolicy.MaxSimultaneousPerClip, playingBefore);

        Assert.IsTrue(PlayWorld(_clip, new Vector3(3f, 0f, 0f), ownerId: 900));
        Assert.AreEqual(WorldClipMixPolicy.MaxSimultaneousPerClip, CountPlayingPooledWorld(),
            "nearby play replaces a distant voice instead of growing the stack");
        Assert.Greater(UnityClipMixMetrics.MixEvictions, evictionsBefore);
    }

    [Test]
    public void PlayClipAt_current_target_play_is_not_blocked_by_per_clip_cap()
    {
        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
            Assert.IsTrue(PlayWorld(_clip, new Vector3(40f, 0f, 0f), ownerId: 600 + i));

        int before = CountPlayingPooledWorld();
        Assert.IsTrue(PlayWorld(_clip, new Vector3(40f, 0f, 0f), ownerId: TargetMobId));
        Assert.Greater(CountPlayingPooledWorld(), before, "target cast admitted on top of capped distant copies");
    }

    [Test]
    public void PlayClipAt_voice_category_is_not_blocked_by_sfx_per_clip_cap()
    {
        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
            Assert.IsTrue(PlayWorld(_clip, new Vector3(40f, 0f, 0f), ownerId: 700 + i));

        Assert.IsTrue(PlayWorld(_clip, new Vector3(40f, 0f, 0f), ownerId: 701, AudioCategory.Voice));
        Assert.Greater(CountPlayingPooledWorld(), WorldClipMixPolicy.MaxSimultaneousPerClip);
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

    static int CountPlayingPooledWorld()
    {
        int count = 0;
        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource src = sources[i];
            if (src == null || !src.isPlaying || src.clip == null)
                continue;
            if (src.gameObject.name == "PooledWorldSfx" || src.transform.parent?.name == "ClipChannels")
                count++;
        }

        return count;
    }
}