using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>TargetStatusWnd</c> for a player target, self included (<c>TargetStatusWnd.uc</c>
/// <c>HandleTargetUpdate</c>: <c>m_targetID == PlayerID</c> takes the same branch as any character).
/// The frame expander stays available, and while expanded the window shows the clan / alliance block:
/// <c>txtPledge</c> "Clan" + <c>txtPledgeName</c> at y=43, <c>txtAlliance</c> "Ally" + <c>txtPledgeAllianceName</c>
/// at y=59, on the 76 px <c>BackExpTex</c> plate. Without a clan / alliance the name is the grey
/// default string (sysstrings 431 / 591).
/// </summary>
public partial class TargetWindow
{
    public const string NoClanText = "No Clan";
    public const string NoAllianceText = "No Alliance";

    static readonly Color PledgeGrey = new Color(128f / 255f, 128f / 255f, 128f / 255f);
    static readonly Color PledgeGold = new Color(176f / 255f, 155f / 255f, 121f / 255f);

    static readonly string[] PledgeControls =
    {
        "txtPledge", "txtPledgeName", "txtAlliance", "txtPledgeAllianceName",
    };

    /// <summary>
    /// TargetStatusWnd.uc HandleTargetUpdate: without a crest, txtPledgeName and txtPledgeAllianceName
    /// sit at x=45 (with a crest they sit at x=63).
    /// </summary>
    public const float PledgeNameNoCrestLeftPx = 45f;

    bool _pledgeTarget;
    int _pledgeClanId;
    readonly VisualElement[] _pledgeElements = new VisualElement[PledgeControls.Length];
    readonly bool[] _loggedMissingPledge = new bool[PledgeControls.Length];
    string _pledgeSignature;

    /// <summary>Player characters (the local player too) get the clan / alliance expander; NPCs keep the NpcInfo one.</summary>
    public static bool IsPlayerTarget(EntityIdentity identity)
    {
        if (identity == null)
            return false;
        return identity.EntityType == EntityType.Player || identity.EntityType == EntityType.User;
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

        // Ally name is only known for the local player's own clan (PledgeShowInfoUpdate / PledgeInfo).
        if (clanId == book.ClanId && book.AllyId > 0 && !string.IsNullOrEmpty(book.AllyName))
            allianceName = book.AllyName;
    }

    void BindPledge(TargetData targetData)
    {
        EntityIdentity identity = targetData?.Identity;
        bool player = IsPlayerTarget(identity);
        if (!player)
        {
            if (_pledgeTarget)
            {
                _pledgeTarget = false;
                _pledgeSignature = null;
                HidePledgeControls();
                RefreshPlateHeight();
            }
            return;
        }

        bool wasPledge = _pledgeTarget;
        _pledgeTarget = true;
        _pledgeClanId = identity.ClanId;
        if (!wasPledge)
        {
            // Coming from an NPC target: drop its property icons and its collapsed/expanded leftovers.
            if (_propertiesRow != null)
            {
                _propertiesRow.Clear();
                _propertiesRow.style.display = DisplayStyle.None;
            }
            _boundObjectId = -1;
            _boundNpcId = -1;
        }

        if (_expandButton != null && _expandButton.style.display != DisplayStyle.Flex)
            _expandButton.style.display = DisplayStyle.Flex;

        RefreshPledgeControls();
        if (!wasPledge)
            RefreshPlateHeight();
    }

    void RefreshPledgeControls()
    {
        if (!_pledgeTarget || !_expanded)
        {
            HidePledgeControls();
            return;
        }

        ResolvePledgeText(_pledgeClanId, NetClanBook.Shared, out string clanName, out string allianceName);
        string signature = clanName + "|" + allianceName;
        bool changed = signature != _pledgeSignature;
        _pledgeSignature = signature;

        for (int i = 0; i < PledgeControls.Length; i++)
        {
            VisualElement element = PledgeElement(i);
            if (element == null)
            {
                if (!_loggedMissingPledge[i])
                {
                    _loggedMissingPledge[i] = true;
                    Debug.LogError(
                        "[TargetWindow] Missing pledge control '" + PledgeControls[i] +
                        "' in '" + TargetWindowLayoutName + "'.");
                }
                continue;
            }
            if (element.style.display != DisplayStyle.Flex)
                element.style.display = DisplayStyle.Flex;
            if (!changed || !(element is Label label))
                continue;
            switch (PledgeControls[i])
            {
                case "txtPledgeName":
                    label.text = clanName;
                    label.style.color = clanName == NoClanText ? PledgeGrey : PledgeGold;
                    label.style.left = PledgeNameNoCrestLeftPx;
                    break;
                case "txtPledgeAllianceName":
                    label.text = allianceName;
                    label.style.color = allianceName == NoAllianceText ? PledgeGrey : PledgeGold;
                    label.style.left = PledgeNameNoCrestLeftPx;
                    break;
            }
        }
    }

    VisualElement PledgeElement(int i)
    {
        VisualElement element = _pledgeElements[i];
        if (element == null && _windowEle != null)
        {
            element = _windowEle.Q<VisualElement>(PledgeControls[i]);
            _pledgeElements[i] = element;
        }
        return element;
    }

    void HidePledgeControls()
    {
        _pledgeSignature = null;
        for (int i = 0; i < PledgeControls.Length; i++)
        {
            VisualElement element = PledgeElement(i);
            if (element != null && element.style.display != DisplayStyle.None)
                element.style.display = DisplayStyle.None;
        }
    }

    bool PledgePanelOpen => _pledgeTarget && _expanded;
}
