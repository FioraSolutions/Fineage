using UnityEngine;

/// <summary>Frame hook for <see cref="L2StaticMeshLodCullSystem"/>.</summary>
[DisallowMultipleComponent]
public sealed class L2StaticMeshLodCullDriver : MonoBehaviour
{
    void LateUpdate() => L2StaticMeshLodCullSystem.Tick();
}