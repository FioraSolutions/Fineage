using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Applies UE2 StaticMeshActor display flags to baked tile hierarchies at load time (#1688).
/// </summary>
public static class L2StaticMeshRenderFlagsSystem
{
    public static int BindTile(string tile, GameObject staticMeshesRoot)
    {
        if (staticMeshesRoot == null || string.IsNullOrEmpty(tile))
            return 0;

        IReadOnlyDictionary<string, L2StaticMeshRenderFlagsData.Actor> actors = L2StaticMeshRenderFlagsData.ForTile(tile);
        if (actors.Count == 0)
            return 0;

        Transform root = staticMeshesRoot.transform;
        int bound = 0;
        var missing = new List<string>();
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            string actorName = child.name;
            if (!actors.TryGetValue(actorName, out L2StaticMeshRenderFlagsData.Actor row))
            {
                missing.Add(actorName);
                continue;
            }

            L2InterludeStaticMeshActorRender component = child.GetComponent<L2InterludeStaticMeshActorRender>();
            if (component == null)
                component = child.gameObject.AddComponent<L2InterludeStaticMeshActorRender>();

            component.bUnlit = row.bUnlit;
            component.bShadowCast = row.bShadowCast;
            component.bStaticLighting = row.bStaticLighting;
            component.bIgnoredRange = row.bIgnoredRange;
            component.hasL2LodViewDuration = row.hasL2LodViewDuration;
            component.l2LodViewDuration = row.l2LodViewDuration;
            component.hasL2CurrentLod = row.hasL2CurrentLod;
            component.l2CurrentLod = row.l2CurrentLod;
            component.hasRangeForIgnoredRange = row.hasRangeForIgnoredRange;
            component.rangeForIgnoredRangeUu = row.rangeForIgnoredRangeUu;
            component.hasStaticMeshInstance = row.hasStaticMeshInstance;

            L2StaticMeshRenderFlagsApply.ApplyToHierarchy(child.gameObject, component);
            bound++;
        }

        if (missing.Count > 0)
        {
            Debug.LogError("[StaticMeshRender] tile " + tile + ": " + missing.Count
                + " prefab actor(s) missing from staticmesh-actor-render.tsv (first: " + missing[0] + ")");
        }

        return bound;
    }
}