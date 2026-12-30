using System;
using UnityEngine;

/// <summary>Hear-range queries for Fineage.Game without referencing AudioWorldGate (Assembly-CSharp).</summary>
public static class WorldHearRangeGate
{
    static Func<Vector3, bool> _isWithinHearRange;

    public static void Bind(Func<Vector3, bool> isWithinHearRange) => _isWithinHearRange = isWithinHearRange;

    public static void Clear() => _isWithinHearRange = null;

    /// <summary>When unbound (EditMode / no session), fail open like AudioWorldGate with no listener.</summary>
    public static bool IsWithinHearRange(Vector3 worldPosition) =>
        _isWithinHearRange == null || _isWithinHearRange(worldPosition);
}