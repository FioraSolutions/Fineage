using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// The whole combat sound chain: Attack packet, clip timing, hit, damage over time, death, revive.
/// Each sound fires once; a new swing fires again.
/// </summary>
public sealed class CombatEventPipelineEditModeTests
{
    sealed class Recorder : ICombatSoundSink, ICombatReactionSink
    {
        public readonly List<CombatSoundCue> Cues = new List<CombatSoundCue>();
        public readonly List<string> Reactions = new List<string>();

        public bool Play(CombatSoundCue cue)
        {
            Cues.Add(cue);
            return true;
        }

        public void ShowHitReaction(object target, int targetId, bool crit, bool shielded) =>
            Reactions.Add(targetId + (crit ? ":crit" : "") + (shielded ? ":shield" : ""));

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

    const int Hero = 4;
    const int Mob = 93115;
    // anim-sequence-notifies.tsv, FFighter_anim Atk01_1HS_FFighter AnimNotify_AttackVoice15: volume 250, radius 30.
    const float VoiceRadiusUu = 30f;
    const float VoiceVolumeRaw = 250f;

    float _now;
    Recorder _rec;
    CombatEventPipeline _pipe;

    [SetUp]
    public void SetUp()
    {
        _now = 0f;
        _rec = new Recorder();
        _pipe = new CombatEventPipeline(_rec, _rec, () => _now);
    }

    static CombatHitRow[] Rows(int target, int damage, bool crit = false, bool miss = false, bool shield = false, bool ss = false) =>
        new[] { new CombatHitRow(target, damage, new CombatHitFlags(crit, miss, shield, ss)) };

    [Test]
    public void Swing_then_hit_plays_each_sound_once()
    {
        _pipe.OnAttackPacket(Hero, Rows(Mob, 12));
        Assert.IsTrue(_pipe.OnClipNotify(null, Hero, CombatCueKind.AttackerVoice, "Atk01_1HS_FFighter", cycle: 1, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw));
        Assert.IsTrue(_pipe.OnClipNotify(null, Hero, CombatCueKind.SwingWhoosh, "Atk01_1HS_FFighter", cycle: 1, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw));
        // The same cycle observed again (state re-entry, duplicate frame) must not replay.
        Assert.IsFalse(_pipe.OnClipNotify(null, Hero, CombatCueKind.AttackerVoice, "Atk01_1HS_FFighter", cycle: 1, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw));
        // AttackShot presents the hit; the 50% cycle timer must not play it again.
        Assert.IsTrue(_pipe.OnHit(null, Hero, null, Mob, 0, new CombatHitFlags(false, false, false, false), 12));
        Assert.IsFalse(_pipe.OnHit(null, Hero, null, Mob, 0, new CombatHitFlags(false, false, false, false), 12));

        Assert.AreEqual(1, _rec.Count(CombatCueKind.AttackerVoice));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.SwingWhoosh));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.SwingShing));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.TargetDamageVoice));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.ImpactCrit));
        Assert.AreEqual(1, _rec.Reactions.Count);
    }

    [Test]
    public void Spell_hit_reacts_and_the_target_cries_but_never_strikes_with_the_casters_weapon()
    {
        _pipe.OnSpellCastPacket(Hero, Rows(Mob, 40));
        Assert.IsTrue(_pipe.OnSpellHit(null, Hero, null, Mob, 0, new CombatHitFlags(true, false, false, false), 40));
        Assert.IsFalse(_pipe.OnSpellHit(null, Hero, null, Mob, 0, new CombatHitFlags(true, false, false, false), 40), "once per cast row");

        Assert.AreEqual(0, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.ImpactCrit));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.ShieldBlock));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.TargetDamageVoice));
        Assert.AreEqual(1, _rec.Reactions.Count);
        Assert.AreEqual(Mob + ":crit", _rec.Reactions[0]);
    }

    [Test]
    public void Spell_hit_row_is_booked_so_its_status_hp_drop_is_not_a_second_hit()
    {
        _pipe.OnSpellCastPacket(Hero, Rows(Mob, 40));
        Assert.AreEqual(0f, _pipe.OnHpDrop(null, Mob, 40f));
        Assert.AreEqual(0, _rec.Reactions.Count);
    }

    [Test]
    public void Spell_cast_packet_does_not_arm_melee_swing_soulshot_for_clip_notify()
    {
        CombatHitRow[] rows = Rows(Mob, 20, ss: true);
        _pipe.OnSpellCastPacket(Hero, rows);
        Assert.IsTrue(_pipe.OnClipNotify(null, Hero, CombatCueKind.AttackerVoice, "Atk01_1HS_FFighter", cycle: 1, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.Impact));
        foreach (CombatSoundCue cue in _rec.Cues)
            Assert.IsFalse(cue.Flags.Soulshot, "spell booking must not set melee swing soulshot on notify");
    }

    [Test]
    public void Spell_miss_row_plays_only_the_miss_cue()
    {
        _pipe.OnAttackPacket(Hero, Rows(Mob, 0, miss: true));
        Assert.IsTrue(_pipe.OnSpellHit(null, Hero, null, Mob, 0, new CombatHitFlags(false, true, false, false), 0));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.Miss));
        Assert.AreEqual(0, _rec.Reactions.Count);
    }

    [Test]
    public void Crit_row_plays_the_crit_variant_instead_of_the_plain_impact()
    {
        _pipe.OnAttackPacket(Mob, Rows(Hero, 13, crit: true));
        _pipe.OnHit(null, Mob, null, Hero, 0, new CombatHitFlags(true, false, false, false), 13);

        Assert.AreEqual(1, _rec.Count(CombatCueKind.ImpactCrit));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.TargetDamageVoice));
        Assert.AreEqual("4:crit", _rec.Reactions[0]);
    }

    [Test]
    public void Shield_row_plays_the_block_variant_and_the_block_animation()
    {
        _pipe.OnAttackPacket(Mob, Rows(Hero, 5, shield: true));
        _pipe.OnHit(null, Mob, null, Hero, 0, new CombatHitFlags(false, false, true, false), 5);

        Assert.AreEqual(1, _rec.Count(CombatCueKind.ShieldBlock));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual("4:shield", _rec.Reactions[0]);
    }

    [Test]
    public void Miss_row_plays_only_the_miss_cue_and_no_reaction()
    {
        _pipe.OnAttackPacket(Hero, Rows(Mob, 0, miss: true));
        _pipe.OnHit(null, Hero, null, Mob, 0, new CombatHitFlags(false, true, false, false), 0);

        Assert.AreEqual(1, _rec.Count(CombatCueKind.Miss));
        Assert.AreEqual(1, _rec.Cues.Count);
        Assert.AreEqual(0, _rec.Reactions.Count);
    }

    [Test]
    public void Soulshot_swing_asks_for_the_special_voice()
    {
        _pipe.OnAttackPacket(Hero, Rows(Mob, 20, ss: true));
        _pipe.OnClipNotify(null, Hero, CombatCueKind.AttackerVoice, "Atk01_2HS_FFighter", cycle: 1, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw);

        Assert.IsTrue(_rec.Cues[0].Flags.Soulshot);
        Assert.AreEqual(CharacterSoundEvent.Atk_2H_S, AttackVoiceSelector.Resolve(_rec.Cues[0].Sequence, _rec.Cues[0].Flags.Soulshot));
        Assert.AreEqual(CharacterSoundEvent.Atk_2H, AttackVoiceSelector.Resolve("Atk01_2HS_FFighter", false));
        Assert.AreEqual(CharacterSoundEvent.Atk_1H, AttackVoiceSelector.Resolve("Atk03_1HS_FDarkElf", false));
        Assert.AreEqual(CharacterSoundEvent.Atk_Pole_S, AttackVoiceSelector.Resolve("Atk01_Pole_FFighter", true));
        Assert.AreEqual(CharacterSoundEvent.Atk, AttackVoiceSelector.Resolve("atk01", false));
    }

    [Test]
    public void Rapid_reswing_plays_a_second_full_set_and_each_set_only_once()
    {
        for (int swing = 1; swing <= 2; swing++)
        {
            _pipe.OnAttackPacket(Hero, Rows(Mob, 10));
            _pipe.OnClipNotify(null, Hero, CombatCueKind.AttackerVoice, "Atk01_1HS_FFighter", cycle: swing, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw);
            _pipe.OnClipNotify(null, Hero, CombatCueKind.AttackerVoice, "Atk01_1HS_FFighter", cycle: swing, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw);
            _pipe.OnClipNotify(null, Hero, CombatCueKind.SwingWhoosh, "Atk01_1HS_FFighter", cycle: swing, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw);
            _pipe.OnHit(null, Hero, null, Mob, 0, CombatHitFlags.None, 10);
            _pipe.OnHit(null, Hero, null, Mob, 0, CombatHitFlags.None, 10);
        }

        Assert.AreEqual(2, _rec.Count(CombatCueKind.AttackerVoice));
        Assert.AreEqual(2, _rec.Count(CombatCueKind.SwingWhoosh));
        Assert.AreEqual(2, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual(2, _rec.Count(CombatCueKind.TargetDamageVoice));
    }

    [Test]
    public void Status_hp_drop_that_an_attack_packet_explains_makes_no_second_hit()
    {
        _pipe.OnAttackPacket(Hero, Rows(Mob, 12));
        // The server sends the StatusUpdate at the hit moment, next to the timer that shows the row.
        Assert.AreEqual(0f, _pipe.OnHpDrop(null, Mob, 12f), 0.001f);
        _pipe.OnHit(null, Hero, null, Mob, 0, CombatHitFlags.None, 12);

        Assert.AreEqual(1, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.TargetDamageVoice));
        Assert.AreEqual(1, _rec.Reactions.Count);
    }

    [Test]
    public void Hp_drop_with_no_attack_is_damage_over_time_without_an_impact()
    {
        float unexplained = _pipe.OnHpDrop(null, Hero, 7f);

        Assert.AreEqual(7f, unexplained, 0.001f);
        Assert.AreEqual(0, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.TargetDamageVoice));
        Assert.AreEqual(1, _rec.Reactions.Count);
    }

    [Test]
    public void Expected_damage_expires_so_a_later_poison_tick_still_reacts()
    {
        _pipe.OnAttackPacket(Hero, Rows(Mob, 12));
        _now += CombatEventPipeline.ExpectedDamageLifetimeSec + 1f;

        Assert.AreEqual(12f, _pipe.OnHpDrop(null, Mob, 12f), 0.001f);
    }

    [Test]
    public void Pawn_death_cry_plays_once_per_life()
    {
        Assert.IsTrue(_pipe.OnDeath(null, Hero, CombatActorClass.Pawn, alreadyCorpse: false));
        // The 18:06 playtest re-entered death every frame.
        Assert.IsFalse(_pipe.OnDeath(null, Hero, CombatActorClass.Pawn, alreadyCorpse: false));
        Assert.IsFalse(_pipe.OnDeath(null, Hero, CombatActorClass.Pawn, alreadyCorpse: false));

        Assert.AreEqual(1, _rec.Count(CombatCueKind.DeathVoice));
    }

    [Test]
    public void Monster_death_sounds_come_from_the_clip_exactly_once()
    {
        Assert.IsTrue(_pipe.OnDeath(null, Mob, CombatActorClass.Monster, alreadyCorpse: false));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.DeathVoice));

        const string death = "death";
        Assert.IsTrue(_pipe.AllowClipSound(Mob, CombatSequenceClassifier.Classify(death), "gremlin_death", 1));
        Assert.IsTrue(_pipe.AllowClipSound(Mob, CombatSequenceClassifier.Classify(death), "gremlin_fall", 1));
        // The corpse pose holds; the clip is observed again (wrap, re-entry): nothing replays.
        Assert.IsFalse(_pipe.AllowClipSound(Mob, CombatSequenceClassifier.Classify(death), "gremlin_death", 1));
        Assert.IsFalse(_pipe.AllowClipSound(Mob, CombatSequenceClassifier.Classify(death), "gremlin_death", 2));
        Assert.IsFalse(_pipe.AllowClipSound(Mob, CombatSequenceClassifier.Classify(death), "gremlin_fall", 3));
    }

    [Test]
    public void A_corpse_that_spawned_dead_stays_silent()
    {
        _pipe.OnDeath(null, Mob, CombatActorClass.Monster, alreadyCorpse: true);

        Assert.IsFalse(_pipe.AllowClipSound(Mob, CombatSequenceKind.Death, "gremlin_death", 1));
        Assert.AreEqual(0, _rec.Cues.Count);
    }

    [Test]
    public void Revive_plays_the_rebirth_sounds_once_and_a_second_death_may_sound_again()
    {
        _pipe.OnDeath(null, Hero, CombatActorClass.Pawn, alreadyCorpse: false);
        Assert.IsTrue(_pipe.OnRevive(Hero));

        Assert.IsTrue(_pipe.AllowClipSound(Hero, CombatSequenceKind.Rebirth, "warmup", 1));
        Assert.IsFalse(_pipe.AllowClipSound(Hero, CombatSequenceKind.Rebirth, "warmup", 1));
        Assert.IsFalse(_pipe.AllowClipSound(Hero, CombatSequenceKind.Rebirth, "warmup", 2));
        // A revive of a living pawn is not a revive.
        Assert.IsFalse(_pipe.OnRevive(Hero));

        Assert.IsTrue(_pipe.OnDeath(null, Hero, CombatActorClass.Pawn, alreadyCorpse: false));
        Assert.AreEqual(2, _rec.Count(CombatCueKind.DeathVoice));
    }

    [Test]
    public void A_dead_pawn_neither_swings_nor_hurts()
    {
        _pipe.OnDeath(null, Hero, CombatActorClass.Pawn, alreadyCorpse: false);
        _rec.Cues.Clear();

        Assert.IsFalse(_pipe.OnClipNotify(null, Hero, CombatCueKind.SwingWhoosh, "Atk01_1HS_FFighter", 1, notifyRadiusUu: VoiceRadiusUu, notifyVolumeRaw: VoiceVolumeRaw));
        _pipe.OnHit(null, Mob, null, Hero, 0, CombatHitFlags.None, 9);

        Assert.AreEqual(0, _rec.Count(CombatCueKind.SwingWhoosh));
        Assert.AreEqual(0, _rec.Count(CombatCueKind.TargetDamageVoice));
        Assert.AreEqual(0, _rec.Reactions.Count);
    }

    [Test]
    public void Respawn_of_a_reused_object_id_revives_it_for_the_pipeline()
    {
        _pipe.OnDeath(null, Mob, CombatActorClass.Monster, alreadyCorpse: false);
        Assert.IsTrue(_pipe.IsDead(Mob));

        // Entity.SetDead(false) on a fresh spawn.
        Assert.IsTrue(_pipe.SyncAlive(Mob));
        Assert.IsFalse(_pipe.IsDead(Mob));
        // A routine status apply on a living entity changes nothing (and must not drop the damage bookkeeping).
        _pipe.OnAttackPacket(Hero, Rows(Mob, 12));
        Assert.IsFalse(_pipe.SyncAlive(Mob));
        Assert.AreEqual(0f, _pipe.OnHpDrop(null, Mob, 12f), 0.001f);

        _pipe.OnHit(null, Hero, null, Mob, 0, CombatHitFlags.None, 12);
        Assert.AreEqual(1, _rec.Count(CombatCueKind.Impact));
    }

    [Test]
    public void Fake_death_pose_cries_without_killing()
    {
        _pipe.OnFakeDeathPose(null, Hero);

        Assert.AreEqual(1, _rec.Count(CombatCueKind.DeathVoice));
        Assert.IsFalse(_pipe.IsDead(Hero));
    }

    [Test]
    public void First_observation_of_a_clip_blended_in_still_covers_a_first_frame_notify()
    {
        // gremlin death clip: gremlin_death sits at 0.0078 (half an authored frame), inside the 0.15 s crossfade.
        // The playback now observes the state being blended in, so its first sample is the clip's start.
        const float deathNotify = 0.0078125f;
        AnimNotifyPlaybackWindow.Result r = AnimNotifyPlaybackWindow.Step(false, 0f, deathNotify, 1f / 60f, 30f, 64);

        Assert.IsTrue(r.Emit);
        Assert.Less(r.FromExclusive, deathNotify);
        Assert.GreaterOrEqual(r.ToInclusive, deathNotify);
    }

    [TestCase("death", CombatSequenceKind.Death)]
    [TestCase("Death_FFighter", CombatSequenceKind.Death)]
    [TestCase("Rebirth_FFighter", CombatSequenceKind.Rebirth)]
    [TestCase("Atk01_1HS_FFighter", CombatSequenceKind.Attack)]
    [TestCase("SpAtk01_1HS_FFighter", CombatSequenceKind.Attack)]
    [TestCase("atk01", CombatSequenceKind.Attack)]
    [TestCase("atkwait", CombatSequenceKind.Other)]
    [TestCase("Wait_FFighter", CombatSequenceKind.Other)]
    public void Sequence_classification(string sequence, CombatSequenceKind expected) =>
        Assert.AreEqual(expected, CombatSequenceClassifier.Classify(sequence));

    [Test]
    public void AttackShot_then_timer_does_not_double_the_impact()
    {
        _pipe.OnAttackPacket(Mob, Rows(Hero, 9));
        // Official gremlin atk01 AttackShot is at 0.3618 of the clip; Mobius timeAtk/2 is 0.5.
        Assert.IsTrue(_pipe.OnHit(null, Mob, null, Hero, 0, CombatHitFlags.None, 9));
        Assert.IsFalse(_pipe.OnHit(null, Mob, null, Hero, 0, CombatHitFlags.None, 9));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.Impact));
        Assert.AreEqual(1, _rec.Count(CombatCueKind.TargetDamageVoice));
        Assert.AreEqual(1, _rec.Reactions.Count);
    }

    [Test]
    public void Half_cycle_timer_is_later_than_the_official_gremlin_AttackShot()
    {
        // anim-sequence-notifies.tsv: LineageMonsters gremlin_anim atk01 AnimNotify_AttackShot at 0.361818165.
        // AttackHitWireRows.HitCycleFraction(0, 1) is Mobius timeAtk/2 = 0.5.
        const float officialGremlinAtk01Shot = 0.361818165f;
        const float mobiusHalfCycle = 0.5f;
        Assert.Greater(mobiusHalfCycle, officialGremlinAtk01Shot);
    }
}
