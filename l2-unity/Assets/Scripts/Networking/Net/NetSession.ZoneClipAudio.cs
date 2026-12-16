using System;
using UnityEngine;
using VContainer;

public sealed partial class NetSession : MonoBehaviour
{
    /// <summary>
    /// Play mode: bootstrap <see cref="AudioPacketServices.Service"/>.
    /// EditMode container graph tests: register <see cref="IZoneSessionClipAudio"/> on the builder before Install.
    /// </summary>
    public static IZoneSessionClipAudio RequireZoneClipAudioForSessionHost(IObjectResolver container)
    {
        AudioService fromBootstrap = AudioPacketServices.Service;
        if (fromBootstrap != null)
            return fromBootstrap;

        if (container != null && container.TryResolve(out IZoneSessionClipAudio fromContainer))
            return fromContainer;

        throw new InvalidOperationException(
            "[NetSession] No IZoneSessionClipAudio for the session host — AudioPacketServices.Service is null " +
            "and the container did not register IZoneSessionClipAudio.");
    }
    static IZoneSessionClipAudio _compositionRootZoneClipAudio;

    IZoneSessionClipAudio _zoneClipAudio;

    /// <summary>
    /// Stages clip-audio for the next host <see cref="Awake"/> when using <see cref="GameObject.AddComponent{T}"/>
    /// outside <see cref="CreateForCompositionRoot"/>.
    /// </summary>
    public static void PrepareHostWithZoneClipAudio(IZoneSessionClipAudio zoneClipAudio)
    {
        if (zoneClipAudio == null)
            throw new ArgumentNullException(nameof(zoneClipAudio));
        if (_compositionRootZoneClipAudio != null)
            throw new InvalidOperationException(
                "[NetSession] Zone clip audio is already staged for the next host Awake.");
        _compositionRootZoneClipAudio = zoneClipAudio;
    }

    static IZoneSessionClipAudio ConsumeZoneClipAudioFromCompositionRoot()
    {
        IZoneSessionClipAudio audio = _compositionRootZoneClipAudio;
        _compositionRootZoneClipAudio = null;
        if (audio == null)
        {
            throw new InvalidOperationException(
                "[NetSession] IZoneSessionClipAudio was not supplied — call CreateForCompositionRoot(zoneClipAudio) " +
                "or PrepareHostWithZoneClipAudio before AddComponent.");
        }

        return audio;
    }

    void SynchronizeDestroyOnApplicationQuitting()
    {
        DestroyImmediate(gameObject);
    }
}