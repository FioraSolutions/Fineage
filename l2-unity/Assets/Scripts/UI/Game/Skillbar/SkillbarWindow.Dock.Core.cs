using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillbarWindow
{
    /// <summary>Legacy entry point kept for callers; layout now comes from the BottomRight anchor.</summary>
    public void ApplyPosition()
    {
        ApplyLayout();
    }

    static float MigrateLegacyMenuDockLeftIfNeeded(
        float left,
        float top,
        float barWidth,
        float barHeight,
        float parentWidth,
        float parentHeight)
    {
        if (PlayerPrefs.HasKey(PrefMenuWidthMigrated) || parentWidth <= 1f || parentHeight <= 1f)
            return left;

        // One-time shift for players whose skillbar was docked flush to the old 165 px MenuWnd.
        float oldDockedLeft = parentWidth - InterludeHudLeftFrameRail.LegacyMenuDockWidthPx - barWidth;
        float newDockedLeft = Mathf.Max(0f, parentWidth - InterludeHudLeftFrameRail.MenuWndWidthPx - barWidth);
        bool nearOldDockX = Mathf.Abs(left - oldDockedLeft) <= 12f;
        bool nearBottom = (top + barHeight) >= (parentHeight - 60f);
        if (nearOldDockX && nearBottom)
        {
            left = newDockedLeft;
            PlayerPrefs.SetFloat(PrefLeft, left);
        }

        PlayerPrefs.SetInt(PrefMenuWidthMigrated, 1);
        PlayerPrefs.Save();
        return left;
    }

    static bool IsOnScreen(float left, float top, float barWidth, float barHeight, float parentWidth, float parentHeight)
    {
        if (float.IsNaN(left) || float.IsNaN(top) || parentWidth <= 1f || parentHeight <= 1f)
            return false;
        float visibleW = Mathf.Min(left + barWidth, parentWidth) - Mathf.Max(left, 0f);
        float visibleH = Mathf.Min(top + barHeight, parentHeight) - Mathf.Max(top, 0f);
        return visibleW >= barWidth * 0.5f && visibleH >= barHeight * 0.5f;
    }

    void DockDefault(float parentWidth, float barWidth)
    {
        _windowEle.style.left = Mathf.Max(0f, parentWidth - InterludeHudLeftFrameRail.MenuWndWidthPx - barWidth);
        _windowEle.style.top = StyleKeyword.Null;
        _windowEle.style.bottom = 0;
    }
}
