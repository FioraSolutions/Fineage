using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The single StaticMesh sway path: binds every swaying actor of a loaded tile to its
/// <see cref="L2StaticMeshSway"/> and steps all of them on one fixed 60 Hz clock
/// (<see cref="L2StaticMeshSwayStep.CallsPerSecond"/>), independent of the frame rate.
/// </summary>
public static class L2StaticMeshSwaySystem
{
    /// <summary>Match tolerance between the data Location and the baked child position (Unity units).</summary>
    public const float PositionTolerance = 0.05f;

    /// <summary>Upper bound of catch-up calls in one frame after a hitch; the remainder is dropped.</summary>
    const int MaxCallsPerFrame = 8;

    static readonly System.Random Rng = new System.Random();
    static readonly Func<float> Rand = () => (float)Rng.NextDouble();
    static float _accumulator;
    static L2StaticMeshSwayDriver _driver;

    /// <summary>
    /// Attach sway to the StaticMeshActors of <paramref name="tile"/> under
    /// <paramref name="staticMeshesRoot"/> (the instantiated StaticMeshes.prefab).
    /// Returns the number of bound actors.
    /// </summary>
    public static int BindTile(string tile, GameObject staticMeshesRoot)
    {
        if (staticMeshesRoot == null)
            return 0;
        IReadOnlyList<L2StaticMeshSwayData.Actor> actors = L2StaticMeshSwayData.ForTile(tile);
        if (actors.Count == 0)
            return 0;

        var byMesh = new Dictionary<string, List<Transform>>(StringComparer.OrdinalIgnoreCase);
        Transform root = staticMeshesRoot.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            string meshKey = L2StaticMeshActorRef.GetMeshRef(child.gameObject);
            if (!byMesh.TryGetValue(meshKey, out List<Transform> list))
                byMesh[meshKey] = list = new List<Transform>();
            list.Add(child);
        }

        var used = new HashSet<Transform>();
        var unplaced = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var packages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int bound = 0;
        for (int i = 0; i < actors.Count; i++)
        {
            L2StaticMeshSwayData.Actor a = actors[i];
            if (a.Status == L2StaticMeshSwayData.StatusMissingMesh)
            {
                Debug.LogError("[StaticMeshSway] tile " + tile + " actor " + a.Name + ": mesh " + a.Mesh
                    + " has no row in package " + a.Package + " (" + L2StaticMeshSwayData.MeshTableRelative + ")");
                continue;
            }

            Vector3 expected = VectorUtils.ConvertPosToUnity(a.LocationUu);
            Transform best = null;
            float bestDistance = PositionTolerance;
            if (byMesh.TryGetValue(a.Mesh, out List<Transform> candidates))
            {
                for (int c = 0; c < candidates.Count; c++)
                {
                    Transform t = candidates[c];
                    if (used.Contains(t))
                        continue;
                    float d = Vector3.Distance(t.localPosition, expected);
                    if (d <= bestDistance)
                    {
                        best = t;
                        bestDistance = d;
                    }
                }
            }

            if (best == null)
            {
                unplaced.TryGetValue(a.Mesh, out int n);
                unplaced[a.Mesh] = n + 1;
                packages[a.Mesh] = a.Package;
                continue;
            }

            used.Add(best);
            L2StaticMeshSway sway = best.GetComponent<L2StaticMeshSway>();
            if (sway == null)
                sway = best.gameObject.AddComponent<L2StaticMeshSway>();
            sway.Init(a.Mesh, a.Frequency, a.MaxSwayAngle, a.Rotation, expected);
            bound++;
        }

        foreach (KeyValuePair<string, int> pair in unplaced)
        {
            Debug.LogError("[StaticMeshSway] tile " + tile + ": " + pair.Value + " swaying actor(s) of mesh "
                + pair.Key + " (package " + packages[pair.Key] + ") are not in StaticMeshes.prefab at their Location");
        }

        if (bound > 0 && Application.isPlaying)
            EnsureDriver();
        return bound;
    }

    /// <summary>Advance every drawn swaying actor by the fixed-rate calls owed for <paramref name="deltaTime"/>.</summary>
    public static void Tick(float deltaTime)
    {
        _accumulator += Mathf.Max(0f, deltaTime) * L2StaticMeshSwayStep.CallsPerSecond;
        int calls = (int)_accumulator;
        if (calls <= 0)
            return;
        _accumulator -= calls;
        if (calls > MaxCallsPerFrame)
            calls = MaxCallsPerFrame;

        if (!TryWindRotation(out Vector3Int wind))
            return;

        List<L2StaticMeshSway> active = L2StaticMeshSway.Active;
        for (int i = 0; i < active.Count; i++)
        {
            L2StaticMeshSway s = active[i];
            if (s == null)
            {
                L2StaticMeshSway.PruneAt(i--);
                continue;
            }
            if (s.IsDrawn)
                s.Advance(calls, wind, Rand);
        }
    }

    static bool _windResolved;
    static bool _hasWind;
    static Vector3Int _windRotation;

    static bool TryWindRotation(out Vector3Int rotation)
    {
        if (!_windResolved)
        {
            _windResolved = true;
            _hasWind = L2StaticMeshSwayData.TryGetWindDirection(out Vector3 dir);
            if (_hasWind)
                _windRotation = L2StaticMeshSwayStep.DirectionRotation(dir);
        }
        rotation = _windRotation;
        return _hasWind;
    }

    static void EnsureDriver()
    {
        if (_driver != null)
            return;
        var host = new GameObject("L2StaticMeshSway");
        UnityEngine.Object.DontDestroyOnLoad(host);
        _driver = host.AddComponent<L2StaticMeshSwayDriver>();
    }
}
