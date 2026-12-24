using UnityEngine;

/// <summary>Frame hook for <see cref="L2MovableStaticMeshSystem"/>.</summary>
public sealed class L2MovableStaticMeshDriver : MonoBehaviour
{
    void Update() => L2MovableStaticMeshSystem.Tick(Time.timeAsDouble);
}