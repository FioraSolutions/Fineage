using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>TargetStatusWnd</c> pledge labels for a player target (<c>TargetStatusWnd.uc</c>
/// <c>HandleTargetUpdate</c>). Visibility is driven by <see cref="ApplyLayout"/>; this file only sets text.
/// </summary>
public partial class TargetWindow
{
    public const string NoClanText = "No Clan";
    public const string NoAllianceText = "No Alliance";

    static readonly Color PledgeGrey = new Color(128f / 255f, 128f / 255f, 128f / 255f);
    static readonly Color PledgeGold = new Color(176f / 255f, 155f / 255f, 121f / 255f);

    /// <summary>
    /// TargetStatusWnd.uc HandleTargetUpdate: without a crest, txtPledgeName and txtPledgeAllianceName
    /// sit at x=45 (with a crest they sit at x=63).
    /// </summary>
    public const float PledgeNameNoCrestLeftPx = 45f;

    int _pledgeClanId;
    string _pledgeSignature;

    /// <summary>Player characters (the local player too) get the clan / alliance expander; NPCs keep the NpcInfo one.</summary>
    public static bool IsPlayerTarget(EntityIdentity identity)
    {
        TargetKind kind = TargetKindResolver.Resolve(identity);
        return kind == TargetKind.Self || kind == TargetKind.Player;
    }

    /// <summary>Clan / alliance names for a player target, resolved from the client's clan book.</summary>
    public static void ResolvePledgeText(int clanId, NetClanBook book, out string clanName, out string allianceName)
    {
        clanName = NoClanText;
        allianceName = NoAllianceText;
        if (clanId <= 0 || book == null)
            return;

        string known = book.NameFor(clanId);
        if (!string.IsNullOrEmpty(known))
            clanName = known;

        if (clanId == book.ClanId && book.AllyId > 0 && !string.IsNullOrEmpty(book.AllyName))
            allianceName = book.AllyName;
    }

    void RefreshPledgeLabels()
    {
        if (!PledgePanelOpen)
            return;

        ResolvePledgeText(_pledgeClanId, NetClanBook.Shared, out string clanName, out string allianceName);
        string signature = clanName + "|" + allianceName;
        bool changed = signature != _pledgeSignature;
        _pledgeSignature = signature;

        if (!changed)
            return;

        Label pledgeName = _windowEle?.Q<Label>("txtPledgeName");
        if (pledgeName != null)
        {
            pledgeName.text = clanName;
            pledgeName.style.color = clanName == NoClanText ? PledgeGrey : PledgeGold;
            pledgeName.style.left = PledgeNameNoCrestLeftPx;
        }

        Label allyName = _windowEle?.Q<Label>("txtPledgeAllianceName");
        if (allyName != null)
        {
            allyName.text = allianceName;
            allyName.style.color = allianceName == NoAllianceText ? PledgeGrey : PledgeGold;
            allyName.style.left = PledgeNameNoCrestLeftPx;
        }
    }
}