/// <summary>
/// Original in-world cursor resources from <c>nwindow.dll</c> (Interlude client). UI-only
/// <c>UWindow.Icons.MouseHand</c> is separate — see <see cref="GameCursor.HandId"/>.
/// </summary>
public static class L2InterludeGameCursorCatalog
{
    /// <summary>nwindow.dll <c>GROUP_CURSOR</c> id for the loot pickup glyph (32×32).</summary>
    public const int PickupGroupCursorId = 107;

    /// <summary>
    /// MD5 of <c>Pickup.png</c> decoded RGBA rows in top-to-bottom order (same as nwindow GROUP_CURSOR 107 extract;
    /// verify with PIL on the committed PNG). EditMode tests hash file bytes via <c>LoadImage</c>, not imported GPU pixels.
    /// </summary>
    public const string PickupRgbaFingerprint = "c3edea8d688ad115507af7005b311b1d";
}