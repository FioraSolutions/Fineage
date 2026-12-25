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
                if (swaying[i].Target != null && L2MovableStaticMeshSway.CanSway(swaying[i].Record))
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
            Vector3 rotUu = L2MovableStaticMeshSway.EvaluateRotationPitchYawRollUu(
                rec,
                now,
                entry.PhaseOffsetSeconds);

            L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
                rec.LocationUu,
                rotUu,
                rec.PrePivotUu,
                rec.DrawScale,
                rec.DrawScale3D,
                rec.HasDrawScale3D,
                entry.MeshLocalYawFixDegrees,
                entry.PrefabLocalRotation,
                entry.PrefabLocalScale,
                rec.ActorName);

            entry.Target.SetLocalPositionAndRotation(pose.position, pose.rotation);
        }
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
