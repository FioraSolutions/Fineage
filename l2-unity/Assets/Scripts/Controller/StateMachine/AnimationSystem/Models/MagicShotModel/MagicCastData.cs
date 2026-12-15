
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


    public float shotEventTime;
    public float serverTimeToShoot;

    /// <summary>
    /// Seconds from cast start to the AttackShot frame on the last clip.
    /// The projectile fallback uses this. serverTimeToShoot (HitTime − flight) moves with distance.
    /// </summary>
    /// <summary>The plan timing applied by <see cref="Setup"/>; null before the first cast of this pawn.</summary>
    SkillPlanTiming _timing;

    /// <summary>
    /// Seconds from cast start to the AttackShot frame on the last clip (#2178). Read from the applied plan timing itself,
    /// not from a copy: the timing lives on this pawn's cast data, so it is still there after the run ended (effect
    /// fallbacks and projectile lifetime read it then). 0 before the first cast.
    /// </summary>
    public float AnimationShotAtSeconds => _timing != null ? _timing.Cast.AnimationShotAtSeconds : 0f;

    /// <summary>
    /// Interlude: AttackShot notify name is None / Mag seq missing → SkillEffectFinalize
    /// TriggerShot on the first MagicProcess tick with TriggerCasting. Spawn ShotAction now.
    /// </summary>
    public bool SpawnShotVisualsImmediately;

    /// <summary>
    /// Client cumulative clip walls from cast start. MagicProcess advances the
    /// sequence on these absolute walls, not clip-local completion times.
    /// </summary>

    /// <summary>Object id цели из пакета MagicSkillUseDto (приоритетнее PlayerEntity.TargetId для VFX).</summary>
    public int TargetObjectId;

    /// <summary>Окно от старта каста до момента выстрела: номинал минус penalty или минус фиксированный offset.</summary>


}
