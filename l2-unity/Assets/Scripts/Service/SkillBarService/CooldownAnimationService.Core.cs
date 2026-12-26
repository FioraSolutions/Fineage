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
    static int _loadedFrameCount = -1;

    /// <summary>Frame index (1-based) for a reuse progress in [0, 1].</summary>
    public static int FrameForProgress(float progress, int frameCount)
    {
        if (frameCount <= 1)
            return 1;
        int frame = 1 + Mathf.FloorToInt(Mathf.Clamp01(progress) * (frameCount - 1));
        return Mathf.Clamp(frame, 1, frameCount);
    }

    /// <summary>Number of sweep frames available; loads them on demand when the cache is empty.</summary>
    public static int SweepFrameCount()
    {
        IconManager icons = IconPacketServices.Icons;
        if (icons == null)
            return 0;

        int count = icons.GetSizeOtherCoolTime();
        if (count <= 1)
        {
            // Startup no longer preloads the cooltime frames (lazy icons, #2780); load them here once.
            icons.LoadCoolTimeIcons();
            count = icons.GetSizeOtherCoolTime();
        }

        _loadedFrameCount = count;
        return count;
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

        int frameCount = _loadedFrameCount > 1 ? _loadedFrameCount : SweepFrameCount();
        Texture2D frame = null;
        int frameId = 0;
        if (frameCount > 1)
        {
            frameId = FrameForProgress(progress, frameCount);
            frame = IconPacketServices.Icons.GetOtherIconByType(frameId, 0);
        }

        if (frame == null)
        {
            // Visible fallback: dim the slot for the whole reuse window.
            reuseElement.style.backgroundImage = null;
            reuseElement.style.backgroundColor = FallbackDim;
            LogMissingFramesOnce(frameCount, frameId);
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

    static void LogMissingFramesOnce(int frameCount, int frameId)
    {
        if (_missingFramesLogged)
            return;
        _missingFramesLogged = true;
        Debug.LogError(
            "[Cooldown] cooltime sweep frames unavailable (loaded=" + frameCount + ", requested frame=" + frameId
            + ", expected Resources/Data/UI/ShortCut/skill_time/cooltime1.." + LastSweepFrame
            + "); showing the dim fallback on cooldown slots.");
    }

    /// <summary>EditMode tests only: forget cached frame count and the one-shot error flag.</summary>
    public static void ResetForTests()
    {
        _missingFramesLogged = false;
        _loadedFrameCount = -1;
    }
}
