using UnityEngine;

public partial class EntityIdentity
{
    /// <summary>Mobius NpcInfo insideZone: 0 normal, 1 water, 2 flying.</summary>
    public byte InsideZone { get; set; }

    /// <summary>Mobius ChangeMoveType: swim gait speeds and swim locomotion clips.</summary>
    public bool InWater { get; set; }

    /// <summary>Mobius NpcInfo trailing isFlying flag.</summary>
    public bool ServerReportsFlying { get; set; }

    float _lastValidGroundY;
    bool _hasLastValidGroundY;

    /// <summary>Last mesh-grounded root Y at this XY; used when terrain is missing or wire Z is unusable.</summary>
    public bool HasLastValidGroundY => _hasLastValidGroundY;

    public float LastValidGroundY => _lastValidGroundY;

    public void NoteLastValidGroundY(float rootY)
    {
        _lastValidGroundY = rootY;
        _hasLastValidGroundY = true;
    }

    public void ClearLastValidGroundY()
    {
        _hasLastValidGroundY = false;
    }

    /// <summary>
    /// Height anchor for walk probes and locomotion when wire Z cannot be trusted.
    /// </summary>
    public float GroundHeightAuthority(float currentRootY)
    {
        if (_hasLastValidGroundY)
            return _lastValidGroundY;
        if (_hasServerPosition)
            return _serverPosition.y;
        return currentRootY;
    }
}