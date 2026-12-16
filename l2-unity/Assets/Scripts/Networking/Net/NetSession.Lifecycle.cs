using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;
using System.Collections.Concurrent;

public sealed partial class NetSession : MonoBehaviour
{
    /// <summary>
    /// Composition-root owner for the single session host.
    /// Call from App/Game LifetimeScope bind only — not from gameplay / UI.
    /// Play mode marks the host DontDestroyOnLoad. EditMode cannot: Unity throws
    /// when a script calls it outside play mode, which is how the game-scope graph test builds this callback.
    /// </summary>
    public static NetSession CreateForCompositionRoot(IZoneSessionClipAudio zoneClipAudio)
    {
        if (zoneClipAudio == null)
            throw new ArgumentNullException(nameof(zoneClipAudio));
        if (Instance != null)
            return Instance;
        PrepareHostWithZoneClipAudio(zoneClipAudio);
        try
        {
            var go = new GameObject("NetSession");
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
            Instance = go.AddComponent<NetSession>();
            return Instance;
        }
        finally
        {
            _compositionRootZoneClipAudio = null;
        }
    }

    /// <summary>
    /// Legacy self-create path. Prefer <see cref="NetworkingPacketServices.Session"/> after
    /// AppLifetimeScope binds the composition-root host.
    /// </summary>
    [System.Obsolete("Use NetworkingPacketServices.Session (bound by AppLifetimeScope). Composition root may call CreateForCompositionRoot.")]
    public static NetSession Ensure()
    {
        Debug.LogWarning(
            "[Net] NetSession.Ensure() bypasses DI — migrate caller to NetworkingPacketServices.Session");
        AudioService audio = AudioPacketServices.Service;
        if (audio == null)
        {
            throw new InvalidOperationException(
                "[Net] NetSession.Ensure() requires AudioPacketServices.Service — bootstrap audio before the session host.");
        }

        return CreateForCompositionRoot(audio);
    }

    /// <summary>Bound session host, or null if composition has not created one yet.</summary>
    public static NetSession TryGetBound() => NetworkingPacketServices.Session;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        _zoneClipAudio = ConsumeZoneClipAudioFromCompositionRoot();
        Application.quitting += SynchronizeDestroyOnApplicationQuitting;
        _commandSender = new NetCommandSender(() => _zone, NextSeq);
        _lobbyFlow = new NetLobbyFlow(
            NextSeq,
            action => Post(action),
            ResetLobbySessionState,
            characterId => CharacterId = characterId,
            () => SessionObjectId = 0,
            ConnectZoneForHandoffAsync,
            result => AuthResultReceived?.Invoke(result),
            roster => RosterReceived?.Invoke(roster),
            deleted => DeleteResultReceived?.Invoke(deleted),
            handoff => HandoffReceived?.Invoke(handoff));
        _zoneDispatch = new NetZoneDispatch(this, EnterWorldAsync);
    }

    void ResetLobbySessionState()
    {
        CharacterId = 0;
        SessionObjectId = 0;
        NetGearSession.Reset();
        NetShortCutReceiver.Reset();
        NetAutoShot.Reset();
    }

    void Update()
    {
        _mainThread.DrainFrame();

        // ItemList may arrive before the local player / inventory UI exist (same as the legacy bridge).
        NetGearSession.FlushPending();
        // Same for the hotbar: ShortCutInit lands during EnterWorld, before the skillbar.
        NetShortCutReceiver.FlushPending();
    }
}
