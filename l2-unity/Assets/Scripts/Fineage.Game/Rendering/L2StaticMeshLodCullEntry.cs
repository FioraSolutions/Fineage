using UnityEngine;

/// <summary>
/// Registers one baked StaticMeshActor for distance culling driven by <see cref="L2StaticMeshLodDistancePolicy"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2StaticMeshLodCullEntry : MonoBehaviour
{
    L2InterludeStaticMeshActorRender _flags;
    MeshRenderer[] _renderers;
    bool _distanceCulled;

    public L2InterludeStaticMeshActorRender Flags => _flags;

    public void Bind(L2InterludeStaticMeshActorRender flags)
    {
        _flags = flags;
        _renderers = GetComponentsInChildren<MeshRenderer>(true);
        _distanceCulled = false;
        L2StaticMeshLodCullSystem.Register(this);
    }

    void OnDestroy() => L2StaticMeshLodCullSystem.Unregister(this);

    internal void ApplyDistanceCull(bool culled)
    {
        if (_distanceCulled == culled)
            return;
        _distanceCulled = culled;

        if (_renderers == null)
            return;
        for (int i = 0; i < _renderers.Length; i++)
        {
            MeshRenderer r = _renderers[i];
            if (r == null)
                continue;
            r.forceRenderingOff = culled;
        }
    }
}