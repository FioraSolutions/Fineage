using UnityEngine;

public partial class Entity : ILocomotionActor
{
    protected virtual IAnimationController LocomotionAnimationController =>
        _networkAnimationReceive;

    protected bool UsesNpcLocomotionClipNames =>
        this is MonsterEntity || this is NpcEntity;

    protected string LocomotionWeaponSuffix()
    {
        if (_gear != null && !string.IsNullOrEmpty(_gear.WeaponAnim))
            return LineageWarriorBodyWeapon.Token(LocomotionBodyName(), _gear, _gear.WeaponAnim);
        UserEntity user = this as UserEntity;
        if (user != null && !string.IsNullOrEmpty(user.WeaponAnim))
            return LineageWarriorBodyWeapon.Token(LocomotionBodyName(), user.Gear, user.WeaponAnim);
        return "hand";
    }

    public float UnityRunSpeedMeters => ResolveUnityRunSpeedMeters();

    public float UnityWalkSpeedMeters => ResolveUnityWalkSpeedMeters();

    /// <summary>
    /// Planar speed from the server: UnitySpeed* when a status update already converted it,
    /// otherwise CharInfo/UserInfo/NpcInfo RunRealSpeed (class-template base × move multiplier).
    /// 0 means the packet has not supplied a speed yet — playback does not invent one.
    /// </summary>
    float ResolveUnityRunSpeedMeters()
    {
        if (_stats == null)
            return 0f;
        if (_stats.UnitySpeedRun > 0.001f)
            return _stats.UnitySpeedRun;
        if (_stats.RunRealSpeed > 0.001f)
            return StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, _stats.RunRealSpeed);
        return 0f;
    }

    float ResolveUnityWalkSpeedMeters()
    {
        if (_stats == null)
            return 0f;
        if (_stats.UnitySpeedWalking > 0.001f)
            return _stats.UnitySpeedWalking;
        if (_stats.WalkRealSpeed > 0.001f)
            return StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, _stats.WalkRealSpeed);
        return 0f;
    }

    /// <summary>
    /// Pawn authored movement rate in meters: the planar speed at which PlayAnim rate is 1.
    /// For player bodies (<see cref="PlayerEntity"/> / <see cref="UserEntity"/>), original Interlude
    /// <c>LineageWarrior.u</c> defines <c>BaseMovementRate = 120</c> and <c>WalkingPct = 0.4</c>
    /// (<c>48 UU/s</c> walk) across all 14 races; using it avoids 1.46x-1.88x slow walk playback and
    /// buffed-on-spawn BaseRunSpeed corruption (#2527). NPCs/monsters keep their server template base.
    /// Returns 0 when the packet has not supplied a speed yet (fail-loud, no default).
    /// </summary>
    float AuthoredSpeedMeters(bool walk)
    {
        if (_stats == null)
            return 0f;
        int raw = walk ? _stats.BaseWalkingSpeed : _stats.BaseRunSpeed;
        if (raw <= 0)
            return 0f;
        float authoredUu = (this is PlayerEntity || this is UserEntity)
            ? global::LocomotionGait.InterludePlayerAuthoredSpeedUu(walk)
            : raw;
        return StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, authoredUu);
    }

    string LocomotionBodyName()
    {
        string name = LocomotionAnimationController != null ? LocomotionAnimationController.GetAnimatorName() : null;
        if (string.IsNullOrEmpty(name) && _networkAnimationReceive != null)
            name = _networkAnimationReceive.GetAnimatorName();
        if (string.IsNullOrEmpty(name))
        {
            Animator animator = GetComponentInChildren<Animator>(true);
            if (animator != null && animator.runtimeAnimatorController != null)
                name = animator.runtimeAnimatorController.name;
        }
        return name;
    }

    int ILocomotionActor.LocomotionObjectId => Identity != null ? Identity.Id : 0;

    PlayerLocomotionPlayback.Subject ILocomotionActor.LocomotionSubject => PlayerLocomotionPlayback.Subject.FromEntity(this);

    IAnimationController ILocomotionActor.LocomotionController => LocomotionAnimationController;

    string ILocomotionActor.LocomotionWeaponToken => LocomotionWeaponSuffix();

    bool ILocomotionActor.UsesNpcLocomotionClipNames => UsesNpcLocomotionClipNames;

    /// <summary>
    /// Authored speed is still the Interlude GroundSpeed template; <see cref="ResolveLivePlanarSpeedMeters"/>
    /// is the planar speed at this moment (movement controller / MoveTo step), including haste on walk-start.
    /// </summary>
    bool ILocomotionActor.TryResolveSpeeds(
        bool walk, Animator animator, string clipName, out float currentMetersPerSecond, out float authoredMetersPerSecond)
    {
        currentMetersPerSecond = ResolveLivePlanarSpeedMeters();
        authoredMetersPerSecond = AuthoredSpeedMeters(walk);
        return authoredMetersPerSecond > 0.001f;
    }

    /// <summary>
    /// Override on <see cref="PlayerEntity"/> / <see cref="UserEntity"/>; default uses stats gait speeds.
    /// </summary>
    protected virtual float ResolveLivePlanarSpeedMeters()
    {
        bool npc = !(this is PlayerEntity || this is UserEntity);
        return L2PlayerMoveGait.Speed(
            LocomotionTimer,
            Running,
            npc,
            UnityWalkSpeedMeters,
            UnityRunSpeedMeters);
    }

    /// <summary>
    /// Re-apply run_speed / walk_speed from current stats (same planar speeds movement uses).
    /// </summary>
    public void RefreshLocomotionAnimRates() => LocomotionRates.Refresh(this);
}
