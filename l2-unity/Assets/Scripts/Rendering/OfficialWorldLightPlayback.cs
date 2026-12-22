using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spawns official Interlude map Point Lights from <see cref="OfficialWorldLightTable"/>
/// around the active player/camera, with distance culling and a per-frame cap so URP
/// additional lights stay fast while restoring original temple/dungeon/town lighting.
/// Also attaches <see cref="L2ActorLocalLight"/> so characters/NPCs receive the same point light.
/// </summary>
public sealed class OfficialWorldLightPlayback : MonoBehaviour
{
    const float PollSeconds = 0.5f;
    const float ActivationDistanceMeters = 85f;
    const float AnchorMoveThresholdSq = 16f; // 4 m
    const int MaxActiveLights = 24;

    readonly Dictionary<string, GameObject> _alive = new Dictionary<string, GameObject>();
    readonly List<OfficialWorldLightTable.Entry> _nearby = new List<OfficialWorldLightTable.Entry>();
    readonly List<(OfficialWorldLightTable.Entry entry, float distSq)> _candidates =
        new List<(OfficialWorldLightTable.Entry, float)>();
    readonly HashSet<string> _wanted = new HashSet<string>();
    readonly List<string> _dead = new List<string>();

    Transform _root;
    float _nextPoll;
    int _lastTileX = int.MinValue;
    int _lastTileY = int.MinValue;
    string _lastScene;
    Vector3 _lastAnchorPos;
    bool _hasAnchorPos;

    void OnEnable()
    {
        OfficialWorldLightTable.Load();
        if (_root == null)
        {
            var go = new GameObject("OfficialWorldLights");
            _root = go.transform;
            _root.SetParent(transform, false);
        }
        _nextPoll = 0f;
        _hasAnchorPos = false;
    }

    void OnDisable()
    {
        DespawnAll();
    }

    void LateUpdate()
    {
        if (!OfficialWorldLightTable.HasLights)
            return;
        if (Time.unscaledTime < _nextPoll)
            return;
        _nextPoll = Time.unscaledTime + PollSeconds;

        Transform anchor = ResolveAnchor();
        if (anchor == null)
            return;

        Vector3 anchorPos = anchor.position;
        Vector3 ue = VectorUtils.ConvertPosUnityToL2j(anchorPos);
        VectorUtils.GetSwMapTile(ue, out int tileX, out int tileY);
        string scene = SceneManager.GetActiveScene().name;

        if (_hasAnchorPos &&
            tileX == _lastTileX &&
            tileY == _lastTileY &&
            scene == _lastScene &&
            (anchorPos - _lastAnchorPos).sqrMagnitude < AnchorMoveThresholdSq)
        {
            return;
        }

        _lastTileX = tileX;
        _lastTileY = tileY;
        _lastScene = scene;
        _lastAnchorPos = anchorPos;
        _hasAnchorPos = true;

        Refresh(tileX, tileY, scene, anchorPos);
    }

    void Refresh(int tileX, int tileY, string scene, Vector3 anchorPos)
    {
        OfficialWorldLightTable.CollectNearby(tileX, tileY, scene, _nearby);
        _candidates.Clear();

        for (int i = 0; i < _nearby.Count; i++)
        {
            OfficialWorldLightTable.Entry entry = _nearby[i];
            float range = entry.UnityRange;
            if (range <= 0.01f || entry.UnityIntensity <= 0.001f)
                continue;
            float maxDist = ActivationDistanceMeters + range;
            float distSq = (entry.UnityPosition - anchorPos).sqrMagnitude;
            if (distSq > maxDist * maxDist)
                continue;
            _candidates.Add((entry, distSq));
        }

        if (_candidates.Count > MaxActiveLights)
        {
            _candidates.Sort((a, b) => a.distSq.CompareTo(b.distSq));
            _candidates.RemoveRange(MaxActiveLights, _candidates.Count - MaxActiveLights);
        }

        _wanted.Clear();
        for (int i = 0; i < _candidates.Count; i++)
        {
            OfficialWorldLightTable.Entry entry = _candidates[i].entry;
            _wanted.Add(entry.Id);
            if (!_alive.ContainsKey(entry.Id))
                Spawn(entry);
        }

        if (_alive.Count == 0)
            return;

        _dead.Clear();
        foreach (var kv in _alive)
        {
            if (!_wanted.Contains(kv.Key))
                _dead.Add(kv.Key);
        }
        for (int i = 0; i < _dead.Count; i++)
        {
            string id = _dead[i];
            if (_alive.TryGetValue(id, out GameObject go))
            {
                if (go != null)
                    Destroy(go);
                _alive.Remove(id);
            }
        }
    }

    void Spawn(OfficialWorldLightTable.Entry entry)
    {
        var go = new GameObject(entry.map + "_" + entry.name);
        go.transform.SetParent(_root, false);
        go.transform.position = entry.UnityPosition;
        ConfigureLight(go, entry);
        _alive[entry.Id] = go;
    }

    public static void ConfigureLight(GameObject go, OfficialWorldLightTable.Entry entry)
    {
        Light light = go.GetComponent<Light>();
        if (light == null)
            light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = entry.UnityColor;
        light.intensity = entry.UnityIntensity;
        light.range = entry.UnityRange;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.Auto;

        L2ActorLocalLight actorLight = go.GetComponent<L2ActorLocalLight>();
        if (actorLight == null)
            actorLight = go.AddComponent<L2ActorLocalLight>();
        actorLight.radius = entry.UnityRange;
        // UE2 static/actor point light peak is 0.5 * LightPlane (L2StaticMeshVertexLight.Paint)
        // with smooth cubic Hermite falloff to 0 at radius in L2ActorPointLight.hlsl.
        actorLight.constantAttenuation = 1f;
        actorLight.linearAttenuation = 0f;
        actorLight.actorColorScale = 0.5f;
    }

    void DespawnAll()
    {
        foreach (var kv in _alive)
        {
            if (kv.Value != null)
                Destroy(kv.Value);
        }
        _alive.Clear();
        _hasAnchorPos = false;
    }

    static Transform ResolveAnchor()
    {
        if (PlayerController.Instance != null)
            return PlayerController.Instance.transform;
        Camera cam = Camera.main;
        if (cam != null)
            return cam.transform;
        return null;
    }
}
