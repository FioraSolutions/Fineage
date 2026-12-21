using System.Linq;
using UnityEngine;
using VContainer;

public partial class DefaultEffectAttachmentResolver
{
    /// <summary>
    /// bRelativeToCylinder offsets are cylinder units from the pawn Location, which in Unreal is the CENTER of the
    /// collision cylinder. This returns the world vector from the position the part is anchored at (the resolver's
    /// own anchor for <paramref name="attachment"/>) to that cylinder center, so every cylinder offset starts from
    /// the same origin whatever the attachment: Center anchors resolve to the body center when the capsule sits low,
    /// Root/Position anchors are the pawn pivot at the feet. Other attachments (bones, sockets, over-head, hit point)
    /// have no defined cylinder origin: false, the caller reports it.
    /// </summary>
    public static bool TryGetCylinderCenterDelta(
        Entity entity, Transform root, EffectAttachmentPoint attachment, out Vector3 worldDelta)
    {
        worldDelta = Vector3.zero;
        if (root == null)
            return false;
        CharacterController controller = ResolveCharacterController(entity, root);
        // A pawn without a CharacterController still has its retail collision cylinder (Appearance), which stands on the
        // pawn root: its center is the root plus half the collision height.
        Appearance appearance = entity != null ? entity.Appearance : null;
        bool appearanceCylinder = controller == null && appearance != null && appearance.CollisionHeight > 0f;
        if (controller == null && !appearanceCylinder)
            return false;

        Vector3 anchor;
        switch (attachment)
        {
            case EffectAttachmentPoint.CasterCenter:
            case EffectAttachmentPoint.TargetCenter:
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
                // until a hit point exists, anchor on the target body center like TargetCenter.
                if (!ResolveTargetCenter(entity, root, out _, out anchor))
                {
                    return false;
                }

                break;
            default:
                return false;
        }

        Vector3 cylinderCenter = controller != null
            ? controller.transform.TransformPoint(controller.center)
            : root.TransformPoint(new Vector3(0f, appearance.CollisionHeight * 0.5f, 0f));
        worldDelta = cylinderCenter - anchor;
        return true;
    }

    private static bool ResolveTargetCenter(Entity entity, Transform fallbackRoot, out Transform resolvedTransform, out Vector3 worldPosition)
    {
        resolvedTransform = null;
        worldPosition = Vector3.zero;

        if (fallbackRoot == null)
        {
            return false;
        }

        resolvedTransform = fallbackRoot;

        CharacterController controller = ResolveCharacterController(entity, fallbackRoot);
        bool hasMeshCenter = TryResolveRendererBoundsCenter(entity, fallbackRoot, out Vector3 meshCenter, out Bounds meshBounds);

        // Player capsules are often stubby (h≈0.85, center≈0.5) while the mesh is ~full height.
        // Trusting CC alone puts magician orbs at the hips/feet ("шар снизу").
        if (hasMeshCenter && meshBounds.size.y > 0.01f)
        {
            if (controller != null)
            {
                Vector3 ccWorld = controller.transform.TransformPoint(controller.center);
                float frac = (ccWorld.y - meshBounds.min.y) / meshBounds.size.y;
                if (frac < 0.45f)
                {
                    worldPosition = meshCenter;
                    return true;
                }

                worldPosition = ccWorld;
                return true;
            }

            worldPosition = meshCenter;
            return true;
        }

        if (controller != null)
        {
            worldPosition = controller.transform.TransformPoint(controller.center);
            return true;
        }

        worldPosition = fallbackRoot.position;
        return true;
    }

    private static bool TryResolveRendererBoundsCenter(
        Entity entity,
        Transform fallbackRoot,
        out Vector3 center,
        out Bounds bounds)
    {
        center = Vector3.zero;
        bounds = default;

        Transform searchRoot = entity != null ? entity.transform : fallbackRoot;
        if (searchRoot == null)
        {
            return false;
        }

        Renderer[] renderers = searchRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            return false;
        }

        bool has = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            // Skip pure UI/FX renderers that sit at the root origin.
            if (renderer is ParticleSystemRenderer)
            {
                continue;
            }

            if (!has)
            {
                bounds = renderer.bounds;
                has = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!has || bounds.size.sqrMagnitude <= 0.00001f)
        {
            return false;
        }

        center = bounds.center;
        return true;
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

    private static CharacterController ResolveCharacterController(Entity entity, Transform fallbackRoot)
    {
        CharacterController controller = null;
        if (entity != null)
        {
            controller = entity.GetComponent<CharacterController>();
            if (controller == null)
            {
                controller = entity.GetComponentInChildren<CharacterController>(true);
            }
        }

        if (controller == null && fallbackRoot != null)
        {
            controller = fallbackRoot.GetComponent<CharacterController>();
            if (controller == null)
            {
                controller = fallbackRoot.GetComponentInChildren<CharacterController>(true);
            }
        }

        return controller;
    }
}
