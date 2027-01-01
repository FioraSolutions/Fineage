using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// UE2 Emitter paints children in UC <c>Emitters(n)</c> index order. Coplanar transparent
/// layers must not depth-sort against each other (camera-dependent darkening). Per-renderer
/// <see cref="Renderer.sortingOrder"/> inside a <see cref="SortingGroup"/> keeps order local
/// to one effect without mutating shared materials.
/// </summary>
public static class L2FxEmitterIndexDrawOrder
{
    public const int SortingStride = 1;

    public static void Apply(L2Particle particle)
    {
        if (particle == null)
        {
            return;
        }

        EffectPart[] groups = particle.GetParticleGroupsInAuthoringOrder();
        if (groups == null || groups.Length < 2)
        {
            return;
        }

        Transform root = particle.transform;
        SortingGroup group = root.GetComponent<SortingGroup>();
        if (group == null)
        {
            group = root.gameObject.AddComponent<SortingGroup>();
        }

        for (int i = 0; i < groups.Length; i++)
        {
            int order = i * SortingStride;
            ApplySortingOrderToPart(groups[i], order);
        }
    }

    static void ApplySortingOrderToPart(EffectPart part, int sortingOrder)
    {
        if (part == null)
        {
            return;
        }

        Renderer[] renderers = part.GetComponentsInChildren<Renderer>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            Renderer renderer = renderers[r];
            if (renderer == null)
            {
                continue;
            }

            renderer.sortingOrder = sortingOrder;
            renderer.rendererPriority = sortingOrder;
        }
    }
}