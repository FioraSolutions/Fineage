using System;
using UnityEngine;

/// <summary>Wires <see cref="InterludeSfxBridge"/> to <see cref="AudioService"/>.</summary>
public static partial class AudioPacketServicesBridge
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void WireInterludeBridge()
    {
        InterludeSfxBridge.LoadClip = resourcesPath =>
        {
            AudioService svc = AudioPacketServices.Service;
            if (svc == null)
                return null;
            return svc.TryLoadClip(resourcesPath, out AudioClip clip, out _) ? clip : null;
        };

        InterludeSfxBridge.PlayResourcesPath = (path, vol) =>
        {
            AudioService svc = AudioPacketServices.Service;
            return svc != null && svc.PlayResourcesPath(path, vol);
        };

        InterludeSfxBridge.PlayClip2D = (clip, category, vol) =>
        {
            AudioService svc = AudioPacketServices.Service;
            if (svc == null || clip == null)
                return;
            svc.PlayLoadedClip2D(clip, category, vol, clip.name);
        };

        InterludeSfxBridge.PlayClipAt = (clip, pos, category, vol, listener, ownerId, soundSlot) =>
        {
            AudioService svc = AudioPacketServices.Service;
            if (svc == null || clip == null)
                return;
            svc.PlayClipAt(
                clip, pos, category, vol, listener, clip.name,
                float.NaN, ownerId, soundSlot, sourceSystem: "Skill");
        };

        InterludeSfxBridge.PlayClipAtRanged = (clip, pos, category, vol, listener, ownerId, soundSlot, innerRadiusUu) =>
        {
            AudioService svc = AudioPacketServices.Service;
            if (svc == null || clip == null)
                return;
            svc.PlayClipAt(
                clip, pos, category, vol, listener, clip.name,
                innerRadiusUu, ownerId, soundSlot, sourceSystem: "Skill");
        };

        InterludeSfxBridge.PlayCastForCaster = (casterId, pos, isHero, clip, vol) =>
        {
            AudioService svc = AudioPacketServices.Service;
            if (svc == null || clip == null)
                return;
            svc.PlayCastForCaster(casterId, pos, isHero, clip, vol);
        };

        InterludeSfxBridge.StopCastForCaster = casterId =>
            AudioPacketServices.Service?.StopCastForCaster(casterId);

        InterludeSfxBridge.PlayVoiceForCaster = (casterId, pos, isHero, clip, vol) =>
        {
            AudioService svc = AudioPacketServices.Service;
            if (svc == null || clip == null)
                return;
            svc.PlayVoiceForCaster(casterId, pos, isHero, clip, vol, clip.name);
        };

        InterludeSfxBridge.StopVoiceForCaster = casterId =>
            AudioPacketServices.Service?.StopVoiceForCaster(casterId);

        InterludeSfxBridge.PlayDelayed = (delay, action) =>
            AudioPacketServices.Service?.PlayDelayed(delay, action);

        InterludeSfxBridge.PlayDelayedScaled = (delay, action) =>
            AudioPacketServices.Service?.PlayDelayedScaled(delay, action);

        InterludeSfxBridge.IsCastPlayingForCaster = casterId =>
            AudioPacketServices.Service != null &&
            AudioPacketServices.Service.IsCastPlayingForCaster(casterId);

        InterludeSfxBridge.CastRemainingSecForCaster = casterId =>
            AudioPacketServices.Service != null
                ? AudioPacketServices.Service.CastRemainingSecForCaster(casterId)
                : 0f;

        LoginSplashMusicBridge.PlaySplashOnce = () => AudioPacketServices.Service?.PlayLoginIntro(loop: false);
        LoginSplashMusicBridge.Stop = () =>
        {
            AudioPacketServices.Service?.StopLoginIntro();
            LoginForestMusic.OnSplashDismissed();
        };
    }
}