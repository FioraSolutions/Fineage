using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    // Bone bind, relative to this anim root. Captured before the Animator
    // leaves the imported pose.
    Dictionary<Transform, Matrix4x4> _restLocal;

    // P2: Proxy ownership registry keyed by SkinnedMeshRenderer instance ID.
    // Prevents orphaned __headproxy_ / __rebase_ / __chain_ Transforms when gear or hairstyles swap.
    readonly Dictionary<int, SkinnedMeshRenderer> _trackedRenderers = new Dictionary<int, SkinnedMeshRenderer>();
    readonly Dictionary<int, List<Transform>> _ownedProxies = new Dictionary<int, List<Transform>>();

    public bool IsAnimRestPoseCaptured => _restLocal != null && _restLocal.Count > 0;

    void Start()
    {
        SyncMesh();
    }

    /// <summary>
    /// Capture anim-hierarchy rest pose once, before gameplay animation or gear bind remap.
    /// Called from <see cref="CaptureAnimRestPose(UnityEngine.GameObject)"/> at actor spawn.
    /// </summary>
    public void CaptureAnimRestPose()
    {
        if (_restLocal != null && _restLocal.Count > 0)
            throw AnimRestCacheAlreadyCapturedException(transform, "SkinnedMeshSync.Lifecycle.cs");
        CaptureRestLocal();
    }

    /// <summary>Diag / explicit actors: container must include <see cref="SkinnedMeshSync"/>.</summary>
    public static void CaptureAnimRestPose(GameObject actorRoot)
    {
        RequireSkinnedMeshSync(actorRoot).CaptureAnimRestPose();
    }

    /// <summary>
    /// Called once immediately after <c>Instantiate(containerPrefab)</c> (#2351).
    /// Same contract as <see cref="CaptureAnimRestPose(UnityEngine.GameObject)"/> — actor containers must include nested <see cref="SkinnedMeshSync"/>.
    /// </summary>
    public static void CaptureAnimRestOnFreshContainer(GameObject container)
    {
        CaptureAnimRestPose(container);
    }

    static SkinnedMeshSync RequireSkinnedMeshSync(GameObject actorRoot)
    {
        if (actorRoot == null)
            throw new ArgumentNullException(nameof(actorRoot));
        SkinnedMeshSync sync = actorRoot.GetComponentInChildren<SkinnedMeshSync>(true);
        if (sync == null)
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] actor has no SkinnedMeshSync component object="
                + DescribeHierarchyPath(actorRoot.transform));
        }

        return sync;
    }

    void CaptureRestLocal()
    {
        _restLocal = new Dictionary<Transform, Matrix4x4>(128);
        Matrix4x4 toRoot = transform.worldToLocalMatrix;
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform bone = all[i];
            if (bone != null)
                _restLocal[bone] = toRoot * bone.localToWorldMatrix;
        }
    }

    public void SyncMesh()
    {
        if (_restLocal == null || _restLocal.Count == 0)
            throw AnimRestCacheMissingException(transform, "SkinnedMeshSync.Lifecycle.cs");

        Transform gearContainer = transform.parent;
        if (gearContainer == null)
            return;

        // Skeleton = real anim hierarchy transforms (excluding synthetic proxies).
        Dictionary<string, Transform> skeleton = BuildSkeletonMap(transform);
        if (skeleton.Count == 0)
            return;

        var masterBoneSet = new HashSet<Transform>(skeleton.Values);

        if (_rootSkinnedRenderer == null)
            _rootSkinnedRenderer = FindRootBoneHint(transform);

        List<SkinnedMeshRenderer> destinations = CollectGearSkinnedMeshes(gearContainer, transform);
        FlushPendingDestroyProxies();
        PruneOrphanedProxies(destinations);
        _destSkinnedRenderer = destinations.ToArray();

        string raceContext = transform != null ? transform.name : "unknown";
        for (int i = 0; i < destinations.Count; i++)
        {
            SkinnedMeshRenderer smr = destinations[i];
            RemapToSkeleton(
                smr,
                skeleton,
                masterBoneSet,
                _rootSkinnedRenderer,
                transform,
                gearContainer,
                raceContext,
                _restLocal,
                GetOrCreateOwnedProxyList(smr));
        }

        L2ActorMeshPolicy.DisableSkeletonPlaceholders(transform);
        L2ActorMeshPolicy.DisableAlphaOverlays(gearContainer);
        PurgeUnreferencedSynthesizedPartBones(_destSkinnedRenderer);
        PawnCrowdVisualCacheInvalidation.NotifyHierarchyChanged(gearContainer);
    }

    List<Transform> GetOrCreateOwnedProxyList(SkinnedMeshRenderer renderer)
    {
        int id = renderer.GetInstanceID();
        _trackedRenderers[id] = renderer;
        if (!_ownedProxies.TryGetValue(id, out List<Transform> list))
        {
            list = new OwnedProxyList(this);
            _ownedProxies[id] = list;
        }
        return list;
    }

    void PruneOrphanedProxies(List<SkinnedMeshRenderer> activeRenderers)
    {
        if (_ownedProxies.Count == 0)
            return;

        var activeIds = new HashSet<int>();
        for (int i = 0; i < activeRenderers.Count; i++)
        {
            if (activeRenderers[i] != null)
                activeIds.Add(activeRenderers[i].GetInstanceID());
        }

        List<int> staleIds = null;
        foreach (KeyValuePair<int, List<Transform>> kv in _ownedProxies)
        {
            int id = kv.Key;
            bool stillActive = activeIds.Contains(id)
                && _trackedRenderers.TryGetValue(id, out SkinnedMeshRenderer tracked)
                && tracked != null;
            if (!stillActive)
            {
                staleIds ??= new List<int>(4);
                staleIds.Add(id);
            }
        }

        if (staleIds == null)
            return;

        for (int i = 0; i < staleIds.Count; i++)
        {
            int id = staleIds[i];
            if (_ownedProxies.TryGetValue(id, out List<Transform> proxies))
            {
                for (int p = 0; p < proxies.Count; p++)
                {
                    // Children (chain nodes) are retired through the same list; retiring the
                    // root first simply detaches the whole subtree.
                    RetireProxy(proxies[p]);
                }
            }
            _ownedProxies.Remove(id);
            _trackedRenderers.Remove(id);
        }
    }

    static List<SkinnedMeshRenderer> CollectGearSkinnedMeshes(Transform gearContainer, Transform animRoot)
    {
        var dest = new List<SkinnedMeshRenderer>(16);
        for (int i = 0; i < gearContainer.childCount; i++)
        {
            Transform child = gearContainer.GetChild(i);
            if (child == animRoot)
                continue;

            SkinnedMeshRenderer[] renderers = child.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                SkinnedMeshRenderer smr = renderers[r];
                if (smr != null)
                    dest.Add(smr);
            }
        }
        return dest;
    }
}
