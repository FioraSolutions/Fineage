using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Orchestrates local-player teleports: fade overlay, instant snap, streaming focal hold, fade-in.
/// </summary>
public sealed class TeleportTransitionController : MonoBehaviour
{
    static TeleportTransitionController _instance;

    readonly TeleportTransitionSession _session = new TeleportTransitionSession();
    SceneLoader _sceneLoader;
    Coroutine _run;
    bool _overlayFallbackVisible;

    public static TeleportTransitionController Instance => _instance;

    public TeleportTransitionSession Session => _session;

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }

        _instance = this;
        _sceneLoader = GetComponent<SceneLoader>();
        if (_sceneLoader == null)
            _sceneLoader = FindFirstObjectByType<SceneLoader>(FindObjectsInactive.Include);
    }

    void OnDisable() => Abort();

    void OnDestroy()
    {
        Abort();
        if (_instance == this)
            _instance = null;
    }

    /// <summary>Idempotent teardown: overlay off, streaming hold cleared, coroutine stopped.</summary>
    public void Abort()
    {
        if (_run != null)
        {
            StopCoroutine(_run);
            _run = null;
        }

        _session.ForceComplete();
        HideOverlay();

        if (_sceneLoader != null)
            _sceneLoader.EndTeleportStreamingHold();
    }

    /// <summary>
    /// Runs transition then invokes <paramref name="onSnapped"/> with grounded feet position (ValidatePosition / Appearing).
    /// </summary>
    public void RunLocalPlayerTeleport(PlayerEntity entity, Vector3 serverUnityPos, Action<Vector3> onSnapped)
    {
        if (entity == null)
            return;

        if (_run != null)
        {
            StopCoroutine(_run);
            _run = null;
        }

        _run = StartCoroutine(RunRoutine(entity, serverUnityPos, onSnapped));
    }

    IEnumerator RunRoutine(PlayerEntity entity, Vector3 serverUnityPos, Action<Vector3> onSnapped)
    {
        PlayerTeleport teleport = entity.GetComponent<PlayerTeleport>();
        if (teleport == null)
        {
            Debug.LogError("[Teleport] PlayerTeleport missing on local player.");
            Abort();
            yield break;
        }

        Vector3 grounded = teleport.ResolveGroundedTeleport(serverUnityPos);
        bool tilesReady = _sceneLoader != null && _sceneLoader.AreSeamlessTilesReadyAt(grounded);
        float planarL2 = PlanarDistanceL2Uu(entity.transform.position, grounded);

        _session.Begin(grounded, tilesReady, planarL2);
        ApplyOverlay();

        if (_session.ShouldSnapNow())
            PerformSnap(entity, teleport, grounded, serverUnityPos, onSnapped);

        while (_session.Active)
        {
            if (entity == null)
            {
                Abort();
                yield break;
            }

            float dt = Time.unscaledDeltaTime;
            bool catalogGap = _sceneLoader != null
                && _sceneLoader.IsTeleportDestinationCatalogGapAt(grounded);
            bool ready = _sceneLoader != null && _sceneLoader.AreSeamlessTilesReadyAt(grounded);

            if (_session.ShouldBeginFadeIn(ready, catalogGap) && entity != null && teleport != null)
            {
                if (teleport.TryApplyTerrainResnapNow())
                {
                    CameraController cam = CameraPacketServices.Controller;
                    if (cam != null)
                        cam.SnapToTargetImmediate();
                }
            }

            _session.Advance(dt, ready, catalogGap);

            if (_session.ShouldSnapNow())
                PerformSnap(entity, teleport, grounded, serverUnityPos, onSnapped);

            ApplyOverlay();
            yield return null;

            if (entity == null)
            {
                Abort();
                yield break;
            }
        }

        HideOverlay();
        if (_sceneLoader != null)
            _sceneLoader.EndTeleportStreamingHold();
        if (teleport != null)
            teleport.BeginTerrainResnap();
        _run = null;
    }

    void PerformSnap(
        PlayerEntity entity,
        PlayerTeleport teleport,
        Vector3 grounded,
        Vector3 serverUnityPos,
        Action<Vector3> onSnapped)
    {
        if (entity == null || teleport == null)
            return;

        if (_sceneLoader != null)
            _sceneLoader.BeginTeleportStreamingHold(grounded);

        LocalCastStop.HaltQueuedLocomotion();
        L2PawnYawDrive yaw = entity.GetComponent<L2PawnYawDrive>();
        if (yaw != null)
            yaw.Stop();

        teleport.ApplyImmediate(grounded);
        if (entity.Identity != null)
            entity.Identity.SetServerPosition(serverUnityPos);

        CameraController camera = CameraPacketServices.Controller;
        if (camera != null)
            camera.SnapToTargetImmediate();

        _session.MarkSnapped();

        if (onSnapped == null)
            return;

        try
        {
            onSnapped.Invoke(grounded);
        }
        catch (Exception ex)
        {
            Debug.LogError("[Teleport] onSnapped failed: " + ex.Message);
            Abort();
        }
    }

    void ApplyOverlay()
    {
        float alpha = _session.OverlayAlpha;
        if (alpha <= 0.001f)
        {
            HideOverlay();
            return;
        }

        SetOverlay(alpha, true);
    }

    void HideOverlay() => SetOverlay(0f, false);

    void SetOverlay(float alpha, bool visible)
    {
        L2GameUI ui = SceneLoaderUiPacketServices.GameUi;
        if (ui != null)
        {
            ui.SetTeleportOverlayVisible(visible, alpha);
            ClearOverlayFallback();
            return;
        }

        if (!visible || alpha <= 0.001f)
        {
            ClearOverlayFallback();
            return;
        }

        if (!_overlayFallbackVisible && alpha >= 0.99f)
        {
            GameManager manager = WorldPacketServices.Manager;
            if (manager != null)
            {
                manager.StartLoading();
                _overlayFallbackVisible = true;
            }
        }
    }

    void ClearOverlayFallback()
    {
        if (!_overlayFallbackVisible)
            return;

        L2GameUI gameUi = SceneLoaderUiPacketServices.GameUi;
        if (gameUi != null)
            gameUi.SetTeleportOverlayVisible(false, 0f);
        _overlayFallbackVisible = false;
    }

    static float PlanarDistanceL2Uu(Vector3 fromUnity, Vector3 toUnity)
    {
        Vector3 a = VectorUtils.ConvertPosUnityToL2j(fromUnity);
        Vector3 b = VectorUtils.ConvertPosUnityToL2j(toUnity);
        return Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
    }
}