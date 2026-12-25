using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillbarWindow
{
    private void ExpandSkillbar()
    {
        if (_minimizeCoroutines != null)
        {
            _minimizeCoroutines.ForEach(c => { if (c != null) StopCoroutine(c); });
            _minimizeCoroutines.Clear();
        }

        for (int x = 0; x < 2; x++)
        {
            SkillbarMin skillbar = (SkillbarMin)_skillbars[_expandedSkillbarCount + PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT * x];
            if (Application.isPlaying)
                _expandCoroutines.Add(StartCoroutine(skillbar.Expand()));
            else
                skillbar.SetExpandedImmediate(true);

            for (int i = _expandedSkillbarCount + 1; i < PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT; i++)
            {
                _skillbars[i + PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT * x].HideBar();
            }
        }
    }

    private void MinimizeSkillbar()
    {
        if (_expandCoroutines != null)
        {
            _expandCoroutines.ForEach(c => { if (c != null) StopCoroutine(c); });
            _expandCoroutines.Clear();
        }

        for (int x = 0; x < 2; x++)
        {
            for (int i = 1; i < PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT; i++)
            {
                SkillbarMin skillbar = (SkillbarMin)_skillbars[i + PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT * x];
                if (Application.isPlaying)
                    _minimizeCoroutines.Add(StartCoroutine(skillbar.Minimize()));
                else
                    skillbar.SetExpandedImmediate(false);
            }
        }
    }

    /// <summary>
    /// Computes the new (left, top) when rotating a bar while preserving its BottomRight corner
    /// and clamping inside the parent viewport so it never drifts off-screen.
    /// </summary>
    public static Vector2 ComputeRotatedTopLeft(
        float oldLeft,
        float oldTop,
        float oldWidth,
        float oldHeight,
        float newWidth,
        float newHeight,
        float parentWidth,
        float parentHeight)
    {
        float right = oldLeft + oldWidth;
        float bottom = oldTop + oldHeight;
        float newLeft = right - newWidth;
        float newTop = bottom - newHeight;

        float maxLeft = Mathf.Max(0f, parentWidth - newWidth);
        float maxTop = Mathf.Max(0f, parentHeight - newHeight);
        newLeft = Mathf.Clamp(newLeft, 0f, maxLeft);
        newTop = Mathf.Clamp(newTop, 0f, maxTop);
        return new Vector2(newLeft, newTop);
    }

    /// <summary>
    /// Applies orientation cleanly without drifting on initial startup.
    /// Pass <paramref name="preserveBottomRightAnchor"/> = true only on interactive rotate clicks.
    /// </summary>
    public void SetOrientation(bool vertical, bool preserveBottomRightAnchor)
    {
        float oldWidth = _vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalWidthPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx;
        float oldHeight = _vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalHeightPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalHeightPx;

        float oldLeft = ResolveCurrentLeft(oldWidth);
        float oldTop = ResolveCurrentTop(oldHeight);

        _vertical = vertical;

        float newWidth = _vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalWidthPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx;
        float newHeight = _vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalHeightPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalHeightPx;

        if (_windowEle != null)
        {
            _windowEle.style.width = newWidth;
            _windowEle.style.height = newHeight;
        }

        if (_skillbarContainerHorizontal != null)
            _skillbarContainerHorizontal.style.display = _vertical ? DisplayStyle.None : DisplayStyle.Flex;
        if (_skillbarContainerVertical != null)
            _skillbarContainerVertical.style.display = _vertical ? DisplayStyle.Flex : DisplayStyle.None;

        if (preserveBottomRightAnchor && _windowEle != null)
        {
            float parentWidth = ResolveParentWidth();
            float parentHeight = ResolveParentHeight();
            Vector2 pos = ComputeRotatedTopLeft(
                oldLeft, oldTop, oldWidth, oldHeight,
                newWidth, newHeight, parentWidth, parentHeight);
            _windowEle.style.bottom = StyleKeyword.Null;
            _windowEle.style.right = StyleKeyword.Null;
            _windowEle.style.left = pos.x;
            _windowEle.style.top = pos.y;
        }
    }

    public void ToggleRotate()
    {
        SetOrientation(!_vertical, preserveBottomRightAnchor: true);
        PlayerPrefs.SetInt(PrefVertical, _vertical ? 1 : 0);
        PlayerPrefs.Save();
        PersistPosition();
    }

    public void OnPageChanged(int skillbarIndex, int page)
    {
        int normalized = AbstractSkillbar.NormalizePage(page);
        for (int x = 0; x < 2; x++)
        {
            _skillbars[skillbarIndex + PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT * x].ChangePage(normalized);
        }

        Shortcuts?.UpdatePageMapping(skillbarIndex, normalized);
        UpdateAllShortcuts();
    }

    public void ToggleLockSkillBar()
    {
        SetLocked(!_locked, persist: true);
    }

    public void SetLocked(bool locked, bool persist)
    {
        Locked = locked;

        if (_skillbars != null)
        {
            for (int x = 0; x < 2; x++)
            {
                int idx = x * PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT;
                if (idx < _skillbars.Count && _skillbars[idx] is SkillbarMain main)
                    main.UpdateLockVisual(_locked);
            }
        }

        if (persist)
        {
            PlayerPrefs.SetInt(PrefLocked, _locked ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
