using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Paints the Interlude cooldown sweep on a slot's ReuseBg from a clock-derived progress value.
/// One rendering path for ShortcutWnd (SkillbarWindow) and MagicSkillWnd (SkillListWindow).
///
/// Original Interlude (L2_SkillTime.Rotation_Type.cooltimeNNN, NCCoolTimeIcon::SetTime): the frames are a
/// clockwise clock sweep. cooltime1 is the fully darkened icon; as the frame number grows the dark
/// sector is cleared clockwise starting at 12 o'clock until the last frames are (almost) empty.
/// Frame = 1 + floor(progress * (frameCount - 1)), progress = elapsed / total.
/// </summary>
public partial class CooldownAnimationService
{
    /// <summary>Highest Rotation_Type frame loaded by IconManager.LoadAllCoolTime (cooltime1..cooltime356).</summary>
    public const int LastSweepFrame = 356;

    static readonly Color FallbackDim = new Color(0f, 0f, 0f, 0.65f);
    static bool _missingFramesLogged;
    // Frames whose texture failed to load. Remembered so a missing frame is not requested again
    // for every slot on every frame.
    static readonly System.Collections.Generic.HashSet<int> _failedFrames = new System.Collections.Generic.HashSet<int>();

    /// <summary>Frame index (1-based) for a reuse progress in [0, 1].</summary>
    public static int FrameForProgress(float progress, int frameCount)
    {
        if (frameCount <= 1)
            return 1;
        int frame = 1 + Mathf.FloorToInt(Mathf.Clamp01(progress) * (frameCount - 1));
        return Mathf.Clamp(frame, 1, frameCount);
    }

    /// <summary>Number of sweep frames (cooltime1..cooltime356). Does not load anything.</summary>
    public static int SweepFrameCount()
    {
        return LastSweepFrame;
    }

    /// <summary>Shows the sweep frame for <paramref name="progress"/> (0 = just started, 1 = finished).</summary>
    public void ApplyProgress(VisualElement reuseElement, VisualElement rechargeMaskBg, float progress)
    {
        if (reuseElement == null)
            return;

        reuseElement.style.display = DisplayStyle.Flex;
        reuseElement.style.opacity = 1f;
        if (rechargeMaskBg != null)
            rechargeMaskBg.style.display = DisplayStyle.None;

        // Only the frame needed right now is loaded, on demand (GetOtherIconByType caches it).
        int frameId = FrameForProgress(progress, LastSweepFrame);
        Texture2D frame = null;
        IconManager icons = IconPacketServices.Icons;
        if (icons != null && !_failedFrames.Contains(frameId))
        {
            frame = icons.GetOtherIconByType(frameId, 0);
            if (frame == null)
                _failedFrames.Add(frameId);
        }

        if (frame == null)
        {
            // Visible fallback: dim the slot for the whole reuse window.
            reuseElement.style.backgroundImage = null;
            reuseElement.style.backgroundColor = FallbackDim;
            LogMissingFramesOnce(frameId);
            return;
        }

        reuseElement.style.backgroundColor = Color.clear;
        reuseElement.style.backgroundImage = frame;
    }

    /// <summary>Hides the reuse overlay and restores its USS defaults.</summary>
    public void ClearOverlay(VisualElement reuseElement, VisualElement rechargeMaskBg)
    {
        if (reuseElement != null)
        {
            reuseElement.style.display = DisplayStyle.None;
            reuseElement.style.backgroundColor = new Color(0f, 0f, 0f, 0.1f);
            reuseElement.style.backgroundImage = null;
            reuseElement.style.opacity = 1f;
        }

        if (rechargeMaskBg != null)
        {
            rechargeMaskBg.style.display = DisplayStyle.None;
            rechargeMaskBg.style.opacity = 1f;
        }
    }

    static void LogMissingFramesOnce(int frameId)
    {
        if (_missingFramesLogged)
            return;
        _missingFramesLogged = true;
        Debug.LogError(
            "[Cooldown] cooltime sweep frame unavailable (requested frame=" + frameId
            + ", expected Resources/Data/UI/ShortCut/skill_time/cooltime1.." + LastSweepFrame
            + "); showing the dim fallback on cooldown slots.");
    }

    /// <summary>EditMode tests only: forget remembered frame failures and the one-shot error flag.</summary>
    public static void ResetForTests()
    {
        _missingFramesLogged = false;
        _failedFrames.Clear();
    }
}
