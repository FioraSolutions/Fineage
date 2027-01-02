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

    public static void NotifyStored(int kind, int crestId)
    {
        CrestStored?.Invoke(kind, crestId);
    }

    static long Key(int kind, int crestId) => ((long)kind << 32) | (uint)crestId;

    public static void StoreTexture(int kind, int crestId, byte[] wireData)
    {
        long key = Key(kind, crestId);
        if (_textures.TryGetValue(key, out Texture2D old))
        {
            if (old != null)
                UnityEngine.Object.Destroy(old);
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
        NotifyStored(kind, crestId);
    }

    public static Texture2D GetTexture(int kind, int crestId)
    {
        if (crestId == 0)
            return null;
        long key = Key(kind, crestId);
        if (_textures.TryGetValue(key, out Texture2D tex))
            return tex;

        if (_pendingRequest.Add(key))
            OnCrestMissing?.Invoke(kind, crestId);
        return null;
    }

    public static void EnsureRequested(int clanCrestId, int allyCrestId)
    {
        if (clanCrestId > 0)
            _ = GetTexture(L2InterludeCrestKind.Pledge, clanCrestId);
        if (allyCrestId > 0)
            _ = GetTexture(L2InterludeCrestKind.Ally, allyCrestId);
    }

#if UNITY_EDITOR
    public static void ClearForTests()
    {
        foreach (KeyValuePair<long, Texture2D> kv in _textures)
        {
            if (kv.Value != null)
                UnityEngine.Object.DestroyImmediate(kv.Value);
        }

        _textures.Clear();
        _pendingRequest.Clear();
        OnCrestMissing = null;
        CrestStored = null;
    }
#endif
}