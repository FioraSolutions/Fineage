using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NameCtrl sizing from the Interlude xdat extract (mirrors <c>tools/ui-extract/interlude_layout.py</c>).
/// Rows use a single text line: <c>size.percentHeight == 0</c> with positive <c>size.height</c> (14 on Party/Pet/Target).
/// StatusWnd <c>UserName</c> is the lone row that keeps <c>percentHeight == 1</c> and a negative offset; retail still uses that same line box.
/// </summary>
public static class InterludeNameCtrlLayout
{
    const string LayoutResourcePath = "Data/UI/Interlude/WindowLayouts";
    const float Unspecified = InterludeLayoutGeometry.Unspecified;

    static float? _explicitLineHeightFromExtract;
    static bool _loadedExtract;

    /// <summary>
    /// Resolves NameCtrl height after parent-relative <see cref="InterludeLayoutGeometry.ResolveAxis"/>.
    /// </summary>
    public static float ResolveHeight(InterludeLayoutControl control, float resolvedHeight, bool hasResolvedHeight)
    {
        if (!string.Equals(control.type, "NameCtrl", StringComparison.Ordinal))
            return resolvedHeight;

        if (hasResolvedHeight && resolvedHeight > 0f)
            return resolvedHeight;

        // Explicit single-line row from xdat (percentHeight==0, height==14 on HUD name rows).
        if (control.sizeAbsoluteValues == 0
            && control.sizePercentHeight == 0f
            && control.height > 0f)
        {
            return control.height;
        }

        float fromExtract = ExplicitSingleLineHeightFromPeerRows();
        if (fromExtract > 0f)
            return fromExtract;

        Debug.LogError(
            "[InterludeLayout] NameCtrl '"
            + control.name
            + "' has non-positive relative height and no explicit single-line height in WindowLayouts extract.");
        return resolvedHeight;
    }

    /// <summary>
    /// Mode of positive heights on NameCtrl rows with <c>sizePercentHeight == 0</c> in the lossless layout dump.
    /// </summary>
    public static float ExplicitSingleLineHeightFromPeerRows()
    {
        EnsureLoadedFromExtract();
        return _explicitLineHeightFromExtract ?? 0f;
    }

    static void EnsureLoadedFromExtract()
    {
        if (_loadedExtract)
            return;
        _loadedExtract = true;

        TextAsset json = Resources.Load<TextAsset>(LayoutResourcePath);
        if (json == null)
        {
            Debug.LogError(
                "[InterludeNameCtrlLayout] missing Resources/" + LayoutResourcePath + " for NameCtrl line-height catalog");
            return;
        }

        InterludeLayoutFile file = JsonUtility.FromJson<InterludeLayoutFile>(json.text);
        if (file?.windows == null)
        {
            Debug.LogError("[InterludeNameCtrlLayout] WindowLayouts parse returned no windows");
            return;
        }

        var heights = new Dictionary<float, int>();
        for (int w = 0; w < file.windows.Length; w++)
        {
            InterludeLayoutWindow window = file.windows[w];
            if (window?.controls == null)
                continue;
            for (int c = 0; c < window.controls.Length; c++)
            {
                InterludeLayoutControl control = window.controls[c];
                if (!string.Equals(control.type, "NameCtrl", StringComparison.Ordinal))
                    continue;
                if (control.sizeAbsoluteValues != 0 || control.sizePercentHeight != 0f)
                    continue;
                if (control.height <= 0f || control.height <= -9000f)
                    continue;
                heights.TryGetValue(control.height, out int count);
                heights[control.height] = count + 1;
            }
        }

        float bestHeight = 0f;
        int bestCount = -1;
        foreach (KeyValuePair<float, int> pair in heights)
        {
            if (pair.Value <= bestCount)
                continue;
            bestCount = pair.Value;
            bestHeight = pair.Key;
        }

        if (bestCount <= 0)
        {
            Debug.LogError(
                "[InterludeNameCtrlLayout] no NameCtrl rows with sizePercentHeight==0 and positive height in WindowLayouts");
            return;
        }

        _explicitLineHeightFromExtract = bestHeight;
    }

    /// <summary>Reset cached extract (EditMode isolation).</summary>
    public static void ResetForEditModeTests()
    {
        _loadedExtract = false;
        _explicitLineHeightFromExtract = null;
    }
}