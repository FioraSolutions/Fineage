/// <summary>
/// Original in-world cursor resources from <c>nwindow.dll</c> (Interlude client). UI-only
/// <c>UWindow.Icons.MouseHand</c> is separate — see <see cref="GameCursor.HandId"/>.
/// State → asset mapping for runtime lives in <see cref="L2InterludeCursorResolver"/>.
/// </summary>
public static class L2InterludeGameCursorCatalog
{
    public const string DefaultAsset = "Default";
    public const string AttackAsset = "Attack";
    public const string TalkAsset = "Talk";
    public const string PickupAsset = "Pickup";
    public const string HandAsset = "Hand";

    /// <summary>nwindow.dll <c>GROUP_CURSOR</c> id for the loot pickup glyph (32×32).</summary>
    public const int PickupGroupCursorId = 107;

    /// <summary>
    /// MD5 of <c>Pickup.png</c> decoded RGBA rows in top-to-bottom order (same as nwindow GROUP_CURSOR 107 extract;
    /// verify with PIL on the committed PNG). EditMode tests hash file bytes via <c>LoadImage</c>, not imported GPU pixels.
    /// </summary>
    public const string PickupRgbaFingerprint = "c3edea8d688ad115507af7005b311b1d";

    /// <summary>
    /// Legacy extract names for nwindow.dll CURSOR 8/9 (31×32). Playtest #2122: runtime force-attack uses
    /// <see cref="AttackAsset"/> (sword), not <c>Wand.png</c> (magic staff). <c>Wand2.png</c> is the sword-with-mark extract.
    /// </summary>
    public const string LegacyForceAttackPlainAsset = "Wand";
    public const string LegacyForceAttackHostileAsset = "Wand2";
}