using UnityEngine;
using UnityEngine.UIElements;

/// <summary>UI Toolkit background binding for Interlude clan / ally crest textures.</summary>
public static class L2InterludeCrestUi
{
    public static void BindCrestBackground(VisualElement host, int kind, int crestId, float width, float height)
    {
        if (host == null)
            return;

        host.style.width = width;
        host.style.height = height;

        if (crestId <= 0)
        {
            host.style.backgroundImage = null;
            host.style.display = DisplayStyle.None;
            return;
        }

        host.style.display = DisplayStyle.Flex;
        L2InterludeCrestRegistry.EnsureRequested(
            kind == L2InterludeCrestKind.Pledge ? crestId : 0,
            kind == L2InterludeCrestKind.Ally ? crestId : 0);
        Texture2D tex = L2InterludeCrestRegistry.GetCachedTexture(kind, crestId);
        host.style.backgroundImage = tex != null ? new StyleBackground(tex) : null;
    }
}