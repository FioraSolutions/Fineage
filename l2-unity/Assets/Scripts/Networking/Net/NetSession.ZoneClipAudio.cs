using System;
using UnityEngine;

public sealed partial class NetSession : MonoBehaviour
{
    IZoneSessionClipAudio _zoneClipAudio;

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

    void RequireZoneClipAudioBoundForTeardown()
    {
        if (_zoneClipAudio == null)
        {
            throw new InvalidOperationException(
                "[NetSession] Zone clip audio was not bound — create the host via CreateForCompositionRoot(IZoneSessionClipAudio) " +
                "or call BindZoneClipAudio immediately after AddComponent<NetSession>.");
        }
    }

    void SynchronizeDestroyOnApplicationQuitting()
    {
        DestroyImmediate(gameObject);
    }
}