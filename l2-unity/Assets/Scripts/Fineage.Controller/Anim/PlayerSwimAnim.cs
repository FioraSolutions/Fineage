using System;

/// <summary>
/// Interlude swim override slots (<c>Swim</c>, <c>SwimWait</c>, <c>SwimDeath</c>) while
/// <see cref="EntityIdentity.InWater"/> is true. Ground locomotion names (wait_/walk_/run_) map here.
/// </summary>
public static class PlayerSwimAnim
{
    public const string SwimMove = "Swim";
    public const string SwimWait = "SwimWait";
    public const string SwimDeath = "SwimDeath";
    public const string SwimDeathWait = "SwimDeathWait";

    public static bool TryResolveRequest(string animationName, out string stateName, out bool isLocomotion)
    {
        stateName = null;
        isLocomotion = false;
        if (string.IsNullOrEmpty(animationName))
            return false;

        if (StartsWithFamily(animationName, "wait_")
            || StartsWithFamily(animationName, "atkwait_"))
        {
            stateName = SwimWait;
            isLocomotion = true;
            return true;
        }

        if (StartsWithFamily(animationName, "walk_")
            || StartsWithFamily(animationName, "run_"))
        {
            stateName = SwimMove;
            isLocomotion = true;
            return true;
        }

        if (string.Equals(animationName, PlayerDeathAnim.Death, StringComparison.OrdinalIgnoreCase))
        {
            stateName = SwimDeath;
            isLocomotion = false;
            return true;
        }

        if (string.Equals(animationName, PlayerDeathAnim.Rebirth, StringComparison.OrdinalIgnoreCase))
            return false;

        return false;
    }

    public static string CreatureLocomotionState(bool moving) => moving ? SwimMove : SwimWait;

    public static string CreatureDeathState() => SwimDeath;

    static bool StartsWithFamily(string animationName, string prefix) =>
        animationName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}