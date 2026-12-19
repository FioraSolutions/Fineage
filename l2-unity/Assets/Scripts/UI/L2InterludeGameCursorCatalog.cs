/// <summary>
/// Original in-world cursor resources from <c>nwindow.dll</c> (Interlude client). UI-only
/// <c>UWindow.Icons.MouseHand</c> is separate — see <see cref="GameCursor.HandId"/>.
/// </summary>
public static class L2InterludeGameCursorCatalog
{
    /// <summary>nwindow.dll <c>GROUP_CURSOR</c> id for the loot pickup glyph (32×32).</summary>
    public const int PickupGroupCursorId = 107;

    /// <summary>
    /// RGBA32 fingerprint of <c>Pickup.png</c> (same art as committed <c>Cursor Entry_1.cur</c>),
    /// used by EditMode tests to catch accidental asset swaps.
    /// </summary>
    public const string PickupRgbaFingerprint = "c3edea8d688ad115507af7005b311b1d";
}