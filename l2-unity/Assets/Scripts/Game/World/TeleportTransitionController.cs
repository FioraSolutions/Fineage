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

    void OnDestroy()
    {
        _sceneLoader?.EndTeleportStreamingHold();
        if (_instance == this)
            _instance = null;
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
            throw new InvalidOperationException("[Teleport] PlayerTeleport missing on local player.");

        Vector3 grounded = teleport.ResolveGroundedTeleport(serverUnityPos);
        bool tilesReady = _sceneLoader != null && _sceneLoader.AreSeamlessTilesReadyAt(grounded);
        float planarL2 = PlanarDistanceL2Uu(entity.transform.position, grounded);

        _session.Begin(grounded, tilesReady, planarL2);
        ApplyOverlay();

        if (_session.ShouldSnapNow())
            PerformSnap(entity, teleport, grounded, onSnapped);

        while (_session.Active)
        {
            float dt = Time.unscaledDeltaTime;
            bool ready = _sceneLoader != null && _sceneLoader.AreSeamlessTilesReadyAt(grounded);
            _session.Advance(dt, ready);

            if (_session.ShouldSnapNow())
                PerformSnap(entity, teleport, grounded, onSnapped);

            ApplyOverlay();
            yield return null;
        }

        ApplyOverlay();
        _sceneLoader?.EndTeleportStreamingHold();
        teleport.BeginTerrainResnap();
        _run = null;
    }

    void PerformSnap(PlayerEntity entity, PlayerTeleport teleport, Vector3 grounded, Action<Vector3> onSnapped)
    {
        _sceneLoader?.BeginTeleportStreamingHold(grounded);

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
        onSnapped?.Invoke(grounded);
    }

    void ApplyOverlay()
    {
        float alpha = _session.OverlayAlpha;
        if (alpha <= 0.001f)
        {
            SetOverlay(0f, false);
            return;
        }

        SetOverlay(alpha, true);
    }

    static void SetOverlay(float alpha, bool visible)
    {
        L2GameUI ui = SceneLoaderUiPacketServices.GameUi;
        if (ui != null)
        {
            ui.SetTeleportOverlayVisible(visible, alpha);
            return;
        }

        if (visible)
            WorldPacketServices.Manager?.StartLoading();
    }

    static float PlanarDistanceL2Uu(Vector3 fromUnity, Vector3 toUnity)
    {
        Vector3 a = VectorUtils.ConvertPosUnityToL2j(fromUnity);
        Vector3 b = VectorUtils.ConvertPosUnityToL2j(toUnity);
        return Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
    }

    /// <summary>EditMode / tests: step the session without a coroutine.</summary>
    public void TickForTests(PlayerEntity entity, PlayerTeleport teleport, Vector3 grounded, bool destinationReady, float dt, Action<Vector3> onSnapped)
    {
        if (_session.ShouldSnapNow())
            PerformSnap(entity, teleport, grounded, onSnapped);
        _session.Advance(dt, destinationReady);
        if (_session.ShouldSnapNow())
            PerformSnap(entity, teleport, grounded, onSnapped);
    }
}