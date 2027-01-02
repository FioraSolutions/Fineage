using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #2069: quest PlaySound wiring, journal/radar/arrow cleanup, mark invalidation.</summary>
public sealed class QuestEpic2069EditModeTests
{
    static readonly string[] LifecycleQuestSounds =
    {
        "ItemSound.quest_accept",
        "ItemSound.quest_middle",
        "ItemSound.quest_finish",
        "ItemSound.quest_itemget",
        "ItemSound.quest_giveup",
    };

    readonly List<(string path, float volume)> _played2D = new();
    readonly List<(AudioClip clip, Vector3 world, float volume, bool listener)> _playedAt = new();
    readonly List<(float delay, System.Action action)> _delayed = new();
    System.Action<AudioClip, AudioCategory, float> _previousPlay2D;
    System.Action<AudioClip, Vector3, AudioCategory, float, bool, int, int> _previousPlayAt;
    System.Action<float, System.Action> _previousDelayed;

    [SetUp]
    public void SetUp()
    {
        QuestJournalState.Reset();
        _played2D.Clear();
        _playedAt.Clear();
        _delayed.Clear();

        _previousPlay2D = InterludeSfxBridge.PlayClip2D;
        _previousPlayAt = InterludeSfxBridge.PlayClipAt;
        _previousDelayed = InterludeSfxBridge.PlayDelayed;

        InterludeSfxBridge.PlayClip2D = (clip, category, volume) =>
        {
            if (category == AudioCategory.Sfx)
                _played2D.Add((clip != null ? clip.name : "", volume));
            else if (category == AudioCategory.Voice)
                _played2D.Add(("voice:" + (clip != null ? clip.name : ""), volume));
            _previousPlay2D?.Invoke(clip, category, volume);
        };
        InterludeSfxBridge.PlayClipAt = (clip, world, category, volume, listener, ownerId, slot) =>
        {
            if (category == AudioCategory.Sfx)
                _playedAt.Add((clip, world, volume, listener));
            _previousPlayAt?.Invoke(clip, world, category, volume, listener, ownerId, slot);
        };
        InterludeSfxBridge.PlayDelayed = (delay, action) => _delayed.Add((delay, action));
    }

    [TearDown]
    public void TearDown()
    {
        QuestJournalState.Reset();
        InterludeSfxBridge.PlayClip2D = _previousPlay2D;
        InterludeSfxBridge.PlayClipAt = _previousPlayAt;
        InterludeSfxBridge.PlayDelayed = _previousDelayed;
    }

    [TestCaseSource(nameof(LifecycleQuestSounds))]
    public void NetQuestFxApply_PlaySound_resolves_and_plays_each_lifecycle_wire(string wire)
    {
        Assert.IsTrue(QuestSoundPath.TryResolve(wire, 0, out string path, out _, out _), wire);
        AudioClip clip = Resources.Load<AudioClip>(path);
        Assert.IsNotNull(clip, "Resources/" + path);

        NetQuestFxApply.ApplyPlaySound(new PlaySoundNetMsg { File = wire, Type = 0 });
        Assert.AreEqual(1, _played2D.Count, wire);
        Assert.AreEqual(clip.name, _played2D[0].path);
    }

    [Test]
    public void PlaySound_with_delay_schedules_playback_instead_of_playing_immediately()
    {
        NetQuestFxApply.ApplyPlaySound(new PlaySoundNetMsg
        {
            File = "ItemSound.quest_finish",
            Type = 0,
            DelayMs = 250,
        });
        Assert.AreEqual(0, _played2D.Count);
        Assert.AreEqual(1, _delayed.Count);
        Assert.AreEqual(0.25f, _delayed[0].delay, 0.001f);
        _delayed[0].action();
        Assert.AreEqual(1, _played2D.Count);
    }

    [Test]
    public void PlaySound_with_world_coordinates_uses_spatial_playback()
    {
        NetQuestFxApply.ApplyPlaySound(new PlaySoundNetMsg
        {
            File = "ItemSound.quest_itemget",
            Type = 0,
            X = 83400,
            Y = 148000,
            Z = -3400,
        });
        Assert.AreEqual(0, _played2D.Count);
        Assert.AreEqual(1, _playedAt.Count);
        Vector3 expected = VectorUtils.ConvertPosToUnity(new Vector3(83400f, 148000f, -3400f));
        Assert.AreEqual(expected, _playedAt[0].world);
    }

    [Test]
    public void PlaySound_missing_file_logs_error_without_defaulting()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[PlaySound\\].*missing File"));
        NetQuestFxApply.ApplyPlaySound(new PlaySoundNetMsg { File = "   ", Type = 0 });
        Assert.AreEqual(0, _played2D.Count);
    }

    [Test]
    public void QuestList_removal_clears_journal_radar_and_arrow_for_completed_quest()
    {
        const int questId = 258;
        QuestTargetService.SetJournalTarget(new QuestTarget(questId, 100, 200, 0, showInRadar: true, showArrow: true));
        QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
        {
            QuestId = questId,
            Show = true,
            X = 300,
            Y = 400,
            Z = 0,
        });
        Assert.IsTrue(QuestTargetService.TryArrowTarget(out _));
        Assert.AreEqual(1, QuestTargetService.ServerRadarTargets.Count);

        QuestJournalState.ApplyQuestList(new QuestListNetMsg
        {
            Active = System.Array.Empty<QuestJournalEntryNet>(),
            CompletedMask = new byte[QuestMarkResolver.CompletedMaskBytes],
            CompletedQuestIds = new[] { questId },
        });

        Assert.IsFalse(QuestTargetService.Journal.HasValue);
        Assert.AreEqual(0, QuestTargetService.ServerRadarTargets.Count);
        Assert.IsFalse(QuestTargetService.TryArrowTarget(out _));
        var collected = new List<QuestTarget>();
        QuestTargetService.CollectRadarTargets(collected);
        Assert.AreEqual(0, collected.Count);
    }

    [Test]
    public void ArriveArrow_clears_arrow_but_keeps_radar_blip_on_journal_target()
    {
        var target = new QuestTarget(42, 10, 20, 0, showInRadar: true, showArrow: true);
        QuestTargetService.SetJournalTarget(target);
        QuestTargetService.ArriveArrow(target);

        Assert.IsFalse(QuestTargetService.TryArrowTarget(out _));
        var blips = new List<QuestTarget>();
        QuestTargetService.CollectRadarTargets(blips);
        Assert.AreEqual(1, blips.Count);
        Assert.IsTrue(blips[0].ShowInRadar);
        Assert.IsFalse(blips[0].ShowArrow);
    }

    [Test]
    public void QuestJournalState_Changed_fires_after_ApplyQuestList_for_mark_invalidation()
    {
        int changes = 0;
        void OnChanged() => changes++;
        QuestJournalState.Changed += OnChanged;
        try
        {
            QuestJournalState.ApplyQuestList(new QuestListNetMsg
            {
                Active = new[]
                {
                    new QuestJournalEntryNet { QuestId = 258, Name = "Bring Wolf Pelts", Cond = 1 },
                },
                CompletedMask = new byte[QuestMarkResolver.CompletedMaskBytes],
            });
            Assert.AreEqual(1, changes);
        }
        finally
        {
            QuestJournalState.Changed -= OnChanged;
        }
    }

    [Test]
    public void CollectRadarTargets_merges_journal_and_server_pins_for_compass()
    {
        QuestTargetService.SetJournalTarget(new QuestTarget(1, 1000, 2000, 0, showInRadar: true, showArrow: false));
        QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
        {
            QuestId = 2,
            Show = true,
            X = 5000,
            Y = 6000,
            Z = 0,
        });

        var pins = new List<QuestTarget>();
        QuestTargetService.CollectRadarTargets(pins);
        Assert.AreEqual(2, pins.Count);
        Assert.AreEqual(1, pins[0].QuestId);
        Assert.AreEqual(2, pins[1].QuestId);
    }
}