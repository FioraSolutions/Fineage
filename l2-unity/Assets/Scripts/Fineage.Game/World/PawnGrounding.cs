using UnityEngine;

/// <summary>
/// Shared rules for when a pawn root may be vertically adjusted by gravity / mesh settle.
/// Stops idle ping-pong from walkable probes that disagree by a few millimeters frame-to-frame.
/// </summary>
public static class PawnGrounding
{
    /// <summary>
    /// When the pawn is not in locomotion, ignore vertical mesh tweaks smaller than this (meters).
    /// Matches visible stability: idle sway stays on the skeleton, not the root transform.
    /// </summary>
    public const float IdleVerticalDeadZoneMeters = 0.025f;

    /// <summary>Locomotion may apply smaller vertical corrections so feet stay on the deck while moving.</summary>
    public const float MovingVerticalDeadZoneMeters = 0.005f;

    public static bool ShouldApplyGravitySnap(Vector3 feet, Vector3 stood, bool isMoving)
    {
        float deadZone = isMoving ? MovingVerticalDeadZoneMeters : IdleVerticalDeadZoneMeters;

        float dx = stood.x - feet.x;
        float dz = stood.z - feet.z;
        if (dx * dx + dz * dz > 0.0001f)
            return true;

        float dy = stood.y - feet.y;
        return Mathf.Abs(dy) >= deadZone;
    }
}