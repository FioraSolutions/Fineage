/// <summary>
/// Locomotion animator suffix (wait_/run_/atk01_) from resolved equip state.
/// </summary>
public readonly struct LocomotionProfile
{
    public static readonly LocomotionProfile BareHand = new LocomotionProfile("hand", isResolved: true);

    public LocomotionProfile(string animSuffix, bool isResolved)
    {
        AnimSuffix = animSuffix ?? string.Empty;
        IsResolved = isResolved;
    }

    public string AnimSuffix { get; }

    public bool IsResolved { get; }
}
