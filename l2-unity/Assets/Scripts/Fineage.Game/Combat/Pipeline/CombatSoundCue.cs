/// <summary>Hit flags of one Attack packet row (crit / miss / shield / soulshot). Nothing else steers combat sound.</summary>
public readonly struct CombatHitFlags
{
    public readonly bool Crit;
    public readonly bool Miss;
    public readonly bool Shield;
    public readonly bool Soulshot;

    public CombatHitFlags(bool crit, bool miss, bool shield, bool soulshot)
    {
        Crit = crit;
        Miss = miss;
        Shield = shield;
        Soulshot = soulshot;
    }

    public static readonly CombatHitFlags None = default;
}

/// <summary>One row of an Attack packet as the pipeline sees it.</summary>
public readonly struct CombatHitRow
{
    public readonly int TargetId;
    public readonly int Damage;
    public readonly CombatHitFlags Flags;

    public CombatHitRow(int targetId, int damage, CombatHitFlags flags)
    {
        TargetId = targetId;
        Damage = damage;
        Flags = flags;
    }
}

public enum CombatActorClass
{
    /// <summary>Player character or humanoid NPC: voices come from the ChrSound bank.</summary>
    Pawn = 0,
    /// <summary>Monster: attack, swish and death sounds are authored on the clips.</summary>
    Monster = 1,
}

/// <summary>Every combat sound the client can ask for. One list, one terminal.</summary>
public enum CombatCueKind
{
    /// <summary>Weapon item_sound[0], at the clip's AnimNotify_AttackItem.</summary>
    SwingWhoosh = 0,
    /// <summary>Weapon item_sound[1] (shing). Not used for AnimNotify_AttackShot: that notify is the hit time, not a sound.</summary>
    SwingShing = 1,
    /// <summary>Pawn attack voice by weapon class (Special variant with a soulshot), at AnimNotify_AttackVoice.</summary>
    AttackerVoice = 2,
    /// <summary>Weapon vs armor / material impact at the Attack row's hit time.</summary>
    Impact = 3,
    /// <summary>Critical variant (event:/SkillSound/critical_hit).</summary>
    ImpactCrit = 4,
    /// <summary>Shield block variant.</summary>
    ShieldBlock = 5,
    /// <summary>Attack row flagged miss.</summary>
    Miss = 6,
    /// <summary>Pawn Dmg voice or monster damage_sound of the one that was hit.</summary>
    TargetDamageVoice = 7,
    /// <summary>Pawn Death voice, once per life.</summary>
    DeathVoice = 8,
}

/// <summary>A request for one sound. Actor references are opaque here; the sink resolves them.</summary>
public readonly struct CombatSoundCue
{
    public readonly CombatCueKind Kind;
    public readonly object Emitter;
    public readonly int EmitterId;
    public readonly object Attacker;
    public readonly int AttackerId;
    public readonly object Target;
    public readonly int TargetId;
    public readonly CombatHitFlags Flags;
    public readonly string Sequence;
    /// <summary>
    /// Radius column of the clip notify row that asked for this cue (anim-sequence-notifies.tsv), NaN when the
    /// cue does not come from a clip row or the row leaves the column blank (AnimNotify_AttackItem).
    /// </summary>
    public readonly float NotifyRadiusUu;
    /// <summary>Volume column of the same row (0..255 raw), NaN when absent.</summary>
    public readonly float NotifyVolumeRaw;

    public CombatSoundCue(
        CombatCueKind kind,
        object emitter, int emitterId,
        object attacker, int attackerId,
        object target, int targetId,
        CombatHitFlags flags,
        string sequence = null,
        float notifyRadiusUu = float.NaN,
        float notifyVolumeRaw = float.NaN)
    {
        Kind = kind;
        Emitter = emitter;
        EmitterId = emitterId;
        Attacker = attacker;
        AttackerId = attackerId;
        Target = target;
        TargetId = targetId;
        Flags = flags;
        Sequence = sequence;
        NotifyRadiusUu = notifyRadiusUu;
        NotifyVolumeRaw = notifyVolumeRaw;
    }
}

public interface ICombatSoundSink
{
    /// <summary>Plays one cue. Returns false when nothing could be played (the sink logs why).</summary>
    bool Play(CombatSoundCue cue);
}

public interface ICombatReactionSink
{
    /// <summary>Hit reaction animation of the target (flinch, shield block). No sound.</summary>
    void ShowHitReaction(object target, int targetId, bool crit, bool shielded);
}
