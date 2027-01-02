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
        out Result result) =>
        Resolve(ray, maxDistance, clickThroughMask, dropPicker, stickyDrop, localPlayerRoot, null, out result);

    /// <param name="shiftHeldForDeadEntityPick">
    /// When null, live Shift keys apply (#3285). EditMode passes an explicit value.
    /// </param>
    public static void Resolve(
        Ray ray,
        float maxDistance,
        LayerMask clickThroughMask,
        ItemDropPicker dropPicker,
        ItemEntity stickyDrop,
        Transform localPlayerRoot,
        bool? shiftHeldForDeadEntityPick,
        out Result result)
    {
        result = default;
        if (maxDistance <= 0f)
            return;

        bool allowDeadEntityPick = shiftHeldForDeadEntityPick ?? GameShift.IsHeld;
        float maxDist = Mathf.Min(maxDistance, EntityPick.DefaultMaxDistance);
        TryGetNearestBlocker(ray, maxDist, localPlayerRoot, out bool hasBlocker, out float blockerDist, out RaycastHit blockerHit);
        result.HasBlocker = hasBlocker;
        result.BlockerAlongRay = hasBlocker ? blockerDist : float.PositiveInfinity;

        if (dropPicker != null
            && dropPicker.TryPick(ray, maxDist, stickyDrop, out ItemEntity drop, out float dropAlong)
            && IsDropHitClear(ray, maxDist, dropAlong, drop, localPlayerRoot)
            && !IsSubjectBelowWalkSurfaceHit(ray, maxDist, clickThroughMask, drop.transform.position, null))
        {
            result.PickKind = Kind.Drop;
            result.Drop = drop;
            result.DropAlongRay = dropAlong;
            return;
        }

        if (TryGetNearestEntityHit(ray, maxDist, allowDeadEntityPick, out Entity entity, out RaycastHit entityHit, out float entityAlong)
            && IsEntityHitClear(ray, maxDist, entityAlong, entity, localPlayerRoot)
            && !IsSubjectBelowWalkSurfaceHit(ray, maxDist, clickThroughMask, entity.transform.position, entity))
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
        Ray ray,
        float maxDistance,
        float entityAlongRay,
        Entity entity,
        Transform localPlayerRoot)
    {
        return !HasOccludingBlockerBefore(ray, maxDistance, entityAlongRay, entity, localPlayerRoot);
    }

    static bool IsDropHitClear(
        Ray ray,
        float maxDistance,
        float dropAlongRay,
        ItemEntity drop,
        Transform localPlayerRoot)
    {
        if (drop == null)
            return false;
        float footprint = 0.35f;
        var col = drop.GetComponent<Collider>();
        if (col != null)
            footprint = Mathf.Max(col.bounds.extents.x, col.bounds.extents.z);

        return !HasOccludingBlockerBeforeSubject(
            ray,
            maxDistance,
            dropAlongRay,
            drop.transform.position,
            footprint,
            localPlayerRoot);
    }

    /// <summary>
    /// True when a solid along the ray lies closer than the interactive hit and is not
    /// ignorable walk geometry directly under the subject's feet (#3184).
    /// </summary>
    static bool HasOccludingBlockerBefore(
        Ray ray,
        float maxDistance,
        float interactiveAlongRay,
        Entity entity,
        Transform localPlayerRoot)
    {
        float footprint = WorldPointerFootBlockerPolicy.ResolveFootprintRadiusMeters(entity);
        return HasOccludingBlockerBeforeSubject(
            ray,
            maxDistance,
            interactiveAlongRay,
            entity != null ? entity.transform.position : Vector3.zero,
            footprint,
            localPlayerRoot,
            entity);
    }

    static bool HasOccludingBlockerBeforeSubject(
        Ray ray,
        float maxDistance,
        float interactiveAlongRay,
        Vector3 subjectWorldPosition,
        float footprintRadiusMeters,
        Transform localPlayerRoot,
        Entity entityForFootIgnore = null)
    {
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

        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = RayHits[i];
            Collider col = candidate.collider;
            if (col == null || ShouldIgnoreBlocker(col, localPlayerRoot))
                continue;
            if (candidate.distance >= interactiveAlongRay - BlockerClearanceMeters)
                continue;

            bool ignorable = entityForFootIgnore != null
                ? WorldPointerFootBlockerPolicy.IsIgnorableFootAdjacentWalkBlocker(candidate, entityForFootIgnore)
                : WorldPointerFootBlockerPolicy.IsIgnorableFootAdjacentWalkBlocker(
                    candidate,
                    subjectWorldPosition,
                    footprintRadiusMeters);
            // Walk sheets directly under the subject's feet are not LOS blockers only when the
            // viewer is on or above that surface. From below a bridge deck, the deck still occludes (#3184).
            if (ignorable && ray.origin.y < candidate.point.y - BlockerClearanceMeters)
                ignorable = false;
            if (ignorable)
                continue;

            // Interactive hit above walk geometry (flying mob, merchant head over counter): not LOS-blocked (#3054).
            Vector3 interactivePoint = ray.GetPoint(interactiveAlongRay);
            if (interactivePoint.y > candidate.point.y + BlockerClearanceMeters
                && ray.origin.y >= candidate.point.y - BlockerClearanceMeters)
                continue;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Drops and mobs under the walk surface along this ray (e.g. catacomb floor below clicked terrain)
    /// stay move-only even when a tall pick volume is hit above (#3054).
    /// </summary>
    static bool IsSubjectBelowWalkSurfaceHit(
        Ray ray,
        float maxDistance,
        LayerMask clickThroughMask,
        Vector3 subjectWorldPosition,
        Entity subjectEntity)
    {
        if (!TryPickMoveSkippingSubjectPickVolume(ray, maxDistance, clickThroughMask, subjectEntity, out RaycastHit moveHit)
            || EntityPick.IsLobbyPresentation(moveHit.collider))
            return false;

        if (!WorldPointerFootBlockerPolicy.TryGetWalkSurfaceYUnder(subjectWorldPosition, out float subjectGroundY))
            subjectGroundY = subjectWorldPosition.y;

        float footprint = subjectEntity != null
            ? WorldPointerFootBlockerPolicy.ResolveFootprintRadiusMeters(subjectEntity)
            : 0.5f;

        if (WorldPointerFootBlockerPolicy.HorizontalDistance(moveHit.point, subjectWorldPosition) > footprint)
            return false;

        return moveHit.point.y - subjectGroundY > WalkSurfaceAboveSubjectMeters;
    }

    /// <summary>
    /// Move ray picks skips the subject's own <c>EntityClick</c> volume (stretch columns / corpses)
    /// so walk geometry behind it still drives underground-vs-move arbitration (#3054).
    /// </summary>
    static bool TryPickMoveSkippingSubjectPickVolume(
        Ray ray,
        float maxDistance,
        LayerMask clickThroughMask,
        Entity subjectEntity,
        out RaycastHit moveHit)
    {
        moveHit = default;
        if (maxDistance <= 0f)
            return false;

        int moveMask = ~clickThroughMask;
        int count = Physics.RaycastNonAlloc(
            ray,
            RayHits,
            maxDistance,
            moveMask,
            QueryTriggerInteraction.Ignore);
        if (count <= 0)
            return false;

        int entityClickLayer = LayerMask.NameToLayer("EntityClick");
        float best = float.PositiveInfinity;
        int bestIndex = -1;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = RayHits[i];
            Collider col = candidate.collider;
            if (col == null || EntityPick.IsLobbyPresentation(col))
                continue;

            if (subjectEntity != null
                && entityClickLayer >= 0
                && col.gameObject.layer == entityClickLayer
                && col.GetComponentInParent<Entity>() == subjectEntity)
                continue;

            if (candidate.distance >= best)
                continue;
            best = candidate.distance;
            bestIndex = i;
        }

        if (bestIndex < 0)
            return false;

        moveHit = RayHits[bestIndex];
        return true;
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
        bool allowDeadEntityPick,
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
            if (found.GetDead() && !allowDeadEntityPick)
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