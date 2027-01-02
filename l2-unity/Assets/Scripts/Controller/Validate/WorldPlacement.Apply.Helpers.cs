using System.Collections.Generic;
using UnityEngine;

public static partial class WorldPlacement
{
    static readonly List<float> _scratchYs = new List<float>(32);

    /// <summary>Non-alloc walk probe hit buffer (one probe pass at a time).</summary>
    const int WalkProbeHitCapacity = 64;
    static readonly RaycastHit[] WalkProbeHits = new RaycastHit[WalkProbeHitCapacity];

    static LayerMask ResolveDefaultGroundMask()
    {
        World world = ControllerPacketServices.GameWorld;
        if (world != null)
            return world.GroundMask;
        return Physics.DefaultRaycastLayers;
    }

    /// <summary>
    /// Snap to the walkable floor nearest the server height at the server XY.
    /// Water is never a floor and never a reason to move: a pawn standing in a
    /// shallow pond stands on its bed, as in the retail client. If nothing walkable
    /// is within <see cref="WorldGrounding.SnapToleranceMeters"/>, the server height is kept.
    /// </summary>
    public static bool TrySnapWalkable(Vector3 serverPos, LayerMask mask, out Vector3 snapped)
    {
        CollectWalkableYs(serverPos, mask, _scratchYs);
        bool found = WorldGrounding.TryPick(serverPos.y, _scratchYs, out float y);
        snapped = new Vector3(serverPos.x, y, serverPos.z);
        return found;
    }

    /// <summary>
    /// Every walkable height under <paramref name="position"/> (the same probe spawn, teleport, move and gravity use).
    /// </summary>
    public static void ProbeWalkableYs(Vector3 position, System.Collections.Generic.List<float> ys)
    {
        CollectWalkableYs(position, WalkableMask(null), ys);
    }

    /// <summary>
    /// Feet on the walkable sheet nearest to the current Y. A miss keeps Y;
    /// never free-falls onto a distant shell or a water surface.
    /// </summary>
    public static Vector3 KeepOnBrush(Vector3 feet)
    {
        return KeepOnBrushForPawn(feet, feet.y);
    }

    /// <summary>
    /// CharInfo / gravity / move settle: keep <paramref name="feet"/> XZ but pick walkable Y
    /// from the deck nearest <paramref name="serverY"/> (same rule as spawn).
    /// On miss, server Y is kept — never snap to a distant upper lip from visual drift.
    /// </summary>
    public static Vector3 KeepOnBrushForPawn(Vector3 feet, float serverY)
    {
        Vector3 reference = new Vector3(feet.x, serverY, feet.z);
        if (TrySnapWalkable(reference, WalkableMask(null), out Vector3 snapped))
            return new Vector3(feet.x, snapped.y, feet.z);
        return new Vector3(feet.x, serverY, feet.z);
    }

    /// <summary>
    /// Multi-layer walkable probe at <paramref name="feet"/> (server Y is authority on Y).
    /// The raycast hit is ignored; batched single-hit probes are not safe on stepped floors.
    /// </summary>
    public static bool TrySnapWalkableFromRaycastHit(Vector3 feet, RaycastHit hit, out Vector3 snapped)
    {
        snapped = feet;
        if (!IsWalkableHit(hit))
            return false;
        return TrySnapWalkable(feet, WalkableMask(null), out snapped);
    }

    /// <summary>
    /// Street under a point: same pipeline as spawn/move. Kept so existing
    /// call sites share the one snap rule.
    /// </summary>
    public static bool TryStreetDeck(Vector3 position, LayerMask mask, out float y)
    {
        y = position.y;
        if (!TrySnapWalkable(position, mask, out Vector3 snapped))
            return false;
        y = snapped.y;
        return Mathf.Abs(y - position.y) > 0.001f;
    }

    /// <summary>True when a walkable surface is within <paramref name="meters"/> of the feet.</summary>
    public static bool HasFloorWithin(Vector3 feet, float meters)
    {
        _scratchYs.Clear();
        AppendHits(feet, feet.y + 0.2f, meters + 0.2f, WalkableMask(null), 0.2f, _scratchYs);
        for (int i = 0; i < _scratchYs.Count; i++)
        {
            if (Mathf.Abs(_scratchYs[i] - feet.y) <= meters)
                return true;
        }
        return false;
    }

    /// <summary>
    /// True when the walkable probe finds any surface at this XY (tile mesh present).
    /// Used to know whether spawn/item settle can finish or must wait for tile physics.
    /// </summary>
    public static bool HasAnyWalkableHit(Vector3 position, LayerMask? groundMask = null)
    {
        CollectWalkableYs(position, WalkableMask(groundMask), _scratchYs);
        return _scratchYs.Count > 0;
    }

    public static bool TryResolveMeshY(Vector3 position, LayerMask? groundMask, out float y)
    {
        y = position.y;
        if (!TrySnapWalkable(position, WalkableMask(groundMask), out Vector3 snapped))
            return false;
        y = snapped.y;
        return true;
    }

    static void CollectWalkableYs(Vector3 position, LayerMask mask, List<float> ys)
    {
        CollectWalkableYs(position, mask, ys, 0f);
    }

    /// <summary>Pawn footprint radius for downward probes at raised-platform edges (#2529).</summary>
    const float WalkProbeFootprintRadiusMeters = 0.4f;

    /// <summary>
    /// Headroom-bounded downward probe start above server Y: stays below overhead roofs, canopies,
    /// and upper stories while clearing every surface within <see cref="WorldGrounding.MaxUpwardSnapMeters"/>.
    /// PhysX RaycastAll/SphereCastAll returns at most one hit per MeshCollider, so a +50 m ray hits a
    /// canopy/upper layer on a multi-layer static mesh (e.g. Orc_signalfire) and hides the deck below.
    /// </summary>
    const float HeadroomProbeAboveMeters = WorldGrounding.MaxUpwardSnapMeters + 0.1f;

    static void CollectWalkableYs(Vector3 position, LayerMask mask, List<float> ys, float maxDrop)
    {
        ys.Clear();
        float drop = maxDrop > 0.001f ? maxDrop : DefaultMaxDistance;
        float headroomOriginY = position.y + HeadroomProbeAboveMeters;
        float headroomDistance = HeadroomProbeAboveMeters + drop;
        AppendHits(position, headroomOriginY, headroomDistance, mask, 0f, ys);
        AppendHits(position, headroomOriginY, headroomDistance, mask, WalkProbeFootprintRadiusMeters, ys);

        float originY = position.y + DefaultStartAbove;
        float distance = DefaultStartAbove + drop;
        AppendHits(position, originY, distance, mask, 0f, ys);
        // Thin rays at plaza/platform edges can hit only terrain underneath while the deck top sits
        // just outside the ray footprint; always union the same footprint sphere gravity uses.
        AppendHits(position, originY, distance, mask, WalkProbeFootprintRadiusMeters, ys);
        if (ys.Count == 0)
            AppendHits(position, HighOriginY, HighMaxDistance, mask, 0f, ys);
        if (ys.Count == 0)
            AppendHits(position, HighOriginY, HighMaxDistance, mask, WalkProbeFootprintRadiusMeters, ys);
    }

    static void AppendHits(
        Vector3 position,
        float originY,
        float maxDistance,
        LayerMask mask,
        float sphereRadius,
        List<float> ys)
    {
        Vector3 origin = new Vector3(position.x, originY, position.z);
        // Front faces only: the baked BSP mesh carries a reversed copy of every triangle, and a downward probe
        // must land on the upward-facing copy, never on a reversed duplicate or a ceiling underside.
        int hitCount = sphereRadius > 0.001f
            ? Physics.SphereCastNonAlloc(
                origin,
                sphereRadius,
                Vector3.down,
                WalkProbeHits,
                maxDistance,
                mask,
                QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                WalkProbeHits,
                maxDistance,
                mask,
                QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = WalkProbeHits[i];
            if (!IsWalkableHit(hit))
                continue;
            ys.Add(hit.point.y);
        }
    }

    static bool IsWalkableHit(RaycastHit hit)
    {
        if (hit.collider == null)
            return false;
        if (hit.normal.y < 0.5f)
            return false;
        if (IsWaterCollider(hit.collider) || IsActorCollider(hit.collider))
            return false;
        return true;
    }

    static bool IsWaterCollider(Collider collider)
    {
        if (collider == null)
            return false;

        int water = LayerMask.NameToLayer("Water");
        Transform t = collider.transform;
        for (int depth = 0; depth < 4 && t != null; depth++, t = t.parent)
        {
            if (water >= 0 && t.gameObject.layer == water)
                return true;
            string n = t.name;
            if (string.IsNullOrEmpty(n))
                continue;
            string lower = n.ToLowerInvariant();
            if (lower.Contains("watervolume")
                || lower.Contains("l2watervolumes")
                || lower == "l2water"
                || lower.Contains("waterplane")
                || lower.Contains("watersurface")
                || lower.Contains("water_surface"))
                return true;
        }

        return false;
    }

    static bool IsActorCollider(Collider collider)
    {
        if (collider == null)
            return false;

        Transform t = collider.transform;
        for (int depth = 0; depth < 6 && t != null; depth++, t = t.parent)
        {
            if (t.GetComponent<CharacterController>() != null)
                return true;
            string n = t.name;
            if (!string.IsNullOrEmpty(n) && n.IndexOf("click_area", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }
}
