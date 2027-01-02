using System;
using UnityEngine;

/// <summary>
/// Applies <see cref="InterludeWorldViewDistance.Current"/> to camera, fog refresh, terrain LOD, and streaming registry.
/// </summary>
public static class InterludeWorldViewDistanceRuntime
{
    static Derived _lastPublished;
    static float _lastCameraFarClip;

    struct Derived
    {
        public float TerrainDrawMeters;
        public float CameraFarClipMeters;
        public float TilePreloadUu;
        public float BasemapMeters;
        public float DetailMeters;
        public float FogScale;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnDomainReload()
    {
        _lastPublished = default;
        _lastCameraFarClip = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Subscribe()
    {
        GameSettings.VideoChanged -= ApplyFromOptions;
        GameSettings.VideoChanged += ApplyFromOptions;
        ApplyFromOptions();
    }

    public static void ApplyFromOptions()
    {
        InterludeWorldViewDistance.Derived derived = InterludeWorldViewDistance.Current;
        PublishDerived(derived);

        ApplyTerrainQualityDistances(derived);
        ApplyGameplayCameraFarClip(derived.CameraFarClipMeters);
        RequestWorldFogRefresh();
    }

    public static void PublishDerived(InterludeWorldViewDistance.Derived derived)
    {
        VisibilityTerrainRegistry.Publish(derived);

        var snapshot = new Derived
        {
            TerrainDrawMeters = derived.TerrainDrawMeters,
            CameraFarClipMeters = derived.CameraFarClipMeters,
            TilePreloadUu = derived.TilePreloadDistanceUu,
            BasemapMeters = derived.TerrainBasemapDistanceMeters,
            DetailMeters = derived.TerrainDetailObjectDistanceMeters,
            FogScale = derived.FogDistanceScale,
        };
        _lastPublished = snapshot;
    }

    public static bool TryGetLastPublished(out float terrainDrawMeters, out float cameraFarClipMeters)
    {
        terrainDrawMeters = _lastPublished.TerrainDrawMeters;
        cameraFarClipMeters = _lastPublished.CameraFarClipMeters;
        return _lastPublished.TerrainDrawMeters > 0f;
    }

    static void ApplyTerrainQualityDistances(InterludeWorldViewDistance.Derived derived)
    {
        QualitySettings.terrainBasemapDistance = derived.TerrainBasemapDistanceMeters;
        QualitySettings.terrainDetailDistance = derived.TerrainDetailObjectDistanceMeters;

        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain terrain = terrains[i];
            if (terrain == null)
                continue;
            terrain.basemapDistance = derived.TerrainBasemapDistanceMeters;
            terrain.detailObjectDistance = derived.TerrainDetailObjectDistanceMeters;
        }
    }

    static void ApplyGameplayCameraFarClip(float farClipMeters)
    {
        if (Mathf.Abs(farClipMeters - _lastCameraFarClip) < 0.5f)
            return;
        _lastCameraFarClip = farClipMeters;

        Camera cam = ResolveGameplayCamera();
        if (cam == null)
            return;
        cam.farClipPlane = farClipMeters;
    }

    static Camera ResolveGameplayCamera()
    {
        CameraController controller = CameraPacketServices.Controller;
        if (controller != null)
        {
            Camera cam = controller.GetComponent<Camera>();
            if (cam == null)
                cam = controller.GetComponentInChildren<Camera>();
            if (cam != null)
                return cam;
        }

        if (Camera.main != null)
            return Camera.main;
        return null;
    }

    static void RequestWorldFogRefresh()
    {
        if (ClientPresentationLighting.ActivePhase != ClientPresentationLighting.Phase.World)
            return;

        DayNightCycle[] cycles = UnityEngine.Object.FindObjectsByType<DayNightCycle>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cycles.Length; i++)
        {
            DayNightCycle cycle = cycles[i];
            if (cycle == null)
                continue;
            try
            {
                cycle.InvalidateLightingCache();
                cycle.ApplyLightingImmediate();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}