using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class LocomotionGait
{
    public const string LogTag = "[LocomotionGait]";

    static readonly HashSet<string> LoggedMissingClips = new HashSet<string>();

    public static void ClearMissingClipLogForTests() => LoggedMissingClips.Clear();

    public static void LogMissingLocomotionClip(
        Animator animator,
        string clipName,
        string profile = null)
    {
        if (string.IsNullOrEmpty(clipName))
            return;

        string animatorName = animator != null ? animator.name : "null";
        string profileKey = string.IsNullOrEmpty(profile) ? string.Empty : profile;
        string key = animatorName + "@" + clipName + "@" + profileKey;
        if (!LoggedMissingClips.Add(key))
            return;

        string profileSuffix = string.IsNullOrEmpty(profile)
            ? string.Empty
            : " profile=" + profile;
        Debug.LogError(
            LogTag + " missing locomotion clip=\"" + clipName + "\" animator="
            + animatorName + profileSuffix
            + " (run_speed/walk_speed may stall at 0)");
    }

    public static AnimationClip FindClip(Animator animator, string clipName) =>
        FindClip(animator, clipName, creatureSlotFamily: false);

    /// <param name="creatureSlotFamily">
    /// When true (Npc/Monster graphs), <c>Walk_1HS</c> fills the bare <c>walk</c> slot.
    /// </param>
    public static AnimationClip FindClip(Animator animator, string clipName, bool creatureSlotFamily)
    {
        if (animator == null || string.IsNullOrEmpty(clipName))
            return null;

        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        if (controller == null)
            return null;

        bool Match(string name) =>
            creatureSlotFamily
                ? SameCreatureLocomotionSlot(name, clipName)
                : SameLocomotionTake(name, clipName);

        var overrideController = controller as AnimatorOverrideController;
        if (overrideController != null)
        {
            AnimationClip named = overrideController[clipName];
            if (named != null && Match(named.name))
                return named;

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(overrideController.overridesCount);
            overrideController.GetOverrides(overrides);
            for (int i = 0; i < overrides.Count; i++)
            {
                AnimationClip key = overrides[i].Key;
                AnimationClip value = overrides[i].Value;
                if (key != null && Match(key.name))
                    return value != null ? value : key;
                if (creatureSlotFamily && value != null && Match(value.name))
                    return value;
            }
        }

        AnimationClip[] clips = controller.animationClips;
        if (clips == null)
            return null;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            if (clip != null && Match(clip.name))
                return clip;
        }

        return null;
    }

    /// <summary>
    /// Baked creature takes keep the mesh stem and the Interlude sequence:
    /// <c>dryad_m00.ao_Wait</c>, <c>giant_spider_m00.ao_Walk.001</c>.
    /// The locomotion slot is the sequence token (<c>wait</c>, <c>walk</c>, <c>run</c>),
    /// case-insensitive, after <c>.ao_</c> and a Unity duplicate suffix.
    /// A weapon take such as <c>walk_1hs</c> stays a different slot for player graphs.
    /// </summary>
    public static bool SameLocomotionTake(string clipName, string wanted)
    {
        if (string.IsNullOrEmpty(clipName) || string.IsNullOrEmpty(wanted))
            return false;
        if (clipName.Equals(wanted, StringComparison.OrdinalIgnoreCase))
            return true;
        string token = TakeToken(clipName);
        if (SameBareHandLocomotionSlot(token, wanted))
            return true;
        return !token.Equals(clipName, StringComparison.OrdinalIgnoreCase)
            && token.Equals(wanted, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Player_Basic bare-hand states (<c>wait_hand</c>, <c>walk_hand</c>, <c>run_hand</c>) use template clips
    /// named <c>*_ao_wait_Hand_*</c>; per-race overrides bind the race hand take to that slot.
    /// </summary>
    static bool SameBareHandLocomotionSlot(string takeToken, string wantedSlot)
    {
        if (string.IsNullOrEmpty(takeToken) || string.IsNullOrEmpty(wantedSlot))
            return false;
        const string suffix = "_hand";
        if (!wantedSlot.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            return false;
        string gait = wantedSlot.Substring(0, wantedSlot.Length - suffix.Length);
        if (gait.Length == 0)
            return false;
        return takeToken.StartsWith(gait + "_Hand", StringComparison.OrdinalIgnoreCase)
            || takeToken.Equals(wantedSlot, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Npc_Basic / Monster_Basic have one walk/run/wait state; the override clip is often
    /// <c>Walk_1HS</c> / <c>run_bow</c>. Those fill the bare slot. Player graphs keep
    /// <see cref="SameLocomotionTake"/> strict so <c>walk</c> ≠ <c>walk_1hs</c>.
    /// </summary>
    public static bool SameCreatureLocomotionSlot(string clipName, string wanted)
    {
        if (SameLocomotionTake(clipName, wanted))
            return true;
        if (string.IsNullOrEmpty(clipName) || string.IsNullOrEmpty(wanted))
            return false;
        if (!IsBareCreatureGait(wanted))
            return false;
        string token = TakeToken(clipName);
        return token.StartsWith(wanted + "_", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsBareCreatureGait(string wanted)
    {
        return wanted.Equals("walk", StringComparison.OrdinalIgnoreCase)
            || wanted.Equals("run", StringComparison.OrdinalIgnoreCase)
            || wanted.Equals("wait", StringComparison.OrdinalIgnoreCase);
    }

    public static string TakeToken(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return clipName;
        string token = clipName;
        int ao = token.LastIndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (ao >= 0 && ao + 4 < token.Length)
            token = token.Substring(ao + 4);
        int dot = token.LastIndexOf('.');
        if (dot > 0 && DigitsOnly(token, dot + 1))
            token = token.Substring(0, dot);
        return token;
    }

    static bool DigitsOnly(string text, int start)
    {
        if (start >= text.Length)
            return false;
        for (int i = start; i < text.Length; i++)
        {
            if (text[i] < '0' || text[i] > '9')
                return false;
        }
        return true;
    }
}