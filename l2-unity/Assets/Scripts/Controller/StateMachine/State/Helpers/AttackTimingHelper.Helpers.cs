using UnityEngine;

public static partial class AttackTimingHelper
{
    /// <summary>Animator <c>patkspd</c>: play the whole clip over server timeAtk (not timeAtk/2).</summary>
    public static float ComputeLinearPAtkSpeed(float clipLengthSec, float cycleMs)
    {
        return clipLengthSec * 1000f / Mathf.Max(1f, cycleMs);
    }
}
