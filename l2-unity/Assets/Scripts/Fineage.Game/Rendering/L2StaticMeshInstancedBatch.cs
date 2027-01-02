using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
/// <summary>
/// Draws compatible StaticMeshActors on one tile via <see cref="Graphics.DrawMeshInstanced"/> (#1692).
/// Only non-sway, non-unlit actors without per-actor L2 LOD metadata are batched.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2StaticMeshInstancedBatch : MonoBehaviour
{
    const int ChunkSize = 1023;

    readonly struct GroupKey
    {
        public readonly int MeshId;
        public readonly int MaterialId;
        public readonly ShadowCastingMode Shadows;
        public readonly bool ReceiveShadows;

        public GroupKey(int meshId, int materialId, ShadowCastingMode shadows, bool receiveShadows)
        {
            MeshId = meshId;
            MaterialId = materialId;
            Shadows = shadows;
            ReceiveShadows = receiveShadows;
        }
    }

    sealed class Group
    {
        public Mesh Mesh;
        public Material Material;
        public ShadowCastingMode Shadows;
        public bool ReceiveShadows;
        public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>(64);
        public readonly List<MeshRenderer> SourceRenderers = new List<MeshRenderer>(64);
    }

    readonly Dictionary<GroupKey, Group> _groups = new Dictionary<GroupKey, Group>();
    readonly Matrix4x4[] _chunk = new Matrix4x4[ChunkSize];
    L2StaticMeshClipDistances.DrawBands _bands;
    bool _loggedEmpty;

    public static L2StaticMeshInstancedBatch EnsureOn(GameObject staticMeshesRoot)
    {
        L2StaticMeshInstancedBatch batch = staticMeshesRoot.GetComponent<L2StaticMeshInstancedBatch>();
        if (batch == null)
            batch = staticMeshesRoot.AddComponent<L2StaticMeshInstancedBatch>();
        return batch;
    }

    public HashSet<Transform> RebuildFromTileRoot(Transform root)
    {
        _groups.Clear();
        _bands = L2StaticMeshClipDistances.Current;
        var stage = new Dictionary<GroupKey, List<(Transform actor, MeshRenderer renderer)>>();

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (!child.TryGetComponent(out L2InterludeStaticMeshActorRender flags))
                continue;
            if (flags.hasL2LodViewDuration || flags.bIgnoredRange)
                continue;

            MeshRenderer renderer = child.GetComponentInChildren<MeshRenderer>();
            if (!L2StaticMeshGpuInstancingPolicy.CanShareGpuInstancing(renderer, flags))
                continue;

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            Mesh mesh = filter.sharedMesh;
            Material mat = renderer.sharedMaterial;
            var key = new GroupKey(mesh.GetInstanceID(), mat.GetInstanceID(), renderer.shadowCastingMode, renderer.receiveShadows);
            if (!stage.TryGetValue(key, out List<(Transform, MeshRenderer)> list))
                stage[key] = list = new List<(Transform, MeshRenderer)>();
            list.Add((child, renderer));
        }

        var batchedActors = new HashSet<Transform>();
        foreach (KeyValuePair<GroupKey, List<(Transform actor, MeshRenderer renderer)>> pair in stage)
        {
            if (pair.Value.Count < 2)
                continue;

            Group group = new Group
            {
                Mesh = pair.Value[0].renderer.GetComponent<MeshFilter>().sharedMesh,
                Material = pair.Value[0].renderer.sharedMaterial,
                Shadows = pair.Value[0].renderer.shadowCastingMode,
                ReceiveShadows = pair.Value[0].renderer.receiveShadows,
            };
            _groups[pair.Key] = group;

            for (int i = 0; i < pair.Value.Count; i++)
            {
                Transform actor = pair.Value[i].actor;
                MeshRenderer renderer = pair.Value[i].renderer;
                group.Matrices.Add(actor.localToWorldMatrix);
                group.SourceRenderers.Add(renderer);
                renderer.forceRenderingOff = true;
                batchedActors.Add(actor);
            }
        }

        if (_groups.Count == 0 && !_loggedEmpty)
            _loggedEmpty = true;
        return batchedActors;
    }

    void LateUpdate()
    {
        if (_groups.Count == 0)
            return;

        if (!VisibilityDistanceOrigin.TryGetDrawDistanceOrigin(out Vector3 origin))
            return;

        float modelScale = InterludeVisibilityOptions.TierDistanceScaleForModelDetail();
        _bands = L2StaticMeshClipDistances.Current;
        float terrainClipScale = InterludeWorldViewDistance.Current.TerrainClipScale;

        foreach (Group group in _groups.Values)
        {
            if (group.Matrices.Count < 2)
                continue;

            int write = 0;
            for (int i = 0; i < group.Matrices.Count; i++)
            {
                Vector3 pos = group.Matrices[i].GetColumn(3);
                float distance = Vector3.Distance(origin, pos) / Mathf.Max(modelScale, 1e-6f);
                MeshRenderer sourceRenderer = group.SourceRenderers[i];
                var flags = sourceRenderer.GetComponentInParent<L2InterludeStaticMeshActorRender>();
                L2StaticMeshLodRangeData.TryGet(
                    L2StaticMeshActorRef.GetMeshRef(sourceRenderer.gameObject),
                    out L2StaticMeshLodRangeData.MeshLod meshLod);
                if (flags != null
                    && L2StaticMeshLodDistancePolicy.ShouldCull(distance, flags, _bands, terrainClipScale, meshLod))
                    continue;

                _chunk[write++] = group.Matrices[i];
                if (write == ChunkSize)
                {
                    Flush(group, write);
                    write = 0;
                }
            }

            if (write > 0)
                Flush(group, write);
        }
    }

    void Flush(Group group, int count)
    {
        group.Material.enableInstancing = true;
        Graphics.DrawMeshInstanced(
            group.Mesh,
            0,
            group.Material,
            _chunk,
            count,
            null,
            group.Shadows,
            group.ReceiveShadows,
            gameObject.layer);
    }

    void OnDestroy()
    {
        foreach (Group group in _groups.Values)
        {
            for (int i = 0; i < group.SourceRenderers.Count; i++)
            {
                MeshRenderer r = group.SourceRenderers[i];
                if (r != null)
                    r.forceRenderingOff = false;
            }
        }
    }
}