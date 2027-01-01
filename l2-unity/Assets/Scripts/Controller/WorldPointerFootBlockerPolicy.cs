using UnityEngine;

/// <summary>
/// When a walk-surface collider is hit along the mouse ray before <see cref="EntityClick"/>,
/// decide if it is the NPC's own ground under the feet (ignore for occlusion) or real LOS
/// blockage (#3184). Does not remove terrain/static layers from the blocker mask.
/// </summary>
public static class WorldPointerFootBlockerPolicy
{
    /// <summary>Minimum <c>hit.normal.y</c> for a hit to count as upward-facing walk geometry.</summary>
    public const float MinUpwardWalkNormalY = 0.5f;

    public static bool IsIgnorableFootAdjacentWalkBlocker(RaycastHit blockerHit, Entity entity)
    {
        if (entity == null || blockerHit.collider == null)
            return false;
        if (blockerHit.normal.y < MinUpwardWalkNormalY)
            return false;

        Vector3 foot = entity.transform.position;
        float footprint = ResolveFootprintRadiusMeters(entity);
        Vector3 planar = blockerHit.point - foot;
        planar.y = 0f;
        if (planar.sqrMagnitude > footprint * footprint)
            return false;

        if (Mathf.Abs(blockerHit.point.y - foot.y) > WorldPointerPick.BlockerClearanceMeters)
            return false;

        return true;
    }

    public static bool IsIgnorableFootAdjacentWalkBlocker(RaycastHit blockerHit, Vector3 subjectWorldPosition, float footprintRadiusMeters)
    {
        if (blockerHit.collider == null)
            return false;
        if (blockerHit.normal.y < MinUpwardWalkNormalY)
            return false;

        float footprint = Mathf.Max(0.05f, footprintRadiusMeters);
        Vector3 planar = blockerHit.point - subjectWorldPosition;
        planar.y = 0f;
        if (planar.sqrMagnitude > footprint * footprint)
            return false;

        if (Mathf.Abs(blockerHit.point.y - subjectWorldPosition.y) > WorldPointerPick.BlockerClearanceMeters)
            return false;

        return true;
    }

    public static float ResolveFootprintRadiusMeters(Entity entity)
    {
        if (entity is MonsterEntity monster
            && monster.NpcData != null
            && monster.NpcData.Npcgrp != null
            && monster.NpcData.Npcgrp.CollisionRadius > 0f)
            return monster.NpcData.Npcgrp.CollisionRadius;

        if (entity is NpcEntity npc
            && npc.NpcData != null
            && npc.NpcData.Npcgrp != null
            && npc.NpcData.Npcgrp.CollisionRadius > 0f)
            return npc.NpcData.Npcgrp.CollisionRadius;

        Bounds pick = TryGetPickWorldBounds(entity);
        if (pick.size.sqrMagnitude > 0f)
            return Mathf.Max(pick.extents.x, pick.extents.z);

        return 0.4f;
    }

    public static bool TryGetWalkSurfaceYUnder(Vector3 worldPosition, out float groundY)
    {
        groundY = worldPosition.y;
        if (!WorldPointerBlockerMask.TryGetMask(out LayerMask mask))
            return false;

        var origin = worldPosition + Vector3.up * 3f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 8f, mask, QueryTriggerInteraction.Ignore))
            return false;

        if (hit.normal.y < MinUpwardWalkNormalY)
            return false;

        // Ignore walk sheets far above/below the feet (e.g. surface terrain over a catacomb mob).
        float maxOffset = WorldPointerPick.WalkSurfaceAboveSubjectMeters + WorldPointerPick.BlockerClearanceMeters;
        if (Mathf.Abs(hit.point.y - worldPosition.y) > maxOffset)
            return false;

        groundY = hit.point.y;
        return true;
    }

    static Bounds TryGetPickWorldBounds(Entity entity)
    {
        if (entity == null)
            return default;

        Transform root = entity.transform;
        while (root != null)
        {
            Transform area = root.Find(EntitySpawnShared.ClickAreaName);
            if (area != null)
            {
                var box = area.GetComponent<BoxCollider>();
                if (box != null && box.enabled)
                    return box.bounds;
            }

            root = root.parent;
        }

        return default;
    }

    public static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}