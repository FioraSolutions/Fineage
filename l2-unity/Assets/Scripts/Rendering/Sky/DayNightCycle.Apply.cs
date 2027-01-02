using AtmosphericHeightFog;
using System;
using UnityEngine;

public partial class DayNightCycle
{
    public void InvalidateLightingCache()
    {
        _skyReady = false;
        _appliedHours = float.NaN;
        _appliedMap = null;
    }

    /// <summary>Push env/actor globals once after login/castle or map change.</summary>
    public void ApplyLightingImmediate()
    {
        if (!isActiveAndEnabled)
            return;

        if (!EnsureTickDependencies())
            return;

        TickLighting(forceFullPush: true);
    }

    void Update()
    {
        try
        {
            if (ClientPresentationLighting.BlocksWorldLightingDriver)
                return;

            if (!EnsureTickDependencies())
                return;

            TickLighting(forceFullPush: false);
        }
        catch (Exception)
        {
            // Debug.LogException(e);
        }

    }

    bool EnsureTickDependencies()
    {
        if (_clock == null)
            _clock = WorldClock.EnsurePersistent();
        if (_clock == null)
            _clock = GetComponent<WorldClock>();
        if (_clock == null)
            _clock = WorldClockPacketServices.Clock;
        if (_mainLight == null)
            _mainLight = GetComponent<Light>();
        if (_mainLight != null)
            L2WorldSunLight.ApplyInterludePolicy(_mainLight);
        return _clock != null && _mainLight != null;
    }

    void TickLighting(bool forceFullPush)
    {
        float hours = _clock.WorldHours;
        string map = L2ZoneRender.ActiveMap;
        if (!forceFullPush
            && MapTileLoadPolicy.LightingIsCurrent(_skyReady, hours, _appliedHours, map, _appliedMap))
        {
            L2ActorPointLights.Push();
            return;
        }

        if (_useL2Celestial)
        {
            L2CelestialLut.EnsureLoaded();
            EnsureCelestialDiscs();
        }

        if (_useL2HazeRing)
        {
            L2HazeLut.EnsureLoaded();
            EnsureHazeRing();
        }

        if (_useL2StarDome)
            EnsureStarDome();

        if (_useL2CloudSimple)
            EnsureCloudSimple();

        if (_useL2CloudMyst && L2CloudMyst.PortEnabled)
            EnsureCloudMyst();
        else
            DisableCloudMyst();

        bool usedL2LightDir = false;
        if (_useL2Celestial && L2CelestialLut.IsReady)
            usedL2LightDir = ApplyL2CelestialLight();

        if (!usedL2LightDir)
        {
            float mainLightLerpValue = _clock.Clock.dayRatio > 0 ? _clock.Clock.dayRatio : _clock.Clock.nightRatio;
            float sunRotation = Mathf.Lerp(0 - _horizonOffsetDegree, 180 + _horizonOffsetDegree, mainLightLerpValue);
            transform.eulerAngles = new Vector3(sunRotation, _mainLightRotY, 0);

            if (transform.eulerAngles.x < -1 || transform.eulerAngles.x > 181)
                _mainLight.intensity = 0;
            else
                UpdateMainLightIntensity();
        }

        ShareMainLightRotation();
        UpdateAmbientLightIntensity();

        if (_useL2ColorLut)
        {
            L2DayNightLut.EnsureLoaded();
            L2EnvWorldLut.EnsureLoaded();
            L2ActorLightLut.EnsureLoaded();
        }

        if (_useL2ColorLut && L2DayNightLut.IsReady)
            ApplyL2ColorLut();
        else
        {
            UpdateSkyColor();
            UpdateFogColor();
            UpdateAmbientLightColor();
            UpdateLightColor();
        }

        UpdateCloudsOpacity();
        if (_useL2Celestial)
            HideSkyboxSunMoon();
        else if (_skyboxMaterial != null)
            UpdateMainLightTexture();

        _appliedHours = _clock.WorldHours;
        _appliedMap = L2ZoneRender.ActiveMap;
        _skyReady = true;
    }
}
