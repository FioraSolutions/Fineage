using UnityEngine;

/// <summary>
/// The applied OptionWnd game options that gameplay reads (#2947). OptionWnd writes them on Apply / OK
/// through <see cref="LiveOptionWndStore"/> (opt.optionwnd.partyloot, opt.optionwnd.declineduels); a draft
/// the player has not applied is never visible here. Both are client-side in retail Interlude
/// (OptionWnd.uc <c>SetOptionInt("Game", "PartyLooting")</c> / <c>SetOptionBool("Game", "IsRejectingDuel")</c>).
/// </summary>
public static class AppliedGameOptions
{
    public const string PartyLootKey = "opt.optionwnd.partyloot";
    public const string DeclineDuelsKey = "opt.optionwnd.declineduels";
    /// <summary>Interlude <c>ShowZoneTitle</c> / OptionWnd <c>ZoneNameBox</c> (LiveOptionWndStore <c>region</c>).</summary>
    public const string ShowRegionKey = "opt.optionwnd.region";
    /// <summary>Interlude <c>HideDropItem</c> / OptionWnd <c>DropItemBox</c> (LiveOptionWndStore <c>hidedrop</c>).</summary>
    public const string HideDroppedItemsKey = "opt.optionwnd.hidedrop";

    /// <summary>PartyLooting 0 Finders Keepers .. 4 By turn including spoil.</summary>
    public const int MinPartyLoot = 0;
    public const int MaxPartyLoot = 4;

    static IOptionPreferences _prefs;

    static IOptionPreferences Prefs => _prefs ?? (_prefs = new PlayerPrefsOptionPreferences());

    /// <summary>
    /// The applied Party Loot mode sent as <c>PartyInviteRequest.ItemDistribution</c>. The backend rejects an
    /// invite whose distribution is not 0..4, so a stored value outside that range is reported and the
    /// default (Finders Keepers) is sent instead of dropping the invite.
    /// </summary>
    public static int PartyLooting()
    {
        int value = Prefs.GetInt(PartyLootKey, MinPartyLoot);
        if (value < MinPartyLoot || value > MaxPartyLoot)
        {
            Debug.LogError(
                "[Options] applied Party Loot " + PartyLootKey + "=" + value
                + " is outside " + MinPartyLoot + ".." + MaxPartyLoot + "; sending Finders Keepers (0).");
            return MinPartyLoot;
        }
        return value;
    }

    /// <summary>The applied Decline Duels flag (Interlude <c>IsRejectingDuel</c>).</summary>
    public static bool DeclineDuels() => Prefs.GetInt(DeclineDuelsKey, 0) == 1;

    /// <summary>Whether zone region titles are shown (default on, matching <see cref="OptionWndState.CreateDefault"/>).</summary>
    public static bool ShowRegion() => Prefs.GetInt(ShowRegionKey, 1) == 1;

    /// <summary>When true, ground drop item name labels are hidden (retail OptionWnd Hide Dropped Item(s)).</summary>
    public static bool HideDroppedItems() => Prefs.GetInt(HideDroppedItemsKey, 0) == 1;

#if UNITY_INCLUDE_TESTS
    public static void SetTestPreferences(IOptionPreferences prefs) => _prefs = prefs;

    public static void ClearTestPreferences() => _prefs = null;
#endif
}
