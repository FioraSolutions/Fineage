
/// <summary>
/// Interlude <c>APawn::InitSkillProcess</c> cast timing for one MagicSkillUse.
/// One pipeline for all magic: filler clip stretches to HitTime; other clips stay native
/// (or speed up when the room is short). No freeze-hold, no separate long-cast path.
/// </summary>
using UnityEngine;

public partial class MagicCastData
{
    public float StartTime;
    public float HitTime;
    public float FlightTime;

    /// <summary>Skill being cast (MagicSkillUseDto.SkillId); used for animation resolution logs.</summary>
    public int SkillId;

    /// <summary>
    /// Wall-clock skill animation duration (e.g. SpAtk until SwitchToIdle).
    /// When &gt; 0 and composite has Match Lifetime To Skill Animation, FX lifetime uses this instead of HitTime.
    /// </summary>
    public float SkillAnimationDuration;

    /// <summary>Неучтённые в таймлинке переходы/оверлапы (масштаб от server HitTime), только если penalty включён.</summary>
    public float AnimatorWallPenaltySeconds { get; private set; }

    public float shotEventTime;
    public float serverTimeToShoot;

    /// <summary>
    /// Impact-stage backup for casts that have no server shoot time (physical SpAtk path:
    /// <see cref="SkillAnimationCastDataBuilder"/>). Seconds from cast start (= server HitTime). When the
    /// AttackShot notify never fires, target-side shoot stages (impact art) still spawn at the hit instead of
    /// never. Projectile/home-flight parts are not spawned from this backup. 0 = none.
    /// </summary>
    public float ImpactFallbackSeconds;

    /// <summary>
    /// Seconds from cast start to the AttackShot frame on the last clip.
    /// The projectile fallback uses this. serverTimeToShoot (HitTime − flight) moves with distance.
    /// </summary>
    public float AnimationShotAtSeconds;

    /// <summary>
    /// Interlude: AttackShot notify name is None / Mag seq missing → SkillEffectFinalize
    /// TriggerShot on the first MagicProcess tick with TriggerCasting. Spawn ShotAction now.
    /// </summary>
    public bool SpawnShotVisualsImmediately;

    /// <summary>
    /// Client cumulative clip walls from cast start. MagicProcess advances the
    /// sequence on these absolute walls, not clip-local completion times.
    /// </summary>
    public float PhaseWallMidSeconds { get; private set; }
    public float PhaseWallEndSeconds { get; private set; }
    public float PhaseWallShotSeconds { get; private set; }

    /// <summary>Object id цели из пакета MagicSkillUseDto (приоритетнее PlayerEntity.TargetId для VFX).</summary>
    public int TargetObjectId;

    /// <summary>Окно от старта каста до момента выстрела: номинал минус penalty или минус фиксированный offset.</summary>
    public float AdjustedShootWindowSeconds { get; private set; }

    public float DurMid;
    public float DurEnd;
    public float DurShot;

    int _spatkPhase;
}
