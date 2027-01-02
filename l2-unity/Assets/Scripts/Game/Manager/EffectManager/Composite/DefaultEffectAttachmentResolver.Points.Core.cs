using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;

public partial class DefaultEffectAttachmentResolver
{
    static readonly HashSet<int> _loggedMissingRetailCylinderNpcIds = new HashSet<int>();
    /// <summary>
    /// bRelativeToCylinder offsets are cylinder units from the pawn Location, which in Unreal is the CENTER of the
    /// collision cylinder. This returns the world vector from the position the part is anchored at (the resolver's
    /// own anchor for <paramref name="attachment"/>) to that cylinder center, so every cylinder offset starts from
    /// the same origin whatever the attachment: Center anchors sit on the retail cylinder center (delta zero),
    /// Root/Position anchors are the pawn pivot at the feet. Other attachments (bones, sockets, over-head, hit point)
    /// have no defined cylinder origin: false, the caller reports it.
    /// </summary>
    public static bool TryGetCylinderCenterDelta(
        Entity entity, Transform root, EffectAttachmentPoint attachment, out Vector3 worldDelta)
    {
        worldDelta = Vector3.zero;
        if (root == null)
            return false;
        // The cylinder center is the retail one (RetailPawnCylinder: feet + CollisionHeight, CollisionHeight being the
        // half-height). The CharacterController is not used: the local player's controller is only CollisionHeight tall.
        if (!RetailPawnCylinder.TryGet(entity, root, out _, out float retailHalfHeight, out _))
            return false;

        Vector3 anchor;
        switch (attachment)
        {
            case EffectAttachmentPoint.CasterCenter:
            case EffectAttachmentPoint.TargetCenter:
                if (!ResolveTargetCenter(entity, root, out _, out anchor))
                    return false;
                break;
            case EffectAttachmentPoint.CasterTrail:
            case EffectAttachmentPoint.TargetTrail:
                if (TryResolveTrailAnchor(entity, root, out _, out anchor))
                    break;
                if (!ResolveTargetCenter(entity, root, out _, out anchor))
                    return false;
                break;
            case EffectAttachmentPoint.CasterRoot:
            case EffectAttachmentPoint.TargetRoot:
            case EffectAttachmentPoint.CasterPosition:
            case EffectAttachmentPoint.TargetPosition:
                anchor = root.position;
                break;
            case EffectAttachmentPoint.WorldHitPoint:
                // Impact offsets relative to the cylinder are still measured from the pawn Location (cylinder center);
                // The resolver anchors WorldHitPoint on the target's retail cylinder center (same point the projectile
                // aims at), so the delta from that anchor to the cylinder center is zero.
                anchor = RetailPawnCylinder.CenterWorld(root, retailHalfHeight);

                break;
            default:
                return false;
        }

        Vector3 cylinderCenter = RetailPawnCylinder.CenterWorld(root, retailHalfHeight);
        worldDelta = cylinderCenter - anchor;
        return true;
    }

    private static bool ResolveTargetCenter(Entity entity, Transform fallbackRoot, out Transform resolvedTransform, out Vector3 worldPosition)
    {
        resolvedTransform = null;
        worldPosition = Vector3.zero;

        if (fallbackRoot == null)
            return false;

        resolvedTransform = fallbackRoot;

        if (RetailPawnCylinder.TryGet(entity, fallbackRoot, out _, out float retailHalfHeight, out _))
        {
            worldPosition = RetailPawnCylinder.CenterWorld(fallbackRoot, retailHalfHeight);
            return true;
        }

        // No retail collision data: anchor at the pawn root (feet). Skill relative-to-cylinder parts log and skip
        // when TryGet fails; non-cylinder spawns may still use this anchor.
        worldPosition = fallbackRoot.position;
        LogMissingRetailCylinderOnce(entity);
        return true;
    }

    static void LogMissingRetailCylinderOnce(Entity entity)
    {
        if (entity?.Identity == null)
            return;

        EntityType type = entity.Identity.EntityType;
        if (type != EntityType.Monster && type != EntityType.NPC)
            return;

        int npcId = entity.Identity.NpcId;
        if (npcId <= 0)
            npcId = entity.Identity.Id;

        if (!_loggedMissingRetailCylinderNpcIds.Add(npcId))
            return;

        Debug.LogWarning(
            "[EffectAttachment] RetailPawnCylinder missing for npcId=" + npcId
            + " objectId=" + entity.Identity.Id
            + " name='" + entity.Identity.Name
            + "': CasterCenter/TargetCenter anchor falls back to feet (once per npcId).");
    }

    private bool ResolveTargetOverHead(Entity entity, Transform fallbackRoot, out Transform resolvedTransform, out Vector3 worldPosition)
    {
        resolvedTransform = null;
        worldPosition = Vector3.zero;

        if (fallbackRoot == null)
        {
            return false;
        }

        resolvedTransform = fallbackRoot;

        worldPosition = L2OverheadAnchor.GetWorldPos(entity, fallbackRoot);
        return true;
    }
}
