using AtmosphericHeightFog;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Applies the Lobby.unr login vista through the shared actor transform:
/// the camera named by LoginVista.json, ZoneInfo distance fog, the level
/// ambient, and NMovableSunLight. The baked tile is the scene. This does not
/// spawn a side forest or hide the terrain sheet.
/// </summary>
public static class L2LoginVista
{
    /// <summary>Lobby.unr env package of the l2_lobby scene.</summary>
    public const string EnvMap = "Lobby";

    static bool _saved;
    static bool _savedFog;
    static UnityEngine.FogMode _savedFogMode;
    static Color _savedFogColor;
    static float _savedFogStart;
    static float _savedFogEnd;
    static AmbientMode _savedAmbientMode;
    static Color _savedAmbient;
    static Material _savedSkybox;
    static bool _skyboxSaved;
    static Light _sun;
    static Light _lobbyOutdoorDirectional;
    static Quaternion _savedSunRotation;
    static Color _savedSunColor;
    static float _savedSunIntensity;
    static bool _createdSun;
    static bool _heightFogSaved;
    static float _savedHeightFogIntensity;

    public static bool TryLoadVista(out L2LoginVistaFile file)
    {
        file = null;
        TextAsset json = Resources.Load<TextAsset>(L2LoginVistaPose.ResourcePath);
        if (json == null)
        {
            Debug.LogError("[LoginVista] missing Resources/" + L2LoginVistaPose.ResourcePath
                + ".json (tools/interlude-extract/build_login_vista.py)");
            return false;
        }

        file = L2LoginVistaPose.Parse(json.text);
        return file != null;
    }

    public static void ApplyLoginRenderSettings(L2LoginVistaFile file)
    {
        if (file == null)
            return;

        Remember();
        ApplyFog(file);
        ApplyAmbient(file);
        ApplySun(file);
    }

    public static void ApplyCameraPresentation(Camera cam)
    {
        if (cam == null)
        {
            Debug.LogError("[LoginVista] no login camera");
            return;
        }

        if (!TryLoadVista(out L2LoginVistaFile file))
            return;

        if (!file.actionsObjectArray)
        {
            Debug.LogError("[LoginVista] SceneManager0 Tag=Logon_Warp Actions has no object_array in the property dump; camera is "
                + file.cameraActor + ". " + file.cameraReason);
        }

        L2Ue2ActorXform.Pose pose = L2LoginVistaPose.CameraPose(file);
        cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
        float aspect = cam.aspect;
        if (aspect <= 0.01f)
        {
            Debug.LogError("[LoginVista] camera aspect " + aspect + " is not positive; vertical FOV uses 16:9");
            aspect = 16f / 9f;
        }

        cam.fieldOfView = L2LoginVistaPose.VerticalFov(file, aspect);
        float fogEnd = L2LoginVistaPose.FogEndMeters(file);
        if (cam.farClipPlane < fogEnd)
            cam.farClipPlane = fogEnd;

        WarnIfUnderSheet(cam);
        WarnIfArchMissing();

        // PF_FakeBackdrop is a separate UE2 render pass, not a Unity skybox.
        // Exclude its layer from the normal world draw; L2SkyBackdropFeature
        // draws it behind the existing world depth.
        int skyLayer = LayerMask.NameToLayer("L2Sky");
        if (skyLayer < 0)
        {
            Debug.LogError("[LoginVista] L2Sky layer is missing; cannot draw PF_FakeBackdrop");
            return;
        }
        // L2SkyBackdropFeature owns the original sky pass. The layer must not
        // also enter URP's ordinary opaque or transparent world batches.
        int globalSkyMask = (1 << skyLayer)
            | (1 << LayerMask.NameToLayer("L2Haze"))
            | (1 << LayerMask.NameToLayer("L2Clouds"));
        cam.cullingMask &= ~globalSkyMask;
        // UE2 NEAR_CLIPPING_PLANE=10 UU: cloud sheets are closer than the
        // usual Unity 0.3m near plane.
        cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.1f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        // Temp: fog-colored clear reads as the green top strip where lobby_back
        // does not cover the FOV. Black until the card is framed correctly.
        cam.backgroundColor = Color.black;
        Skybox cameraSkybox = cam.GetComponent<Skybox>();
        if (cameraSkybox != null)
            cameraSkybox.enabled = false;
        L2SkyBackdropRuntime.Ensure(cam);
        HideSkyShellRenderers();
        // Temp: CoverLobbyBackToFrame stretched the mesh ×~1.7 and blew the
        // painted Jungle03 top (teal haze + ray gradient, full width, band
        // heights vary by X) across the FOV. Official DrawScale stays until
        // JungleFill/FakeBackdrop framing is correct.
        SuppressWorldHazeOverlays();
        LobbyPresentation.EnsureCameraSeesSkillEffect(cam);
    }

    public static void Apply(Camera cam)
    {
        if (!TryLoadVista(out L2LoginVistaFile file))
            return;

        ApplyLoginRenderSettings(file);
        ApplyCameraPresentation(cam);
        PushLoginDistanceFog(file);
    }

    public static void SetLobbyDirectionalSunEnabled(bool enabled)
    {
        Light target = _lobbyOutdoorDirectional != null ? _lobbyOutdoorDirectional : _sun;
        if (target != null)
            target.enabled = enabled;
    }

    /// <summary>
    /// Temp: world High-Elf WhiteRing + AtmosphericHeightFog are not Lobby.unr
    /// FakeBackdrop. Soft full-width teal bands over Jungle03 match WhiteRing.
    /// </summary>
    static void SuppressWorldHazeOverlays()
    {
        if (!_heightFogSaved)
        {
            HeightFogGlobal heightFog = RenderingPacketServices.HeightFog;
            if (heightFog != null)
            {
                _savedHeightFogIntensity = heightFog.fogIntensity;
                heightFog.fogIntensity = 0f;
                _heightFogSaved = true;
                Debug.Log("[LoginVista] temp HeightFog intensity 0 (was "
                    + _savedHeightFogIntensity.ToString("F2") + ")");
            }
        }

        L2HazeRing haze = L2HazeRing.Instance;
        if (haze != null)
            haze.enabled = false;
    }

    /// <summary>
    /// Restores height fog and haze ring suppressed for login vista framing.
    /// Called from world entry because <see cref="Restore"/> is skipped while
    /// <see cref="ClientPresentationLighting.SuppressFrontEndLightingCleanup"/> is set.
    /// </summary>
    public static void RestoreSuppressedHeightFog()
    {
        if (!_heightFogSaved)
            return;

        HeightFogGlobal heightFog = RenderingPacketServices.HeightFog;
        if (heightFog == null)
        {
            Debug.LogError(
                "[LoginVista] HeightFogGlobal missing; cannot restore suppressed fog intensity (saved "
                + _savedHeightFogIntensity.ToString("F2") + ")");
            _heightFogSaved = false;
            return;
        }

        heightFog.fogIntensity = _savedHeightFogIntensity;
        _heightFogSaved = false;

        L2HazeRing haze = L2HazeRing.Instance;
        if (haze != null)
            haze.enabled = true;
    }

    /// <summary>
    /// Temp: disable PF_FakeBackdrop meshes so HazeRing/Clouds cannot paint a
    /// teal band over Jungle03 while login framing is wrong.
    /// </summary>
    static void HideSkyShellRenderers()
    {
        Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null)
                continue;
            Transform t = r.transform;
            while (t != null)
            {
                string n = t.name;
                if (n == "L2SkyBackdrop" || n == "SkyBackdrop")
                {
                    r.enabled = false;
                    break;
                }
                t = t.parent;
            }
        }
    }

    /// <summary>
    /// Temp: grow lobby_back along camera-up until Jungle03 reaches the top of
    /// the frame, so there is no clear/haze strip above the official card.
    /// </summary>
    static void CoverLobbyBackToFrame(Camera cam)
    {
        Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Renderer lobby = FindLobbyBackRenderer(rends);

        if (lobby == null)
        {
            Debug.LogError("[LoginVista] lobby_back missing; cannot cover the top strip");
            return;
        }

        Transform tr = lobby.transform;
        Vector3 baseScale = tr.localScale;
        Vector3 localUp = tr.InverseTransformDirection(cam.transform.up);
        int axis = 0;
        float maxC = Mathf.Abs(localUp.x);
        if (Mathf.Abs(localUp.y) > maxC)
        {
            axis = 1;
            maxC = Mathf.Abs(localUp.y);
        }
        if (Mathf.Abs(localUp.z) > maxC)
            axis = 2;

        // AABB overshoots the painted quad, so also pad by FOV distance.
        Vector3 toCard = lobby.bounds.center - cam.transform.position;
        float dist = Vector3.Dot(toCard, cam.transform.forward);
        float needHalf = dist > 0.05f
            ? dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.25f
            : 0f;
        float haveHalf = Mathf.Max(1e-4f, lobby.bounds.extents.y);
        float factor = needHalf > haveHalf ? needHalf / haveHalf : 1.35f;
        if (factor < 1.35f)
            factor = 1.35f;

        Vector3 scale = baseScale;
        scale[axis] = baseScale[axis] * factor;
        tr.localScale = scale;
        Debug.Log("[LoginVista] temp scaled lobby_back axis" + axis + " x" + factor.ToString("F2")
            + " (hide top strip; official DrawScale left a FOV gap)");
    }

    /// <summary>
    /// Terrain Modulate2X reads <c>_L2Fog*</c>, not Unity RenderSettings fog.
    /// LoginVista.json ZoneInfo distances must drive those globals or the path
    /// washes toward the wrong haze LUT.
    /// </summary>
    public static void PushLoginDistanceFog(L2LoginVistaFile file)
    {
        Color fog = L2LoginVistaPose.FogColor(file);
        float startM = L2LoginVistaPose.FogStartMeters(file);
        float endM = L2LoginVistaPose.FogEndMeters(file);
        float range = endM - startM;
        if (range <= 1e-4f)
        {
            Debug.LogError("[LoginVista] fog range is not positive (start="
                + startM + " end=" + endM + ")");
            return;
        }

        // Same contract as L2ZoneRenderTable.DistanceFogGlobals:
        // f = saturate((fogEnd - viewAbsZ) * fogScale), fogScale = 1/range.
        L2EnvWorldLut.PushDistanceFogOverride(fog, endM, 1f / range, true);
    }

    public static void Restore()
    {
        if (ClientPresentationLighting.SuppressFrontEndLightingCleanup)
            return;

        if (_skyboxSaved)
        {
            RenderSettings.skybox = _savedSkybox;
            _savedSkybox = null;
            _skyboxSaved = false;
        }
        if (!_saved)
            return;

        RenderSettings.fog = _savedFog;
        RenderSettings.fogMode = _savedFogMode;
        RenderSettings.fogColor = _savedFogColor;
        RenderSettings.fogStartDistance = _savedFogStart;
        RenderSettings.fogEndDistance = _savedFogEnd;
        RenderSettings.ambientMode = _savedAmbientMode;
        RenderSettings.ambientLight = _savedAmbient;
        if (_skyboxSaved)
        {
            RenderSettings.skybox = _savedSkybox;
            _savedSkybox = null;
            _skyboxSaved = false;
        }
        if (_createdSun && _sun != null)
        {
            if (_lobbyOutdoorDirectional == _sun)
                _lobbyOutdoorDirectional = null;
            if (Application.isPlaying)
                Object.Destroy(_sun.gameObject);
            else
                Object.DestroyImmediate(_sun.gameObject);
        }
        else if (_sun != null)
        {
            _sun.transform.rotation = _savedSunRotation;
            _sun.color = _savedSunColor;
            _sun.intensity = _savedSunIntensity;
        }

        RestoreSuppressedHeightFog();

        L2EnvWorldLut.ClearDistanceFogOverride();

        _sun = null;
        _createdSun = false;
        _saved = false;
    }

    static void Remember()
    {
        if (_saved)
            return;
        _savedFog = RenderSettings.fog;
        _savedFogMode = RenderSettings.fogMode;
        _savedFogColor = RenderSettings.fogColor;
        _savedFogStart = RenderSettings.fogStartDistance;
        _savedFogEnd = RenderSettings.fogEndDistance;
        _savedAmbientMode = RenderSettings.ambientMode;
        _savedAmbient = RenderSettings.ambientLight;
        _saved = true;
    }

    static void ApplyFog(L2LoginVistaFile file)
    {
        // Temp: ZoneInfo distance fog washes URP Lit (Jungle03 on lobby_back).
        // Off while diagnosing the top teal band; restore from LoginVista.json
        // after framing/look match.
        RenderSettings.fog = false;
        RenderSettings.fogMode = UnityEngine.FogMode.Linear;
        RenderSettings.fogColor = L2LoginVistaPose.FogColor(file);
        RenderSettings.fogStartDistance = L2LoginVistaPose.FogStartMeters(file);
        RenderSettings.fogEndDistance = L2LoginVistaPose.FogEndMeters(file);

        // Lobby.unr has an explicit PF_FakeBackdrop SkyZone. The global
        // game's procedural skybox is not part of the login view.
        if (!_skyboxSaved)
        {
            _savedSkybox = RenderSettings.skybox;
            _skyboxSaved = true;
        }
        RenderSettings.skybox = null;
        if (string.IsNullOrEmpty(file.zoneActor))
        {
            Debug.LogError("[LoginVista] LoginVista.json zoneActor is missing; "
                + "fog distances have no ZoneInfo source from the Lobby dump.");
        }
    }

    static void ApplyAmbient(L2LoginVistaFile file)
    {
        if (file.ambient == null)
        {
            Debug.LogError("[LoginVista] LevelInfo ambient is missing from LoginVista.json");
            return;
        }

        float b = file.ambient.brightness == 0f ? 1f : file.ambient.brightness;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(file.ambient.r, file.ambient.g, file.ambient.b, 1f) * b;
    }

    static void ApplySun(L2LoginVistaFile file)
    {
        if (file.sun == null)
        {
            Debug.LogError("[LoginVista] NMovableSunLight is missing from LoginVista.json");
            return;
        }

        Light sun = null;
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                sun = lights[i];
                break;
            }
        }

        if (sun == null)
        {
            Debug.LogError("[LoginVista] no directional light in the login scene; creating one from "
                + file.sun.name);
            var go = new GameObject(file.sun.name);
            sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            _createdSun = true;
        }

        _sun = sun;
        _lobbyOutdoorDirectional = sun;
        _savedSunRotation = sun.transform.rotation;
        _savedSunColor = sun.color;
        _savedSunIntensity = sun.intensity;
        Vector3 euler = VectorUtils.ConvertRotToUnity(new Vector3(file.sun.pitch, file.sun.yaw, file.sun.roll));
        sun.transform.rotation = Quaternion.Euler(euler);
        sun.color = L2StaticMeshVertexLight.LightPlane(file.sun.hue, file.sun.saturation, 255f);
        // Engine.u/Light.uc defaultproperties LightBrightness=64 is Unity intensity 1.
        sun.intensity = file.sun.brightness / 64f;
    }

    /// <summary>
    /// The terrain sheet is the baked l2_lobby mesh (layer Terrain, MeshCollider), the
    /// same sheet the streamed tiles use; there is no Unity Terrain in the scene.
    /// </summary>
    static void WarnIfUnderSheet(Camera cam)
    {
        int terrainLayer = LayerMask.NameToLayer("Terrain");
        if (terrainLayer < 0)
        {
            Debug.LogError("[LoginVista] physics layer 'Terrain' is missing");
            return;
        }

        Vector3 p = cam.transform.position;
        const float probe = 1000f;
        if (!Physics.Raycast(new Vector3(p.x, p.y + probe, p.z), Vector3.down, out RaycastHit hit,
                2f * probe, 1 << terrainLayer, QueryTriggerInteraction.Ignore))
        {
            Debug.LogError("[LoginVista] no l2_lobby terrain sheet under " + cam.name
                + " (Assets/Resources/Data/Maps/l2_lobby/l2_lobby.prefab, layer Terrain)");
            return;
        }

        float under = hit.point.y - p.y;
        if (under > 0.05f)
        {
            Debug.LogError("[LoginVista] " + cam.name + " is " + (under / VectorUtils.L2UuToUnity).ToString("F1")
                + " UU below the terrain sheet at its XY. The sheet is still drawn.");
        }
    }

    static void WarnIfArchMissing()
    {
        Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (FindLobbyBackRenderer(rends) != null)
            return;

        Debug.LogError("[LoginVista] baked scene has no lobby_back (StaticMeshActor73). "
            + "Bake l2_lobby through L2InterludeTileBakePipeline; the login does not build a side scene.");
    }

    /// <summary>
    /// Two-pass lookup for the <c>lobby_back</c> backdrop renderer: prefers an object-name match
    /// first, then falls back to <c>MeshFilter.sharedMesh.name</c>. In baked
    /// <c>l2_lobby/StaticMeshes.prefab</c>, <c>StaticMeshActor73</c> has
    /// <c>m_StaticEditorFlags: 0</c> (not Batching Static), so <c>sharedMesh.name</c> stays
    /// <c>lobby_back</c>.
    /// </summary>
    static Renderer FindLobbyBackRenderer(Renderer[] rends)
    {
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] != null
                && rends[i].name.IndexOf("lobby_back", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return rends[i];
        }

        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null)
                continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null
                && mf.sharedMesh != null
                && mf.sharedMesh.name.IndexOf("lobby_back", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return r;
        }

        return null;
    }
}
