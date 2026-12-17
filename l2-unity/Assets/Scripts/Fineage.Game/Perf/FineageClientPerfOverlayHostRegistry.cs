using System;

/// <summary>UI Toolkit overlay host (Assembly-CSharp) subscribes here.</summary>
public static class FineageClientPerfOverlayHostRegistry
{
    static Action<FineageClientPerfSnapshot> _refresh;

    public static void Bind(Action<FineageClientPerfSnapshot> refresh) => _refresh = refresh;

    public static void Clear() => _refresh = null;

    public static void NotifyRefresh(in FineageClientPerfSnapshot snapshot)
    {
        if (_refresh != null)
            _refresh(snapshot);
    }
}