using UnityEngine;

/// <summary>
/// UE2 PHYS_Walking rest: a stationary pawn stays on its floor without per-frame probes
/// until locomotion, server authority moves, or world geometry is re-grounded (#2290).
/// </summary>
public struct NpcGravityRestingAtFloor
{
    public bool IsAtRestOnFloor;
    int _authorityXUu;
    int _authorityYUu;
    int _authorityZUu;

    public void InvalidateAtRest() => IsAtRestOnFloor = false;

    public void CaptureAuthority(Vector3 serverUnity)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(serverUnity);
        _authorityXUu = Mathf.RoundToInt(l2.x);
        _authorityYUu = Mathf.RoundToInt(l2.y);
        _authorityZUu = Mathf.RoundToInt(l2.z);
    }

    public bool MatchesAuthority(Vector3 serverUnity)
    {
        if (!IsAtRestOnFloor)
            return false;
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(serverUnity);
        return Mathf.RoundToInt(l2.x) == _authorityXUu
            && Mathf.RoundToInt(l2.y) == _authorityYUu
            && Mathf.RoundToInt(l2.z) == _authorityZUu;
    }

    /// <summary>
    /// Whether <see cref="GravityNpc"/> should run a walkable floor probe and pose apply this tick.
    /// Locomotion clears rest and probes every frame (walking). Stationary rested pawns skip entirely.
    /// </summary>
    public bool ShouldProbeFloor(bool locomotionActive, Vector3 serverUnity)
    {
        if (locomotionActive)
        {
            IsAtRestOnFloor = false;
            return true;
        }

        if (IsAtRestOnFloor && MatchesAuthority(serverUnity))
            return false;

        IsAtRestOnFloor = false;
        return true;
    }

    public void MarkAtRestOnFloor(Vector3 serverUnity)
    {
        IsAtRestOnFloor = true;
        CaptureAuthority(serverUnity);
    }
}