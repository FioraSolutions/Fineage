using System;
using UnityEngine;

public sealed partial class L2PawnRange
{
    public const float AdjustSkipUu = 200f;

    /// <summary>Minimum MoveState leg (meters) before chase visual preservation may apply.</summary>
    public const float ChaseVisualMinLegMeters = 0.12f;

    /// <summary>
    /// Horizontal wire drift above this (L2 UU) forces a normal snap even for chasing mobs
    /// (avoids running through walls on huge desync).
    /// </summary>
    public const float ChaseVisualMaxDriftUu = 1200f;



    /// <summary>
    /// Point on the Dist circle along packet origin → target Location.
    /// Same 2D ring L2 uses in APawn::ReachedDestination when the goal is a pawn.
    /// </summary>





    /// <summary>
    /// UGameEngine::AdjustPawnLocation. 3D skip is 200 UU; this uses the same 2D gate.
    /// The viewport pawn is not FarMoved. Every other pawn is.
    /// </summary>

}
