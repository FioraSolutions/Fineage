using System;
using UnityEngine;

/// <summary>Indirection so Fineage.Game avoids a cyclic asm reference to AudioService.</summary>
public static class InterludeSfxBridge
{
    public static Func<string, AudioClip> LoadClip;
    public static Func<string, float, bool> PlayResourcesPath;
    public static Action<AudioClip, AudioCategory, float> PlayClip2D;
    public static Action<AudioClip, Vector3, AudioCategory, float, bool, int, int> PlayClipAt;
    public static Action<AudioClip, Vector3, AudioCategory, float, bool, int, int, float> PlayClipAtRanged;
    public static Action<int, Vector3, bool, AudioClip, float> PlayCastForCaster;
    public static Action<int> StopCastForCaster;
    public static Action<int, Vector3, bool, AudioClip, float> PlayVoiceForCaster;
    public static Action<int> StopVoiceForCaster;
    public static Func<int, bool> IsCastPlayingForCaster;
    public static Func<int, float> CastRemainingSecForCaster;
    public static Action<float, Action> PlayDelayed;
    /// <summary>Delayed invoke on the animation clock (<c>WaitForSeconds</c> / <c>Time.time</c>), not realtime.</summary>
    public static Action<float, Action> PlayDelayedScaled;
}