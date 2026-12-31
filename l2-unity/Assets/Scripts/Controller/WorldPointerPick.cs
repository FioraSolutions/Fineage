using UnityEngine;

/// <summary>
/// Unified mouse-ray pick for world pointer: drop, entity, or move (#3054 PR A).
/// Interactive hits win only when they are not behind a closer solid blocker.
/// </summary>
public static class WorldPointerPick
{
    public const float BlockerClearanceMeters = 0.3f;

    /// <summary>Walk hit this far above the subject ⇒ underground for move-only clicks (#3054).</summary>
    public const float WalkSurfaceAboveSubjectMeters = 1f;
    public const int MaxRaycastHits = 32;

    static readonly RaycastHit[] RayHits = new RaycastHit[MaxRaycastHits];

    public enum Kind
    {
        None = 0,
        Drop = 1,
        Entity = 2,
        Move = 3,
    }

    public struct Result
    {
        public Kind PickKind;
        public ItemEntity Drop;
        public Entity Entity;
        public RaycastHit MoveHit;
        public RaycastHit EntityHit;
        public float DropAlongRay;
        public float EntityAlongRay;
        public float BlockerAlongRay;
        public bool HasBlocker;
    }

    /// <summary>
    /// One rule for click, cursor, and drop hover: drop &gt; entity &gt; move.
    /// </summary>
    public static void Resolve(
        Ray ray,
        float maxDistance,
        LayerMask clickThroughMask,
        ItemDropPicker dropPicker,
        ItemEntity stickyDrop,
        Transform localPlayerRoot,
        out Result result)
    {
        result = default;
        if (maxDistance <= 0f)
            return;

        float maxDist = Mathf.Min(maxDistance, EntityPick.DefaultMaxDistance);
        TryGetNearestBlocker(ray, maxDist, localPlayerRoot, out bool hasBlocker, out float blockerDist, out RaycastHit blockerHit);
        result.HasBlocker = hasBlocker;
        result.BlockerAlongRay = hasBlocker ? blockerDist : float.PositiveInfinity;

        if (dropPicker != null
            && dropPicker.TryPick(ray, maxDist, stickyDrop, out ItemEntity drop, out float dropAlong)
            && IsInteractiveHitClear(dropAlong, blockerDist, hasBlocker)
            && !IsSubjectBelowWalkSurfaceHit(ray, maxDist, clickThroughMask, drop.transform.position))
        {
            result.PickKind = Kind.Drop;
            result.Drop = drop;
            result.DropAlongRay = dropAlong;
            return;
        }

        if (TryGetNearestEntityHit(ray, maxDist, out Entity entity, out RaycastHit entityHit, out float entityAlong)
            && IsEntityHitClear(entityAlong, entityHit, hasBlocker, blockerDist, blockerHit)
            && !IsSubjectBelowWalkSurfaceHit(ray, maxDist, clickThroughMask, entity.transform.position))
        {
            result.PickKind = Kind.Entity;
            result.Entity = entity;
            result.EntityHit = entityHit;
            result.EntityAlongRay = entityAlong;
            return;
        }

        if (EntityPick.TryPickMove(ray, maxDist, clickThroughMask, out RaycastHit moveHit)
            && !EntityPick.IsLobbyPresentation(moveHit.collider))
        {
            result.PickKind = Kind.Move;
            result.MoveHit = moveHit;
            return;
        }

        result.PickKind = Kind.None;
    }

    public static bool IsInteractiveHitClear(float interactiveAlongRay, float blockerAlongRay, bool hasBlocker)
    {
        if (!hasBlocker)
            return true;
        return interactiveAlongRay <= blockerAlongRay + BlockerClearanceMeters;
    }

    static bool IsEntityHitClear(
        float entityAlongRay,
        RaycastHit entityHit,
        bool hasBlocker,
        float blockerAlongRay,
        RaycastHit blockerHit)
    {
        if (IsInteractiveHitClear(entityAlongRay, blockerAlongRay, hasBlocker))
            return true;
        if (!hasBlocker)
            return false;
        return entityHit.point.y > blockerHit.point.y + BlockerClearanceMeters;
    }

    /// <summary>
    /// Drops and mobs under the walk surface along this ray (e.g. catacomb floor below clicked terrain)
    /// stay move-only even when a tall pick volume is hit above (#3054).
    /// </summary>
    static bool IsSubjectBelowWalkSurfaceHit(
        Ray ray,
        float maxDistance,
        LayerMask clickThroughMask,
        Vector3 subjectWorldPosition)
    {
        if (!EntityPick.TryPickMove(ray, maxDistance, clickThroughMask, out RaycastHit moveHit)
            || EntityPick.IsLobbyPresentation(moveHit.collider))
            return false;

        return moveHit.point.y - subjectWorldPosition.y > WalkSurfaceAboveSubjectMeters;
    }

    static bool TryGetNearestBlocker(
        Ray ray,
        float maxDistance,
        Transform localPlayerRoot,
        out bool hasBlocker,
        out float alongRay,
        out RaycastHit hit)
    {
        hit = default;
        alongRay = float.PositiveInfinity;
        hasBlocker = false;
        if (!WorldPointerBlockerMask.TryGetMask(out LayerMask mask))
            return false;

        int count = Physics.RaycastNonAlloc(
            ray,
            RayHits,
            maxDistance,
            mask,
            QueryTriggerInteraction.Ignore);
        if (count <= 0)
            return false;

        float best = float.PositiveInfinity;
        int bestIndex = -1;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = RayHits[i];
            Collider col = candidate.collider;
            if (col == null || ShouldIgnoreBlocker(col, localPlayerRoot))
                continue;
            if (candidate.distance >= best)
                continue;
            best = candidate.distance;
            bestIndex = i;
        }

        if (bestIndex < 0)
            return false;

        hit = RayHits[bestIndex];
        alongRay = hit.distance;
        hasBlocker = true;
        return true;
    }

    static bool ShouldIgnoreBlocker(Collider collider, Transform localPlayerRoot)
    {
        if (collider == null)
            return true;
        if (EntityPick.IsLobbyPresentation(collider))
            return true;
        if (collider.GetComponentInParent<Entity>() != null)
            return true;
        if (localPlayerRoot != null)
        {
            Transform t = collider.transform;
            if (t == localPlayerRoot || t.IsChildOf(localPlayerRoot))
                return true;
        }

        return false;
    }

    static bool TryGetNearestEntityHit(
        Ray ray,
        float maxDistance,
        out Entity entity,
        out RaycastHit hit,
        out float alongRay)
    {
        entity = null;
        hit = default;
        alongRay = float.PositiveInfinity;
        int entityClick = LayerMask.GetMask("EntityClick");
        if (entityClick == 0)
            return false;

        int count = Physics.RaycastNonAlloc(
            ray,
            RayHits,
            maxDistance,
            entityClick,
            QueryTriggerInteraction.Collide);
        if (count <= 0)
            return false;

        float best = float.PositiveInfinity;
        int bestIndex = -1;
        Entity bestEntity = null;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = RayHits[i];
            if (candidate.collider == null || EntityPick.IsLobbyPresentation(candidate.collider))
                continue;
            Entity found = candidate.collider.GetComponentInParent<Entity>();
            if (found == null)
                continue;
            if (candidate.distance >= best)
                continue;
            best = candidate.distance;
            bestIndex = i;
            bestEntity = found;
        }

        if (bestIndex < 0 || bestEntity == null)
            return false;

        hit = RayHits[bestIndex];
        alongRay = hit.distance;
        entity = bestEntity;
        return true;
    }
}