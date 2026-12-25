using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillbarWindow
{
    float ResolveParentWidth()
    {
        if (_windowEle?.parent != null)
        {
            if (_windowEle.parent.resolvedStyle.width > 1f)
                return _windowEle.parent.resolvedStyle.width;
            Length declared = _windowEle.parent.style.width.value;
            if (declared.unit == LengthUnit.Pixel && declared.value > 1f)
                return declared.value;
        }
        return Screen.width;
    }

    float ResolveParentHeight()
    {
        if (_windowEle?.parent != null)
        {
            if (_windowEle.parent.resolvedStyle.height > 1f)
                return _windowEle.parent.resolvedStyle.height;
            Length declared = _windowEle.parent.style.height.value;
            if (declared.unit == LengthUnit.Pixel && declared.value > 1f)
                return declared.value;
        }
        return Screen.height;
    }

    float ResolveCurrentBarWidth()
    {
        float fallback = _vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalWidthPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalWidthPx;
        if (_windowEle != null && _windowEle.resolvedStyle.width > 1f)
            return _windowEle.resolvedStyle.width;
        return fallback;
    }

    float ResolveCurrentBarHeight()
    {
        float fallback = _vertical
            ? InterludeHudLeftFrameRail.ShortcutWndVerticalHeightPx
            : InterludeHudLeftFrameRail.ShortcutWndHorizontalHeightPx;
        if (_windowEle != null && _windowEle.resolvedStyle.height > 1f)
            return _windowEle.resolvedStyle.height;
        return fallback;
    }

    float ResolveCurrentLeft(float barWidth)
    {
        if (_windowEle != null)
        {
            float resolved = _windowEle.resolvedStyle.left;
            if (!float.IsNaN(resolved))
                return resolved;
            Length declared = _windowEle.style.left.value;
            if (declared.unit == LengthUnit.Pixel)
                return declared.value;
        }
        return Mathf.Max(0f, ResolveParentWidth() - InterludeHudLeftFrameRail.MenuWndWidthPx - barWidth);
    }

    float ResolveCurrentTop(float barHeight)
    {
        if (_windowEle != null)
        {
            float resolved = _windowEle.resolvedStyle.top;
            if (!float.IsNaN(resolved))
                return resolved;
            Length declared = _windowEle.style.top.value;
            if (declared.unit == LengthUnit.Pixel)
                return declared.value;
        }
        return Mathf.Max(0f, ResolveParentHeight() - barHeight);
    }

    public void PersistPosition()
    {
        if (_windowEle == null)
            return;

        float barWidth = ResolveCurrentBarWidth();
        float barHeight = ResolveCurrentBarHeight();
        float left = ResolveCurrentLeft(barWidth);
        float top = ResolveCurrentTop(barHeight);
        if (float.IsNaN(left) || float.IsNaN(top))
            return;

        float parentWidth = ResolveParentWidth();
        float parentHeight = ResolveParentHeight();
        if (!IsOnScreen(left, top, barWidth, barHeight, parentWidth, parentHeight))
            return;

        PlayerPrefs.SetFloat(PrefLeft, left);
        PlayerPrefs.SetFloat(PrefTop, top);
        PlayerPrefs.Save();
    }
}
