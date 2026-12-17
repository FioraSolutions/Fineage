using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One swaying StaticMeshActor (mesh with <c>bSwayObject</c>). Holds the per-instance FWind::Sway
/// state (S0/S1/S2) and the placed pose; <see cref="L2StaticMeshSwaySystem"/> steps it each frame
/// by elapsed seconds and turns the whole transform around the actor Location, so bark and leaves move
/// as one. Added at tile load by <see cref="L2StaticMeshSwaySystem.BindTile"/>, never by hand.
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public sealed class L2StaticMeshSway : MonoBehaviour
{
    internal static readonly List<L2StaticMeshSway> Active = new List<L2StaticMeshSway>();

    /// <summary>Drawn sway instances registered with <see cref="L2StaticMeshSwaySystem"/>.</summary>
    public static int ActiveCount => Active.Count;

    [SerializeField] string mesh;
    [SerializeField] float frequency;
    [SerializeField] float maxSwayAngle;
    [SerializeField] Vector3Int origRotation;

    L2StaticMeshSwayStep.State _state;
    Quaternion _baseLocalRotation;
    Vector3 _baseLocalPosition;
    Vector3 _pivotLocal;
    Quaternion _invOrig;
    Renderer _renderer;
    int _index = -1;

    public string Mesh => mesh;
    public float Frequency => frequency;
    public float MaxSwayAngle => maxSwayAngle;
    public Vector3Int OrigRotation => origRotation;
    public L2StaticMeshSwayStep.State State => _state;

    public void Init(string meshId, float freq, float maxAngle, Vector3Int orig, Vector3 pivotLocal)
    {
        mesh = meshId;
        frequency = freq;
        maxSwayAngle = maxAngle;
        origRotation = orig;
        _pivotLocal = pivotLocal;
        _baseLocalRotation = transform.localRotation;
        _baseLocalPosition = transform.localPosition;
        _invOrig = Quaternion.Inverse(L2StaticMeshSwayStep.ToUnity(orig));
        _renderer = GetComponent<Renderer>();
        _state = default;
        if (isActiveAndEnabled)
            Register();
    }

    void OnEnable()
    {
        if (frequency > 0f)
            Register();
    }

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
        L2StaticMeshSway moved = Active[last];
        Active[_index] = moved;
        moved._index = _index;
        Active.RemoveAt(last);
        _index = -1;
    }

    /// <summary>Drops a destroyed entry (edit-mode teardown skips OnDisable) without breaking indices.</summary>
    internal static void PruneAt(int i)
    {
        int last = Active.Count - 1;
        L2StaticMeshSway moved = Active[last];
        Active[i] = moved;
        if (moved != null)
            moved._index = i;
        Active.RemoveAt(last);
    }

    /// <summary>The original only sways an actor when it is drawn.</summary>
    internal bool IsDrawn => _renderer == null || _renderer.isVisible;

    /// <summary>One <c>FWind::Sway</c> step for <paramref name="deltaSeconds"/> and apply the rotator.</summary>
    public void Advance(float deltaSeconds, Vector3Int windRotation, System.Func<float> rand)
    {
        Vector3Int rot = L2StaticMeshSwayStep.Step(origRotation, windRotation, ref _state, frequency, maxSwayAngle,
            deltaSeconds, rand);

        Quaternion delta = L2StaticMeshSwayStep.ToUnity(rot) * _invOrig;
        transform.localRotation = delta * _baseLocalRotation;
        transform.localPosition = _pivotLocal + delta * (_baseLocalPosition - _pivotLocal);
    }
}
