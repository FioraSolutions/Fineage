using UnityEngine;
using VContainer;

/// <summary>
/// Audio-layer access with [Inject] wiring and singleton fallback (#131 C2 / #142).
/// </summary>
public static class AudioPacketServices
{
    private static AudioManager _audio;
    private static AudioService _service;
    private static World _gameWorld;
    private static PlayerController _player;
    private static ThirdPersonListener _listener;

    static AudioPacketServices()
    {
        UiAudio.PlayUISound = PlayUiSoundIfAlive;
    }

    /// <summary>Unity fake-null check — do not use bare C# reference checks on destroyed hosts.</summary>
    internal static bool IsObjectAlive(Object o) => o;

    public static void Bind(
        AudioManager audio = null,
        AudioService service = null,
        World gameWorld = null,
        PlayerController player = null,
        ThirdPersonListener listener = null)
    {
        if (audio != null)
            _audio = audio;
        if (service != null)
            _service = service;
        if (gameWorld != null)
            _gameWorld = gameWorld;
        if (player != null)
            _player = player;
        if (listener != null)
            _listener = listener;

        UiAudio.PlayUISound = PlayUiSoundIfAlive;
    }

    /// <summary>Clears stale bindings when an <see cref="AudioManager"/> host is destroyed.</summary>
    internal static void ReleaseAudioBindings(AudioManager manager)
    {
        if (manager == null)
            return;
        if (ReferenceEquals(_audio, manager))
            _audio = null;
        AudioService onHost = manager.GetComponent<AudioService>();
        if (ReferenceEquals(_service, onHost))
            _service = null;
    }

    static void PlayUiSoundIfAlive(string soundName)
    {
        AudioManager audio = Audio;
        if (!IsObjectAlive(audio))
            return;
        audio.PlayUISound(soundName);
    }

    public static AudioManager Audio
    {
        get
        {
            if (IsObjectAlive(_audio))
                return _audio;
            _audio = null;

            AudioManager resolved = PacketServicesGameResolve.ResolveIfRegistered<AudioManager>();
            if (IsObjectAlive(resolved))
            {
                _audio = resolved;
                return _audio;
            }

            AudioManager legacy = LegacyAudioInstance();
            if (IsObjectAlive(legacy))
                return legacy;
            return null;
        }
    }

    public static AudioService Service
    {
        get
        {
            if (IsObjectAlive(_service))
                return _service;
            _service = null;

            AudioService resolved = PacketServicesGameResolve.ResolveIfRegistered<AudioService>();
            if (IsObjectAlive(resolved))
            {
                _service = resolved;
                return _service;
            }

            AudioService legacy = LegacyServiceInstance();
            if (IsObjectAlive(legacy))
                return legacy;
            return null;
        }
    }

    public static World GameWorld =>
        _gameWorld != null ? _gameWorld : NetworkingPacketServices.GameWorld;

    public static PlayerController Player =>
        _player != null ? _player : NetworkingPacketServices.Player;

    public static ThirdPersonListener Listener
    {
        get
        {
            if (IsObjectAlive(_listener))
                return _listener;
            _listener = null;

            ThirdPersonListener resolved = PacketServicesGameResolve.ResolveIfRegistered<ThirdPersonListener>();
            if (IsObjectAlive(resolved))
            {
                _listener = resolved;
                return _listener;
            }

            ThirdPersonListener legacy = LegacyListenerInstance();
            if (IsObjectAlive(legacy))
                return legacy;
            return null;
        }
    }

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
    static AudioManager LegacyAudioInstance() => AudioManager.Instance;
    static AudioService LegacyServiceInstance() => AudioService.Instance;
    static ThirdPersonListener LegacyListenerInstance() => ThirdPersonListener.Instance;
#pragma warning restore CS0618
}