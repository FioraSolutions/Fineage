using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    internal const string HeadProxyPrefix = "__headproxy_";
    internal const string RebaseProxyPrefix = "__rebase_";
    internal const string ChainProxyPrefix = "__chain_";
    internal const string DestroyedProxyPrefix = "__destroyed_";

    // Every synthetic proxy Transform created by any SkinnedMeshSync, mapped to its owner.
    // Lets lookups skip proxies queued for deferred Destroy and lets a renderer that is
    // re-equipped reuse only live proxies owned by itself.
    static readonly Dictionary<Transform, SkinnedMeshSync> ProxyOwners = new Dictionary<Transform, SkinnedMeshSync>();

    readonly HashSet<Transform> _pendingDestroyProxies = new HashSet<Transform>();

    static bool IsProxyUnavailable(Transform proxy)
    {
        if (proxy == null)
            return true;
        return ProxyOwners.TryGetValue(proxy, out SkinnedMeshSync owner)
            && owner != null
            && owner._pendingDestroyProxies.Contains(proxy);
    }

    static bool IsProxyOwnedByOtherLiveRenderer(Transform proxy, List<Transform> ownedProxies)
    {
        if (!(ownedProxies is OwnedProxyList list))
            return false;
        return ProxyOwners.TryGetValue(proxy, out SkinnedMeshSync owner)
            && owner != null
            && !owner._pendingDestroyProxies.Contains(proxy)
            && !list.Contains(proxy);
    }

    /// <summary>Direct child lookup that never returns a proxy queued for destruction.</summary>
    static Transform FindLiveChild(Transform parent, string childName)
    {
        if (parent == null)
            return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child != null && string.Equals(child.name, childName, StringComparison.Ordinal) && !IsProxyUnavailable(child))
                return child;
        }
        return null;
    }

    /// <summary>Per-renderer proxy list that remembers the <see cref="SkinnedMeshSync"/> that owns it.</summary>
    sealed class OwnedProxyList : List<Transform>
    {
        public readonly SkinnedMeshSync Owner;
        public OwnedProxyList(SkinnedMeshSync owner) : base(4) { Owner = owner; }
    }

    Transform CreateOwnedProxy(Transform parent, string proxyName)
    {
        Transform proxy = new GameObject(proxyName).transform;
        proxy.SetParent(parent, false);
        ProxyOwners[proxy] = this;
        return proxy;
    }

    void RetireProxy(Transform proxy)
    {
        if (proxy == null)
            return;
        // Detach + rename immediately so Transform.Find / child scans in the same frame
        // can never pick up a proxy whose Destroy is deferred to end of frame.
        proxy.SetParent(null, false);
        if (!proxy.name.StartsWith(DestroyedProxyPrefix, StringComparison.Ordinal))
            proxy.name = DestroyedProxyPrefix + proxy.name;
        _pendingDestroyProxies.Add(proxy);
    }

    void FlushPendingDestroyProxies()
    {
        if (_pendingDestroyProxies.Count == 0)
            return;
        foreach (Transform proxy in _pendingDestroyProxies)
        {
            if (proxy == null)
                continue;
            ProxyOwners.Remove(proxy);
            if (Application.isPlaying)
                FineageObjectDestroy.Destroy(proxy.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(proxy.gameObject);
        }
        _pendingDestroyProxies.Clear();
    }

    void OnDestroy()
    {
        foreach (KeyValuePair<int, List<Transform>> kv in _ownedProxies)
        {
            List<Transform> proxies = kv.Value;
            for (int i = 0; i < proxies.Count; i++)
                RetireProxy(proxies[i]);
        }
        _ownedProxies.Clear();
        _trackedRenderers.Clear();
        FlushPendingDestroyProxies();
    }

    static bool IsSyntheticProxyName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        return name.StartsWith(HeadProxyPrefix, StringComparison.Ordinal)
            || name.StartsWith(RebaseProxyPrefix, StringComparison.Ordinal)
            || name.StartsWith(ChainProxyPrefix, StringComparison.Ordinal);
    }

    static bool IsUnderSyntheticProxy(Transform t, Transform animRoot)
    {
        Transform walk = t;
        while (walk != null && walk != animRoot)
        {
            if (IsSyntheticProxyName(walk.name))
                return true;
            walk = walk.parent;
        }
        return false;
    }

    static Dictionary<string, Transform> BuildSkeletonMap(Transform animRoot)
    {
        var map = new Dictionary<string, Transform>(128);
        Transform[] all = animRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || string.IsNullOrEmpty(t.name))
                continue;
            if (IsUnderSyntheticProxy(t, animRoot) || IsProxyUnavailable(t))
                continue;

            // Exact name first; lowercase alias for Interlude FBX case drift (bip01_spine vs Bip01_Spine).
            if (!map.ContainsKey(t.name))
                map[t.name] = t;

            string lower = t.name.ToLowerInvariant();
            if (!map.ContainsKey(lower))
                map[lower] = t;
        }
        return map;
    }
}
