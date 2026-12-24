using UnityEngine;

/// <summary>
/// Per-instance <c>MovableStaticMeshActor</c> rotation offset driven by <see cref="L2MovableStaticMeshSystem"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2MovableStaticMeshSway : MonoBehaviour
{
    internal static readonly System.Collections.Generic.List<L2MovableStaticMeshSway> Active =
        new System.Collections.Generic.List<L2MovableStaticMeshSway>();

    Quaternion _baseRotation;
    L2UeRotatorInt _rate;
    L2UeRotatorInt _max;
    L2RotatorTime _accel;
    double _phaseOffset;
    int _index = -1;

    public void Init(L2MovableStaticMeshRecord record)
    {
        _baseRotation = transform.rotation;
        _rate = record.RotatorRate;
        _max = record.RotatorMax;
        _accel = record.AccelRatio;
        _phaseOffset = record.PhaseOffsetSeconds;
        if (!L2MovableStaticMeshMotion.HasMotion(_rate, _max))
            enabled = false;
    }

    void OnEnable() => Register();

    void OnDisable() => Unregister();

    void OnDestroy() => Unregister();

    void Register()
    {
        if (_index >= 0)
            return;
        _index = Active.Count;
        Active.Add(this);
    }

    void Unregister()
    {
        if (_index < 0)
            return;
        int last = Active.Count - 1;
        L2MovableStaticMeshSway moved = Active[last];
        Active[_index] = moved;
        moved._index = _index;
        Active.RemoveAt(last);
        _index = -1;
    }

    internal static void PruneAt(int i)
    {
        int last = Active.Count - 1;
        L2MovableStaticMeshSway moved = Active[last];
        Active[i] = moved;
        if (moved != null)
            moved._index = i;
        Active.RemoveAt(last);
    }

    internal void Step(double timeSeconds)
    {
        L2UeRotatorInt offset = L2MovableStaticMeshMotion.OffsetAt(
            timeSeconds, _rate, _max, _accel, _phaseOffset);
        Vector3 deltaUnity = VectorUtils.ConvertRotToUnity(new Vector3(offset.Pitch, offset.Yaw, offset.Roll));
        transform.rotation = Quaternion.Euler(deltaUnity) * _baseRotation;
    }
}