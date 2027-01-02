using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Caches decoded clan / ally / large crest textures (wire handling in <see cref="CrestPacketServices"/>).</summary>
public static class L2InterludeCrestRegistry
{
    static readonly Dictionary<long, Texture2D> _textures = new Dictionary<long, Texture2D>();
    static readonly HashSet<long> _pendingRequest = new HashSet<long>();

    public static Action<int, int> OnCrestMissing;
    public static event Action<int, int> CrestStored;

    static long Key(int kind, int crestId) => ((long)kind << 32) | (uint)crestId;

    static void DestroyCrestTexture(Texture2D tex)
    {
        if (tex == null)
            return;
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEngine.Object.DestroyImmediate(tex);
        else
#endif
            UnityEngine.Object.Destroy(tex);
    }

    public static void Clear()
    {
        foreach (KeyValuePair<long, Texture2D> kv in _textures)
            DestroyCrestTexture(kv.Value);

        _textures.Clear();
        _pendingRequest.Clear();
    }

    public static void StoreTexture(int kind, int crestId, byte[] wireData)
    {
        long key = Key(kind, crestId);
        _pendingRequest.Remove(key);

        if (_textures.TryGetValue(key, out Texture2D old))
        {
            DestroyCrestTexture(old);
            _textures.Remove(key);
        }

        if (wireData == null || wireData.Length == 0)
            return;

        if (!L2InterludeCrestCodec.TryCreateTextureFromWireBlob(kind, wireData, out Texture2D tex, out string error))
        {
            Debug.LogError("[Crest] CrestId=" + crestId + " kind=" + kind + ": " + error);
            return;
        }

        _textures[key] = tex;
        CrestStored?.Invoke(kind, crestId);
    }

    public static Texture2D GetCachedTexture(int kind, int crestId)
    {
        if (crestId == 0)
            return null;
        long key = Key(kind, crestId);
        return _textures.TryGetValue(key, out Texture2D tex) ? tex : null;
    }

    /// <summary>Queues a server fetch when missing; pending is recorded only after <see cref="CrestPacketServices"/> sends.</summary>
    public static void RequestIfAbsent(int kind, int crestId)
    {
        if (crestId <= 0 || GetCachedTexture(kind, crestId) != null)
            return;
        if (!_pendingRequest.Add(Key(kind, crestId)))
            return;
        OnCrestMissing?.Invoke(kind, crestId);
    }

    /// <summary>Test and diagnostics only — normal flow uses <see cref="RequestIfAbsent"/>.</summary>
    public static bool IsPending(int kind, int crestId) => _pendingRequest.Contains(Key(kind, crestId));

    public static void EnsureRequested(int clanCrestId, int allyCrestId)
    {
        if (clanCrestId > 0)
            RequestIfAbsent(L2InterludeCrestKind.Pledge, clanCrestId);
        if (allyCrestId > 0)
            RequestIfAbsent(L2InterludeCrestKind.Ally, allyCrestId);
    }

}