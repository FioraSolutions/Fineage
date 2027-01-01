using UnityEngine;

public sealed partial class ItemDropPicker
{
    bool TryGetGroundPoint(Ray ray, float distance, out Vector3 point)
    {
        point = default;
        int mask = GroundPickMask();
        if (mask == 0)
            return false;
        if (!Physics.Raycast(ray, out RaycastHit hit, distance, mask, QueryTriggerInteraction.Ignore))
            return false;
        point = hit.point;
        return true;
    }

    int GroundPickMask()
    {
        if (_groundPickMask >= 0)
            return _groundPickMask;

        LayerMask ground = L2InterludePhysicsLayers.TryGetGroundContactMask();
        _groundPickMask = ground.value;
        return _groundPickMask;
    }
}
