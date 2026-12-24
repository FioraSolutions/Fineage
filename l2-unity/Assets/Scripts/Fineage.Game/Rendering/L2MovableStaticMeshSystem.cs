using System.Collections.Generic;
using UnityEngine;

/// <summary>Ticks every active <see cref="L2MovableStaticMeshSway"/> once per frame.</summary>
public static class L2MovableStaticMeshSystem
{
    static readonly List<L2MovableStaticMeshHost> Hosts = new List<L2MovableStaticMeshHost>();
    static L2MovableStaticMeshDriver _driver;

    public static void RegisterHost(L2MovableStaticMeshHost host)
    {
        if (host == null || Hosts.Contains(host))
            return;
        Hosts.Add(host);
        if (Application.isPlaying)
            EnsureDriver();
    }

    public static void UnregisterHost(L2MovableStaticMeshHost host)
    {
        if (host == null)
            return;
        Hosts.Remove(host);
    }

    public static void Tick(double timeSeconds)
    {
        List<L2MovableStaticMeshSway> active = L2MovableStaticMeshSway.Active;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            L2MovableStaticMeshSway sway = active[i];
            if (sway == null)
            {
                L2MovableStaticMeshSway.PruneAt(i);
                continue;
            }

            sway.Step(timeSeconds);
        }
    }

    static void EnsureDriver()
    {
        if (_driver != null)
            return;
        var host = new GameObject("L2MovableStaticMesh");
        Object.DontDestroyOnLoad(host);
        _driver = host.AddComponent<L2MovableStaticMeshDriver>();
    }
}