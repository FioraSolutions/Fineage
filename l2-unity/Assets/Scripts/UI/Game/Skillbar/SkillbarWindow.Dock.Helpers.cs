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
}
