using System;
using System.Collections.Generic;

/// <summary>
/// The one client combat event path. The zone's Attack / Die / Revive packets and the status HP deltas enter here;
/// the pipeline decides which sound cues fire (once), and hands them to one sink. AnimNotifies only supply timing:
/// they call <see cref="OnClipNotify"/> / <see cref="AllowClipSound"/> at the moment the authored clip says so.
/// Per-state and per-entity code does not play combat sound.
/// </summary>
public sealed class CombatEventPipeline
{
    /// <summary>An Attack packet that has not produced its StatusUpdate yet explains the HP drop for this long.</summary>
    public const float ExpectedDamageLifetimeSec = 6f;

    sealed class ActorState
    {
        public bool Dead;
        public int DeathEpoch;
        public int SilentEpoch = -1;
        public int ReviveEpoch;
        public int SwingSerial;
        public int CastSerial;
        public bool SwingSoulshot;
        public readonly HashSet<long> FiredHits = new HashSet<long>();
        public readonly HashSet<long> FiredSpellRows = new HashSet<long>();
        public readonly Dictionary<string, int> ClipNotifyLastKey = new Dictionary<string, int>();
        public readonly List<ExpectedDamage> Expected = new List<ExpectedDamage>();
    }

    struct ExpectedDamage
    {
        public float Remaining;
        public float ExpiresAt;
    }

    readonly ICombatSoundSink _sound;
    readonly ICombatReactionSink _reaction;
    readonly Func<float> _clock;
    readonly Dictionary<int, ActorState> _actors = new Dictionary<int, ActorState>();

    public CombatEventPipeline(ICombatSoundSink sound, ICombatReactionSink reaction, Func<float> clock)
    {
        _sound = sound ?? throw new ArgumentNullException(nameof(sound));
        _reaction = reaction ?? throw new ArgumentNullException(nameof(reaction));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    ActorState Actor(int id)
    {
        if (!_actors.TryGetValue(id, out ActorState state))
        {
            state = new ActorState();
            _actors[id] = state;
        }

        return state;
    }

    public void Forget(int id) => _actors.Remove(id);

    public void Clear() => _actors.Clear();

    public bool IsDead(int id) => _actors.TryGetValue(id, out ActorState state) && state.Dead;

    // ---- Attack packet -------------------------------------------------------------------------------------------

    /// <summary>
    /// An Attack packet arrived: a new swing starts for the attacker, and every damaging row is booked so the matching
    /// StatusUpdate HP drop is not mistaken for damage over time.
    /// </summary>
    public int OnAttackPacket(int attackerId, IReadOnlyList<CombatHitRow> rows)
    {
        ActorState attacker = Actor(attackerId);
        attacker.SwingSerial++;
        attacker.FiredHits.Clear();
        attacker.SwingSoulshot = rows != null && rows.Count > 0 && rows[0].Flags.Soulshot;
        BookExpectedDamageFromRows(rows);
        return attacker.SwingSerial;
    }

    /// <summary>
    /// MagicSkillLaunched spell rows: book status HP against duplicate DoT hits only. Does not start a melee swing
    /// (no SwingSerial / SwingSoulshot) so clip notifies and soulshot swing audio stay on the real Attack packet.
    /// </summary>
    public int OnSpellCastPacket(int casterId, IReadOnlyList<CombatHitRow> rows)
    {
        ActorState caster = Actor(casterId);
        caster.CastSerial++;
        caster.FiredSpellRows.Clear();
        caster.SwingSoulshot = false;
        BookExpectedDamageFromRows(rows);
        return caster.CastSerial;
    }

    void BookExpectedDamageFromRows(IReadOnlyList<CombatHitRow> rows)
    {
        if (rows == null)
            return;
        float now = _clock();
        for (int i = 0; i < rows.Count; i++)
        {
            CombatHitRow row = rows[i];
            if (row.Flags.Miss || row.Damage <= 0)
                continue;
            ActorState target = Actor(row.TargetId);
            target.Expected.Add(new ExpectedDamage { Remaining = row.Damage, ExpiresAt = now + ExpectedDamageLifetimeSec });
        }
    }

    // ---- hit time ------------------------------------------------------------------------------------------------

    /// <summary>
    /// One row of the Attack packet reached its hit time. Plays the target reaction and the sounds the row's flags call for,
    /// once per (swing, row). A null attacker is damage over time: reaction and damage voice only.
    /// </summary>
    /// <returns>false when the row was already presented.</returns>
    public bool OnHit(
        object attacker, int attackerId,
        object target, int targetId,
        int hitIndex, CombatHitFlags flags, int damage) =>
        PresentHit(attacker, attackerId, target, targetId, hitIndex, flags, damage, weaponImpact: true);

    /// <summary>
    /// One row of a damage spell (MagicSkillLaunched) reached its hit time. Same once-per-(cast, row) bookkeeping,
    /// reaction and damage voice as <see cref="OnHit"/>, but no weapon impact cue: a spell does not strike with the
    /// caster's weapon, its own impact sound is the skill's spelleffect sound.
    /// </summary>
    public bool OnSpellHit(
        object caster, int casterId,
        object target, int targetId,
        int hitIndex, CombatHitFlags flags, int damage) =>
        PresentHit(caster, casterId, target, targetId, hitIndex, flags, damage, weaponImpact: false);

    bool PresentHit(
        object attacker, int attackerId,
        object target, int targetId,
        int hitIndex, CombatHitFlags flags, int damage, bool weaponImpact)
    {
        if (attackerId != 0)
        {
            ActorState atk = Actor(attackerId);
            HashSet<long> fired = weaponImpact ? atk.FiredHits : atk.FiredSpellRows;
            int serial = weaponImpact ? atk.SwingSerial : atk.CastSerial;
            long key = (long)serial * 64 + hitIndex;
            if (!fired.Add(key))
                return false;
        }

        if (flags.Miss)
        {
            Emit(CombatCueKind.Miss, attacker, attackerId, attacker, attackerId, target, targetId, flags);
            return true;
        }

        bool targetDead = Actor(targetId).Dead;
        if (!targetDead)
            _reaction.ShowHitReaction(target, targetId, flags.Crit, flags.Shield);

        if (attackerId != 0 && weaponImpact)
        {
            CombatCueKind impact = flags.Shield ? CombatCueKind.ShieldBlock
                : flags.Crit ? CombatCueKind.ImpactCrit
                : CombatCueKind.Impact;
            Emit(impact, target, targetId, attacker, attackerId, target, targetId, flags);
        }

        if (damage > 0 && !targetDead)
            Emit(CombatCueKind.TargetDamageVoice, target, targetId, attacker, attackerId, target, targetId, flags);
        return true;
    }

    /// <summary>
    /// The status packet lowered an entity's HP. The part an Attack packet already accounts for is presented by
    /// <see cref="OnHit"/>; only the rest (poison, bleed, falling) is damage over time.
    /// </summary>
    /// <returns>the unexplained damage that was presented, 0 when the Attack packet covers it.</returns>
    public float OnHpDrop(object target, int targetId, float drop)
    {
        if (drop <= 0f)
            return 0f;
        ActorState state = Actor(targetId);
        float now = _clock();
        float unexplained = drop;
        for (int i = state.Expected.Count - 1; i >= 0; i--)
        {
            if (state.Expected[i].ExpiresAt < now)
                state.Expected.RemoveAt(i);
        }

        for (int i = 0; i < state.Expected.Count && unexplained > 0f; i++)
        {
            ExpectedDamage e = state.Expected[i];
            float take = Math.Min(e.Remaining, unexplained);
            e.Remaining -= take;
            unexplained -= take;
            state.Expected[i] = e;
        }

        state.Expected.RemoveAll(e => e.Remaining <= 0.5f);
        if (unexplained < 1f)
            return 0f;
        OnHit(null, 0, target, targetId, 0, CombatHitFlags.None, (int)Math.Ceiling(unexplained));
        return unexplained;
    }

    // ---- life cycle ----------------------------------------------------------------------------------------------

    /// <summary>
    /// Die packet (or a corpse spawn). One death per life. A pawn's cry is code driven (no clip row carries it);
    /// a monster's death sounds are authored on its death clip and fire through <see cref="AllowClipSound"/>.
    /// </summary>
    /// <returns>false when this life already died.</returns>
    public bool OnDeath(object actor, int id, CombatActorClass actorClass, bool alreadyCorpse)
    {
        ActorState state = Actor(id);
        if (state.Dead)
            return false;
        state.Dead = true;
        state.DeathEpoch++;
        state.Expected.Clear();
        if (alreadyCorpse)
        {
            state.SilentEpoch = state.DeathEpoch;
            return true;
        }

        if (actorClass == CombatActorClass.Pawn)
            Emit(CombatCueKind.DeathVoice, actor, id, null, 0, actor, id, CombatHitFlags.None);
        return true;
    }

    /// <summary>Revive packet. The rebirth clip's authored sounds fire once for this revive.</summary>
    /// <returns>false when the entity was not dead.</returns>
    public bool OnRevive(int id)
    {
        ActorState state = Actor(id);
        bool wasDead = state.Dead;
        state.Dead = false;
        state.DeathEpoch++;
        state.ReviveEpoch++;
        state.SwingSerial = 0;
        state.CastSerial = 0;
        state.FiredHits.Clear();
        state.FiredSpellRows.Clear();
        state.Expected.Clear();
        return wasDead;
    }

    /// <summary>
    /// A living entity was (re)initialised: spawn, wake-up, or a reused object id. Revives it only when the pipeline
    /// still holds it as dead, so the damage bookkeeping of a living entity is never reset by a routine status apply.
    /// </summary>
    public bool SyncAlive(int id) => _actors.TryGetValue(id, out ActorState state) && state.Dead && OnRevive(id);

    /// <summary>Fake-death pose: the pawn plays the death clip and cry without dying.</summary>
    public void OnFakeDeathPose(object actor, int id) =>
        Emit(CombatCueKind.DeathVoice, actor, id, null, 0, actor, id, CombatHitFlags.None);

    // ---- clip timing ---------------------------------------------------------------------------------------------

    /// <summary>
    /// The clip reached AnimNotify_AttackVoice or AttackItem. Fires the cue once per clip cycle.
    /// AnimNotify_AttackShot is the hit time and is presented through <see cref="OnHit"/>, not as a swing cue.
    /// <paramref name="notifyRadiusUu"/> / <paramref name="notifyVolumeRaw"/> are the Radius / Volume columns of that
    /// notify row (NaN when the row leaves them blank); the sink plays the cue with them.
    /// </summary>
    public bool OnClipNotify(
        object emitter, int emitterId, CombatCueKind kind, string sequence, int cycle,
        float notifyRadiusUu, float notifyVolumeRaw)
    {
        if (kind != CombatCueKind.AttackerVoice && kind != CombatCueKind.SwingWhoosh && kind != CombatCueKind.SwingShing)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "clip notifies carry swing cues only");
        ActorState state = Actor(emitterId);
        if (state.Dead)
            return false;
        if (!TryClaim(state, "cue:" + kind, cycle))
            return false;
        Emit(kind, emitter, emitterId, emitter, emitterId, null, 0,
            new CombatHitFlags(false, false, false, state.SwingSoulshot), sequence, notifyRadiusUu, notifyVolumeRaw);
        return true;
    }

    /// <summary>
    /// An authored AnimNotify_Sound is due. Decides whether it may play: death sounds once per death, rebirth sounds
    /// once per revive, everything else once per clip cycle. A corpse that spawned already dead stays silent.
    /// </summary>
    public bool AllowClipSound(int emitterId, CombatSequenceKind sequence, string notifyKey, int cycle)
    {
        ActorState state = Actor(emitterId);
        switch (sequence)
        {
            case CombatSequenceKind.Death:
                if (state.SilentEpoch == state.DeathEpoch && state.Dead)
                    return false;
                return TryClaim(state, "death:" + notifyKey, state.DeathEpoch);
            case CombatSequenceKind.Rebirth:
                return TryClaim(state, "rebirth:" + notifyKey, state.ReviveEpoch);
            default:
                if (sequence == CombatSequenceKind.Attack && state.Dead)
                    return false;
                return TryClaim(state, "clip:" + notifyKey, cycle);
        }
    }

    static bool TryClaim(ActorState state, string slot, int key)
    {
        if (state.ClipNotifyLastKey.TryGetValue(slot, out int last) && last == key)
            return false;
        state.ClipNotifyLastKey[slot] = key;
        return true;
    }

    void Emit(
        CombatCueKind kind,
        object emitter, int emitterId,
        object attacker, int attackerId,
        object target, int targetId,
        CombatHitFlags flags,
        string sequence = null,
        float notifyRadiusUu = float.NaN,
        float notifyVolumeRaw = float.NaN)
    {
        _sound.Play(new CombatSoundCue(
            kind, emitter, emitterId, attacker, attackerId, target, targetId, flags, sequence,
            notifyRadiusUu, notifyVolumeRaw));
    }
}
