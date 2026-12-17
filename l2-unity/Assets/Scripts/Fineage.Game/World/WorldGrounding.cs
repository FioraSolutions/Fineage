using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One rule for standing a pawn on the world: the server height is the authority.
/// Walkable mesh within <see cref="SnapToleranceMeters"/> may replace it.
/// When the server height already sits on a lower deck and a higher walkable exists
/// in the same column (Dwarf training platform over mine geodata, DE cave decks),
/// the higher deck wins — same rule as mesh-first NPC spawn resnap. No per-tile exceptions.
/// </summary>
public static class WorldGrounding
{
    /// <summary>
    /// Max |ΔY| from the server height for a mesh hit to replace it.
    /// Covers town geodata-vs-brush (up to ~2 m) and stacked cave decks (~4 m),
    /// but not a basement shell about 9 m down.
    /// </summary>
    public const float SnapToleranceMeters = 4.2f;

    /// <summary>When two hits are this close in |ΔY|, prefer the higher deck.</summary>
    public const float NearTieMeters = 0.75f;

    /// <summary>
    /// Server Y equal to a walkable hit within this band counts as "standing on that floor"
    /// for the stacked-deck rule (geodata/mine shell under a raised static-mesh platform).
    /// </summary>
    public const float StackedDeckServerFloorEpsilonMeters = 0.05f;

    /// <summary>
    /// Pull nameplate depth toward the camera so the label does not z-fight
    /// the owner's own mesh, while still hiding behind walls and other bodies.
    /// </summary>
    public const float NameplateDepthBiasMeters = 0.15f;

    /// <summary>
    /// Choose a walkable Y nearest to <paramref name="serverY"/>.
    /// Returns <paramref name="serverY"/> when nothing is within
    /// <paramref name="tolerance"/>. Among near-ties, the higher surface wins.
    /// </summary>
    public static float PickHeight(
        float serverY,
        IList<float> walkableYs,
        float tolerance = SnapToleranceMeters)
    {
        if (walkableYs == null || walkableYs.Count == 0)
            return serverY;

        float bestAbs = float.PositiveInfinity;
        float maxWithin = float.NegativeInfinity;
        bool serverOnWalkableFloor = false;
        bool anyWithin = false;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            float abs = Mathf.Abs(y - serverY);
            if (abs > tolerance)
                continue;
            anyWithin = true;
            if (abs < bestAbs)
                bestAbs = abs;
            if (abs <= StackedDeckServerFloorEpsilonMeters)
                serverOnWalkableFloor = true;
            if (y > maxWithin)
                maxWithin = y;
        }

        if (!anyWithin)
            return serverY;

        if (serverOnWalkableFloor && maxWithin > serverY + StackedDeckServerFloorEpsilonMeters)
            return maxWithin;

        float bestY = float.NegativeInfinity;
        bool found = false;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            float abs = Mathf.Abs(y - serverY);
            if (abs > tolerance)
                continue;
            if (abs > bestAbs + NearTieMeters)
                continue;
            if (!found || y > bestY)
            {
                bestY = y;
                found = true;
            }
        }

        return found ? bestY : serverY;
    }

    /// <summary>
    /// The one "is there ground here" rule: true when a walkable height lies within
    /// <paramref name="tolerance"/> of the server height (then <paramref name="y"/> is that height).
    /// False means no ground was found: the caller must report it, not invent a height.
    /// </summary>
    public static bool TryPick(
        float serverY,
        IList<float> walkableYs,
        out float y,
        float tolerance = SnapToleranceMeters)
    {
        y = serverY;
        if (walkableYs == null)
            return false;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            if (Mathf.Abs(walkableYs[i] - serverY) > tolerance)
                continue;
            y = PickHeight(serverY, walkableYs, tolerance);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Highest walkable Y at or below <paramref name="serverY"/> (loot must rest on floor,
    /// not at the mob's body height when the packet Y is above the deck).
    /// </summary>
    public static bool TryPickFloorBelow(
        float serverY,
        IList<float> walkableYs,
        out float floorY,
        float aboveEpsilon = 0.5f)
    {
        floorY = serverY;
        if (walkableYs == null || walkableYs.Count == 0)
            return false;

        float best = float.NegativeInfinity;
        bool found = false;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            if (y > serverY + aboveEpsilon)
                continue;
            if (!found || y > best)
            {
                best = y;
                found = true;
            }
        }

        if (!found)
            return false;
        floorY = best;
        return true;
    }

    /// <summary>Closest walkable height by |ΔY| (for failure diagnostics only).</summary>
    public static bool TryGetNearestWalkableY(float serverY, IList<float> walkableYs, out float nearestY)
    {
        nearestY = serverY;
        if (walkableYs == null || walkableYs.Count == 0)
            return false;

        float bestAbs = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            float abs = Mathf.Abs(y - serverY);
            if (abs < bestAbs)
            {
                bestAbs = abs;
                nearestY = y;
                found = true;
            }
        }

        return found;
    }
}
