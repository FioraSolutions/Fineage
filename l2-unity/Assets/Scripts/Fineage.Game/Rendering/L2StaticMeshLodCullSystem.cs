using System.Collections.Generic;
using UnityEngine;
/// <summary>
/// Distance visibility for loaded StaticMeshActors using L2 LOD metadata and l2.ini clip bands (#1692).
/// </summary>
public static class L2StaticMeshLodCullSystem
{
    static readonly List<L2StaticMeshLodCullEntry> Entries = new List<L2StaticMeshLodCullEntry>(2048);
    static L2StaticMeshLodCullDriver _driver;

    public static int BindTile(string tile, GameObject staticMeshesRoot)
    {
        if (staticMeshesRoot == null || string.IsNullOrEmpty(tile))
            return 0;

        Transform root = staticMeshesRoot.transform;
        HashSet<Transform> gpuBatched = L2StaticMeshInstancedBatch.EnsureOn(staticMeshesRoot).RebuildFromTileRoot(root);

        int bound = 0;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (!child.TryGetComponent(out L2InterludeStaticMeshActorRender flags))
                continue;

            MeshRenderer[] renderers = child.GetComponentsInChildren<MeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
                L2StaticMeshGpuInstancingPolicy.AuditAndEnableMaterialInstancing(renderers[r], flags);

            if (gpuBatched.Contains(child))
                continue;

            L2StaticMeshLodCullEntry entry = child.GetComponent<L2StaticMeshLodCullEntry>();
            if (entry == null)
                entry = child.gameObject.AddComponent<L2StaticMeshLodCullEntry>();
            entry.Bind(flags);
            bound++;
        }

        if (bound > 0 || gpuBatched.Count > 0)
        {
            if (Application.isPlaying)
                EnsureDriver();
        }

        return bound;
    }

    internal static void Register(L2StaticMeshLodCullEntry entry)
    {
        if (entry == null || Entries.Contains(entry))
            return;
        Entries.Add(entry);
    }

    internal static void Unregister(L2StaticMeshLodCullEntry entry)
    {
        if (entry == null)
            return;
        Entries.Remove(entry);
    }

    public static void Tick()
    {
        if (Entries.Count == 0)
            return;

        if (!VisibilityDistanceOrigin.TryGetDrawDistanceOrigin(out Vector3 origin))
            return;

        L2StaticMeshClipDistances.DrawBands bands = L2StaticMeshClipDistances.Current;
        float modelScale = InterludeVisibilityOptions.TierDistanceScaleForModelDetail();
        float terrainClipScale = InterludeWorldViewDistance.Current.TerrainClipScale;

        for (int i = 0; i < Entries.Count; i++)
        {
            L2StaticMeshLodCullEntry entry = Entries[i];
            if (entry == null)
                continue;

            L2InterludeStaticMeshActorRender flags = entry.Flags;
            if (flags == null)
            {
                Debug.LogError("[StaticMeshLod] cull entry missing render flags on " + entry.name);
                continue;
            }

            L2StaticMeshLodRangeData.TryGet(L2StaticMeshActorRef.GetMeshRef(entry.gameObject), out L2StaticMeshLodRangeData.MeshLod meshLod);
            float distance = Vector3.Distance(origin, entry.transform.position) / Mathf.Max(modelScale, 1e-6f);
            bool culled = L2StaticMeshLodDistancePolicy.ShouldCull(distance, flags, bands, terrainClipScale, meshLod);
            entry.ApplyDistanceCull(culled);
        }
    }

    static void EnsureDriver()
    {
        if (_driver != null)
            return;
        var host = new GameObject("L2StaticMeshLodCull");
        Object.DontDestroyOnLoad(host);
        _driver = host.AddComponent<L2StaticMeshLodCullDriver>();
    }
}