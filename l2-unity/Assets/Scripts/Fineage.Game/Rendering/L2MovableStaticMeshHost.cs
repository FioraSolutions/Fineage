using System.Collections.Generic;
using UnityEngine;

/// <summary>Owns runtime-spawned <c>MovableStaticMeshActor</c> instances for one tile bind and drives UE2 L2Rotator sway.</summary>
public sealed class L2MovableStaticMeshHost : MonoBehaviour
{
    public struct SwayEntry
    {
        public Transform Target;
        public L2MovableStaticMeshRecord Record;
        public Quaternion PrefabLocalRotation;
        public Vector3 PrefabLocalScale;
        public float MeshLocalYawFixDegrees;
        public float PhaseOffsetSeconds;
    }

    string _tile;
    readonly List<GameObject> _spawned = new List<GameObject>();
    readonly List<SwayEntry> _swaying = new List<SwayEntry>();

    public IReadOnlyList<GameObject> Spawned => _spawned;

    public void Initialize(string tile, IReadOnlyList<GameObject> spawned, IReadOnlyList<SwayEntry> swaying = null)
    {
        _tile = tile;
        _spawned.Clear();
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null)
                _spawned.Add(spawned[i]);
        }

        _swaying.Clear();
        if (swaying != null)
        {
            for (int i = 0; i < swaying.Count; i++)
            {
                if (swaying[i].Target != null && swaying[i].Record != null)
                    _swaying.Add(swaying[i]);
            }
        }
    }

    void Update()
    {
        if (_swaying.Count == 0)
            return;

        float now = Time.time;
        for (int i = 0; i < _swaying.Count; i++)
        {
            SwayEntry entry = _swaying[i];
            if (entry.Target == null)
                continue;

            L2MovableStaticMeshRecord rec = entry.Record;
            float t = now + entry.PhaseOffsetSeconds;
            Vector3 baseRot = rec.HasRotation ? rec.RotationUu.ToPitchYawRollUu() : Vector3.zero;
            Vector3 delta = new Vector3(
                EvaluateAxis(rec.RotatorRate.Pitch, rec.RotatorMax.Pitch, rec.AccelRatio.PitchTime, t),
                EvaluateAxis(rec.RotatorRate.Yaw, rec.RotatorMax.Yaw, rec.AccelRatio.YawTime, t),
                EvaluateAxis(rec.RotatorRate.Roll, rec.RotatorMax.Roll, rec.AccelRatio.RollTime, t));

            L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
                rec.LocationUu,
                baseRot + delta,
                rec.PrePivotUu,
                rec.DrawScale,
                rec.DrawScale3D,
                rec.HasDrawScale3D,
                entry.MeshLocalYawFixDegrees,
                entry.PrefabLocalRotation,
                entry.PrefabLocalScale,
                rec.ActorName);

            entry.Target.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    static float EvaluateAxis(int rate, int max, float accelTime, float timeSeconds)
    {
        if (rate == 0 || max == 0)
            return 0f;
        float absMax = Mathf.Abs(max);
        float absRate = Mathf.Abs(rate);
        float scale = accelTime > 0.05f ? accelTime : 1f;
        float halfPeriod = (absMax / absRate) * scale;
        float omega = (Mathf.PI * 0.5f) / halfPeriod;
        return Mathf.Sin(timeSeconds * omega) * max;
    }

    void OnDestroy()
    {
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Destroy(_spawned[i]);
        }

        _spawned.Clear();
        _swaying.Clear();
    }
}
