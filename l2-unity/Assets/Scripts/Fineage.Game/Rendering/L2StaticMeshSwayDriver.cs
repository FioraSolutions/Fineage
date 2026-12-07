using UnityEngine;

/// <summary>Frame hook of <see cref="L2StaticMeshSwaySystem"/>; created on the first bound tile.</summary>
[DisallowMultipleComponent]
public sealed class L2StaticMeshSwayDriver : MonoBehaviour
{
    void Update() => L2StaticMeshSwaySystem.Tick(Time.deltaTime);
}
