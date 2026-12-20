using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One rule for standing a pawn on the world: the server height is the authority.
/// Pick the nearest walkable height within <see cref="SnapToleranceMeters"/>;
/// otherwise keep the server height. No per-area or per-mob exceptions.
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
    /// Idle gravity: keep the previous deck when a new probe disagrees by less than this (meters).
    /// Prevents alternating picks among near-tie walkable hits.
    /// </summary>
    public const float IdleGroundHysteresisMeters = 0.04f;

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
    /// <summary>
    /// When <paramref name="previousY"/> is still within tolerance of <paramref name="serverY"/>,
    /// keep it if the fresh pick only differs by idle hysteresis (standing pawns).
    /// </summary>
    public static float StabilizePickedHeight(float serverY, float pickedY, float? previousY)
    {
        if (!previousY.HasValue)
            return pickedY;

        float prev = previousY.Value;
        if (Mathf.Abs(prev - serverY) > SnapToleranceMeters)
            return pickedY;
        if (Mathf.Abs(pickedY - prev) <= IdleGroundHysteresisMeters)
            return prev;
        return pickedY;
    }

    public static float PickHeight(
        float serverY,
        IList<float> walkableYs,
        float tolerance = SnapToleranceMeters)
    {
        if (walkableYs == null || walkableYs.Count == 0)
            return serverY;

        float bestAbs = float.PositiveInfinity;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float abs = Mathf.Abs(walkableYs[i] - serverY);
            if (abs < bestAbs)
                bestAbs = abs;
        }

        if (bestAbs > tolerance)
            return serverY;

        float bestY = float.NegativeInfinity;
        bool found = false;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            float abs = Mathf.Abs(y - serverY);
            if (abs > bestAbs + NearTieMeters)
                continue;
            if (!found || y > bestY)
            {
                bestY = y;
                found = true;
            }
        }

        if (!found)
            return serverY;

        if (TryPickElevatedWalkDeck(serverY, walkableYs, bestY, tolerance, out float elevatedY))
            return elevatedY;
        return bestY;
    }

    /// <summary>
    /// Thin walk meshes (Orc plaza platform, town sidewalks) often carry a server Z on geodata under the deck.
    /// When a lower hit was snapped but a higher deck is still within tolerance, step onto the deck.
    /// </summary>
    const float ElevatedDeckServerSlackMeters = 0.3f;

    static bool TryPickElevatedWalkDeck(
        float serverY,
        IList<float> walkableYs,
        float pickedY,
        float tolerance,
        out float elevatedY)
    {
        elevatedY = pickedY;
        float highestInTol = float.NegativeInfinity;
        float lowestInTol = float.PositiveInfinity;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            if (Mathf.Abs(y - serverY) > tolerance)
                continue;
            if (y > highestInTol)
                highestInTol = y;
            if (y < lowestInTol)
                lowestInTol = y;
        }

        if (highestInTol <= serverY + 0.02f || pickedY >= serverY - 0.02f)
            return false;
        if (serverY - pickedY > ElevatedDeckServerSlackMeters)
            return false;
        if (highestInTol - lowestInTol > tolerance)
            return false;
        if (highestInTol - serverY <= serverY - pickedY)
            return false;
        elevatedY = highestInTol;
        return true;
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
