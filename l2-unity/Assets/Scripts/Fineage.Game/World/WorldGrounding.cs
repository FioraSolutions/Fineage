using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One rule for standing a pawn on the world: the server height is the authority.
/// Pick the nearest walkable height within <see cref="SnapToleranceMeters"/> downward
/// and <see cref="MaxUpwardSnapMeters"/> upward; otherwise keep the server height.
/// No per-area or per-mob exceptions.
/// </summary>
public static class WorldGrounding
{
    /// <summary>
    /// Max downward drop from the server height for a mesh hit to replace it.
    /// Covers town geodata-vs-brush (up to ~2 m) and stacked cave decks (~4 m),
    /// but not a basement shell about 9 m down.
    /// </summary>
    public const float SnapToleranceMeters = 4.2f;

    /// <summary>
    /// Max upward lift above the server height for a walkable hit to replace it (#2247).
    /// Prevents floor pawns from snapping up onto raised concrete ledges, overhangs,
    /// or upper stories while still allowing thin plaza decks and gentle floor slopes.
    /// </summary>
    public const float MaxUpwardSnapMeters = 1.5f;

    /// <summary>Max separation between two near-tie surfaces when preferring the higher deck.</summary>
    public const float NearTieMeters = 0.75f;

    /// <summary>
    /// Max |ΔY| difference from the closest hit for another surface to count as a near-tie
    /// (~1 Interlude geodata quantum, 8 UU ≈ 0.15 m). Prevents a distant raised ledge from
    /// beating an exact floor hit under the pawn (#2247).
    /// </summary>
    public const float NearTieDeltaMeters = 0.15f;

    /// <summary>
    /// Max solid deck thickness above a lower walkable surface for <see cref="TryPickElevatedWalkDeck"/> (#2529).
    /// Two walkable surfaces at the same XZ separated by at most this height cannot be separate stories:
    /// a pawn snapped to the lower surface would be buried inside the upper deck.
    /// Thin walk meshes (Orc plaza platform, town sidewalks) often carry server Z on geodata under the deck;
    /// when a lower hit was snapped but a thin solid deck is directly overhead, step onto the deck.
    /// Separate stories, canopies, and raised overhangs sit farther apart and are never bridged.
    /// </summary>
    public const float MaxSolidDeckThicknessMeters = 1.5f;

    /// <summary>
    /// Pull nameplate depth toward the camera so the label does not z-fight
    /// the owner's own mesh, while still hiding behind walls and other bodies.
    /// </summary>
    public const float NameplateDepthBiasMeters = 0.15f;

    static bool IsWithinSnapRange(float serverY, float candidateY, float tolerance)
    {
        float delta = candidateY - serverY;
        if (delta < 0f)
            return -delta <= tolerance;
        float maxUp = tolerance < MaxUpwardSnapMeters ? tolerance : MaxUpwardSnapMeters;
        return delta <= maxUp;
    }

    /// <summary>
    /// Choose a walkable Y nearest to <paramref name="serverY"/>.
    /// Returns <paramref name="serverY"/> when nothing is within snap range.
    /// Among genuine near-ties, the higher surface wins.
    /// </summary>
    public static float PickHeight(
        float serverY,
        IList<float> walkableYs,
        float tolerance = SnapToleranceMeters)
    {
        if (walkableYs == null || walkableYs.Count == 0)
            return serverY;

        float bestAbs = float.PositiveInfinity;
        float nearestY = serverY;
        bool hasAny = false;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            if (!IsWithinSnapRange(serverY, y, tolerance))
                continue;
            float abs = Mathf.Abs(y - serverY);
            if (!hasAny || abs < bestAbs || (Mathf.Approximately(abs, bestAbs) && y > nearestY))
            {
                bestAbs = abs;
                nearestY = y;
                hasAny = true;
            }
        }

        if (!hasAny)
            return serverY;

        float bestY = nearestY;
        for (int i = 0; i < walkableYs.Count; i++)
        {
            float y = walkableYs[i];
            if (!IsWithinSnapRange(serverY, y, tolerance))
                continue;
            float abs = Mathf.Abs(y - serverY);
            if (abs > bestAbs + NearTieDeltaMeters)
                continue;
            if (y - nearestY > NearTieMeters)
                continue;
            if (y > bestY)
                bestY = y;
        }

        if (TryPickElevatedWalkDeck(serverY, walkableYs, bestY, tolerance, out float elevatedY))
            return elevatedY;
        return bestY;
    }

    /// <summary>
    /// Max downward gap between <paramref name="serverY"/> and the picked lower hit before skipping
    /// elevated-deck step-up (geodata quantization can exceed ~0.3 m under plaza meshes; #2529).
    /// </summary>
    const float ElevatedDeckServerSlackMeters = 0.5f;

    /// <summary>
    /// Thin walk decks at this separation and above are raised shop counters / head-height props (#2711),
    /// not a plaza stone cap to step onto when geodata matches the floor layer within <see cref="surfaceEpsilon"/>.
    /// Town square platforms (Dion plaza tile, #3547) are thinner and still use elevated-deck stepping.
    /// </summary>
    const float WalkDeckOverheadObstructionMinMeters = 0.4f;

    static bool TryPickElevatedWalkDeck(
        float serverY,
        IList<float> walkableYs,
        float pickedY,
        float tolerance,
        out float elevatedY)
    {
        elevatedY = pickedY;
        const float surfaceEpsilon = 0.02f;

        // Slack applies only when the server height sits on/near geodata below a picked low hit — not when
        // the packet Y is clearly on a raised plaza deck above the snapped terrain (#2529 Adventure Guildsman).
        if (serverY <= pickedY + surfaceEpsilon
            && pickedY - serverY > ElevatedDeckServerSlackMeters)
            return false;

        void tryDeckAbovePicked(float y, ref float bestDeck, ref bool found)
        {
            if (!IsWithinSnapRange(serverY, y, tolerance))
                return;
            if (y - pickedY > MaxSolidDeckThicknessMeters)
                return;
            // #2711 / #3180: server height already on the picked walk surface — do not step onto a raised
            // shop counter directly overhead. Sub-epsilon geodata under a thin plaza cap still steps (#3547).
            if (Mathf.Abs(serverY - pickedY) < surfaceEpsilon
                && y > pickedY + surfaceEpsilon
                && y - pickedY >= WalkDeckOverheadObstructionMinMeters)
                return;
            if (!found || y > bestDeck)
            {
                bestDeck = y;
                found = true;
            }
        }

        float bestDeck = float.NegativeInfinity;
        bool found = false;
        bool geoQuantizationNearPick =
            pickedY <= serverY + NearTieDeltaMeters
            || (serverY < pickedY && serverY - pickedY >= -NearTieDeltaMeters);

        if (pickedY < serverY - surfaceEpsilon)
        {
            // Downward snap under packet height: thin walk deck may sit between picked terrain and serverY (#2529).
            for (int i = 0; i < walkableYs.Count; i++)
            {
                float y = walkableYs[i];
                if (y > pickedY + surfaceEpsilon && y <= serverY + surfaceEpsilon)
                    tryDeckAbovePicked(y, ref bestDeck, ref found);
            }

            // Reject weak upward lifts onto ledges above serverY (#2247 / #2701 gremlin hall).
            for (int i = 0; i < walkableYs.Count; i++)
            {
                float y = walkableYs[i];
                if (y <= serverY + surfaceEpsilon)
                    continue;
                if (y - serverY <= serverY - pickedY)
                    continue;
                tryDeckAbovePicked(y, ref bestDeck, ref found);
            }
        }
        else if (geoQuantizationNearPick)
        {
            // Server at or slightly below nearest walkable (geodata quantization); step onto deck above (#2529).
            for (int i = 0; i < walkableYs.Count; i++)
            {
                float y = walkableYs[i];
                if (y <= pickedY + surfaceEpsilon)
                    continue;
                tryDeckAbovePicked(y, ref bestDeck, ref found);
            }
        }
        else
            return false;

        if (!found)
            return false;
        elevatedY = bestDeck;
        return true;
    }

    /// <summary>
    /// The one "is there ground here" rule: true when a walkable height lies within
    /// snap range of the server height (then <paramref name="y"/> is that height).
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
            if (!IsWithinSnapRange(serverY, walkableYs[i], tolerance))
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