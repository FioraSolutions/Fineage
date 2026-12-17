using System;
using UnityEngine;

public sealed partial class NetSession : MonoBehaviour
{
    IZoneSessionClipAudio _zoneClipAudio;
    bool _hostSessionTeardownCompleted;

    /// <summary>
    /// Called from <see cref="CreateForCompositionRoot"/> immediately after <see cref="AddComponent{T}"/>.
    /// Subscribes <see cref="Application.quitting"/> so <see cref="OnDestroy"/> runs before DDOL audio teardown.
    /// </summary>
    public void BindZoneClipAudio(IZoneSessionClipAudio zoneClipAudio)
    {
        if (zoneClipAudio == null)
            throw new ArgumentNullException(nameof(zoneClipAudio));
        if (_zoneClipAudio != null)
        {
            throw new InvalidOperationException(
                "[NetSession] Zone clip audio is already bound on this host.");
        }

        _zoneClipAudio = zoneClipAudio;
        Application.quitting += SynchronizeDestroyOnApplicationQuitting;
    }

    internal void AssertZoneClipAudioBinding(IZoneSessionClipAudio expected)
    {
        if (expected == null)
            throw new ArgumentNullException(nameof(expected));
        if (_zoneClipAudio == null)
        {
            throw new InvalidOperationException(
                "[NetSession] Existing session host has no zone clip audio binding.");
        }

        if (!ReferenceEquals(_zoneClipAudio, expected))
        {
            throw new InvalidOperationException(
                "[NetSession] CreateForCompositionRoot was called with a different IZoneSessionClipAudio than the existing DDOL host.");
        }
    }

    void SynchronizeDestroyOnApplicationQuitting()
    {
        DestroyImmediate(gameObject);
    }
}
