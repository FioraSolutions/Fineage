using UnityEngine;

/// <summary>
/// CharInfo / remote-user walk grounding rest (#2974 / #3066): skip full
/// <see cref="WorldPlacement.CollectWalkableYs"/> probes while resting on a deck until
/// locomotion, server authority moves, local XZ moves, or the feet lose the floor.
/// </summary>
public struct CharInfoWalkGroundProbe
{
    NpcGravityRestingAtFloor _rest;
    int _restFeetXUu;
    int _restFeetZUu;

    public void Invalidate() => _rest.InvalidateAtRest();

    public bool ShouldProbeFloor(
        bool locomotionActive,
        Vector3 feetUnity,
        Vector3 serverUnity,
        bool feetAlignedWithWalkMesh)
    {
        if (locomotionActive)
            return _rest.ShouldProbeFloor(true, serverUnity, feetAlignedWithWalkMesh);

        if (_rest.IsAtRestOnFloor && FeetMovedSinceRest(feetUnity))
        {
            _rest.InvalidateAtRest();
            return true;
        }

        return _rest.ShouldProbeFloor(false, serverUnity, feetAlignedWithWalkMesh);
    }

    public void MarkAtRestOnFloor(Vector3 feetUnity, Vector3 serverUnity)
    {
        _rest.MarkAtRestOnFloor(serverUnity);
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(feetUnity);
        _restFeetXUu = Mathf.RoundToInt(l2.x);
        _restFeetZUu = Mathf.RoundToInt(l2.z);
    }

    bool FeetMovedSinceRest(Vector3 feetUnity)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(feetUnity);
        return Mathf.RoundToInt(l2.x) != _restFeetXUu || Mathf.RoundToInt(l2.z) != _restFeetZUu;
    }
}