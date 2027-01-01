using UnityEngine;

/// <summary>
/// PartyWnd <c>PlayerName</c> (NameCtrl) horizontal box inside each <c>PartyStatusWndN</c> plate.
/// <para>
/// <b>Single source of truth:</b> <c>docs/ui-original/PartyWnd.json</c> places <c>ClassIcon</c> at
/// <c>x = 4, width = 11</c> (covers x = 4..15) and <c>PlayerName</c> at <c>x = 8, width = parent − 14</c>.
/// The xdat numbers overlap: retail draws the class texture on top of the name box's left edge.
/// Fineage starts caption text after the icon so the first letters stay readable (playtest #2976);
/// the box's right edge stays the xdat inset (6 px from the plate's right edge).
/// </para>
/// </summary>
public static class InterludePartyPlayerNameLayout
{
    public const string PartyWndWindowName = "PartyWnd";

    /// <summary>PartyWnd.json <c>ClassIcon.x</c> inside a member plate.</summary>
    public const float ClassIconLeftPx = 4f;

    /// <summary>PartyWnd.json <c>ClassIcon.width</c>.</summary>
    public const float ClassIconWidthPx = 11f;

    /// <summary>Gap between the icon's right edge and the name caption's left edge (18 − 15).</summary>
    public const float CaptionGapAfterClassIconPx = 3f;

    /// <summary>Name caption left edge: icon band end + gap (authoritative; not xdat PlayerName.x = 8).</summary>
    public const float PlayerNameLeftPx = ClassIconLeftPx + ClassIconWidthPx + CaptionGapAfterClassIconPx;

    /// <summary>From xdat <c>PlayerName</c> at x = 8 with width parent − 14 → 6 px right inset on a 164 px plate.</summary>
    public const float PlayerNameRightInsetPx = 6f;

    public static bool IsPartyPlayerName(string windowName, InterludeLayoutControl control)
    {
        if (windowName != PartyWndWindowName || control == null)
            return false;
        if ((control.type ?? "") != "NameCtrl")
            return false;
        return control.name == "PlayerName";
    }

    /// <summary>
    /// Adjusts resolved NameCtrl geometry for a party member plate. Called from
    /// <see cref="InterludeWindowLayout"/> during <c>LayoutChildren</c> (every pass, including geometry refresh).
    /// </summary>
    public static void ApplyPlayerNamePlateRect(
        InterludeLayoutGeometry.Result resolved,
        int parentPlateIndex,
        ref InterludeLayoutGeometry.Size nameSize)
    {
        if (!resolved.TryGet(parentPlateIndex, out InterludeLayoutGeometry.Size plateSize)
            || !plateSize.HasWidth
            || plateSize.Width <= 0f)
        {
            Debug.LogError(
                "[InterludePartyPlayerNameLayout] PartyWnd.PlayerName parent plate has no resolved width — " +
                "cannot place the name caption.");
            return;
        }

        float plateWidth = plateSize.Width;
        nameSize.Left = PlayerNameLeftPx;
        nameSize.Width = plateWidth - PlayerNameLeftPx - PlayerNameRightInsetPx;
        nameSize.HasWidth = true;
    }
}