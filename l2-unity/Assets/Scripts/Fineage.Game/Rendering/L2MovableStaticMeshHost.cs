using System.Collections.Generic;
using UnityEngine;

/// <summary>Owns runtime-spawned <c>MovableStaticMeshActor</c> instances for one tile bind.</summary>
public sealed class L2MovableStaticMeshHost : MonoBehaviour
{
    string _tile;
    readonly List<GameObject> _spawned = new List<GameObject>();

    public IReadOnlyList<GameObject> Spawned => _spawned;

    public void Initialize(string tile, IReadOnlyList<GameObject> spawned)
    {
        _tile = tile;
        _spawned.Clear();
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null)
                _spawned.Add(spawned[i]);
        }
    }

    void OnDestroy()
    {
        L2MovableStaticMeshSystem.UnregisterHost(this);
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Destroy(_spawned[i]);
        }

        _spawned.Clear();
    }
}