using UnityEngine;

/// <summary>
/// <c>PetStatusWnd</c> / <c>SummonedStatusWnd</c> <c>PetName</c> (NameCtrl) horizontal box on the summon HUD plate.
/// <para>
/// The xdat authors the caption at <c>x = 16</c> on the 176 px window — the same content column as
/// <c>barHP</c> / <c>barMP</c> (12 px native frame gutter + 4 px inset). Playtest #3006 reported names
/// drawn under the left rail; clamp the resolved left edge so layout never places text inside the
/// <see cref="InterludeSmallWndLeftRail.StandardGutterWidthPx"/> column even when a bad parent width
/// collapses geometry.
/// </para>
/// </summary>
public static class InterludeSummonStatusNameLayout
{
    public const string PetStatusWindowName = "PetStatusWnd";
    public const string ServitorStatusWindowName = "SummonedStatusWnd";

    /// <summary>Left edge of HUD plate content (gutter + retail inset); matches xdat <c>PetName.x</c>.</summary>
    public const float MinCaptionLeftPx =
        InterludeSmallWndLeftRail.StandardGutterWidthPx + PlateContentInsetAfterGutterPx;

    /// <summary>Gap between the frame gutter and the first content column on SmallWnd summon plates.</summary>
    public const float PlateContentInsetAfterGutterPx = 4f;

    /// <summary>From xdat width <c>parent − 26</c> on a 176 px window → 10 px right inset.</summary>
    public const float PetNameRightInsetPx = 10f;

    public static bool IsSummonPetName(string windowName, InterludeLayoutControl control)
    {
        if (control == null || (control.type ?? "") != "NameCtrl" || control.name != "PetName")
            return false;
        return windowName == PetStatusWindowName || windowName == ServitorStatusWindowName;
    }

    /// <summary>
    /// Adjusts resolved NameCtrl geometry for a summon status plate. Called from
    /// <see cref="InterludeWindowLayout"/> during <c>LayoutChildren</c> (every pass, including geometry refresh).
    /// </summary>
    public static void ApplyPetNamePlateRect(
        InterludeLayoutGeometry.Result resolved,
        int parentPlateIndex,
        ref InterludeLayoutGeometry.Size nameSize)
    {
        if (nameSize.Left < MinCaptionLeftPx)
            nameSize.Left = MinCaptionLeftPx;

        if (!resolved.TryGet(parentPlateIndex, out InterludeLayoutGeometry.Size plateSize)
            || !plateSize.HasWidth
            || plateSize.Width <= 0f)
        {
            if (nameSize.HasWidth && nameSize.Width > 0f)
                return;

            Debug.LogError(
                "[InterludeSummonStatusNameLayout] summon PetName parent has no resolved width — " +
                "cannot size the name caption.");
            return;
        }

        float plateWidth = plateSize.Width;
        nameSize.Width = plateWidth - nameSize.Left - PetNameRightInsetPx;
        nameSize.HasWidth = true;
    }
}