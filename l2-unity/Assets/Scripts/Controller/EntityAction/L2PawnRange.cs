using System;
using UnityEngine;

public sealed partial class L2PawnRange
{
    public const float AdjustSkipUu = 200f;

    /// <summary>
    /// Beyond this horizontal wire drift (UU), chase-visual preservation never runs — genuine
    /// teleports, respawns, and blinks must hard-snap like Mobius FarMoved.
    /// </summary>
    public const float ChaseVisualMaxWarpUu = 1000f;



    /// <summary>
    /// Point on the Dist circle along packet origin → target Location.
    /// Same 2D ring L2 uses in APawn::ReachedDestination when the goal is a pawn.
    /// </summary>





    /// <summary>
    /// UGameEngine::AdjustPawnLocation. 3D skip is 200 UU; this uses the same 2D gate.
    /// The viewport pawn is not FarMoved. Every other pawn is.
    /// </summary>

}
