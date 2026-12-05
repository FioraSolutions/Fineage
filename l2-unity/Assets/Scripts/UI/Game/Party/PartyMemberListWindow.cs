using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>PartyWnd</c> (176×368 at TOP_LEFT 0,152) and its compact form <c>PartyWndCompact</c>
/// (71×26 per member on a 12 px gutter). The layouts are the extracted xdat trees
/// (<c>docs/ui-original/PartyWnd.json</c> / <c>PartyWndCompact.json</c>); this file owns the behaviour
/// <c>PartyWnd.uc</c> puts on top of them:
///
/// <list type="bullet">
/// <item><c>m_CurCount</c>: the window height is <c>46 × count</c> (26 × count compact), rows past the
/// roster are hidden.</item>
/// <item><c>btnBuff</c>: cycles <c>m_CurBf</c> 0 (hidden) → 1 (buffs) → 2 (debuffs) over the per-row
/// <c>StatusIconBuff</c> / <c>StatusIconDebuff</c> trays, tooltip sysstring 1496 / 1497 / 1498.</item>
/// <item><c>OnLButtonDown</c>: clicking a row targets that member (<c>RequestAction(m_arrID[idx])</c>).</item>
/// <item><c>PlayerName</c>, <c>ClassIcon</c>, <c>LeaderIcon</c>, <c>barCP</c>, <c>barHP</c>, <c>barMP</c>
/// are filled from the roster and from live <c>PartyMemberUpdate</c> / <c>PartySpelled</c> rows.</item>
/// <item><c>btnCompact</c> / <c>btnOption</c> open the "Small Party Window" option that swaps the two
/// forms, and the choice is persisted like the retail client keeps it between sessions.</item>
/// </list>
///
/// Wire: <see cref="PartyMemberListNetMsg"/> (full roster + CP/HP/MP), <see cref="PartyMemberUpdateNetMsg"/>
/// (one member's bars/level/class) and <see cref="AbnormalStatusUpdateNetMsg"/> on
/// <see cref="NetOpcode.PartySpelled"/> (one member's effect list).
/// </summary>
public partial class PartyMemberListWindow : L2Window
{
    private static PartyMemberListWindow _instance;

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static PartyMemberListWindow Instance => _instance;

    /// <summary>Retail <c>PARTYSTATUSWND_MAX</c>: eight member plates in the xdat.</summary>
    public const int MaxMembers = 8;

    /// <summary>PartyWnd.uc <c>NSTATUSICON_MAXCOL</c>: the per-row abnormal tray wraps after 12 icons.</summary>
    const int StatusIconMaxColumns = 12;

    /// <summary>PartyWnd.uc <c>Info.Size</c> for the full window's StatusIconCtrl.</summary>
    const float StatusIconSizeNormal = 16f;

    /// <summary>PartyWndCompact.uc <c>Info.Size</c> for the small window's StatusIconCtrl.</summary>
    const float StatusIconSizeCompact = 10f;

    /// <summary>
    /// PartyWnd.json plate width: <c>PartyStatusWndN</c> at <c>x = 12, width = -12</c> in a 176 px window
    /// resolves to the 164 px plate <c>PartyWnd.uc</c> anchors the abnormal trays against.
    /// </summary>
    const float NormalPlateWidth = 164f;

    /// <summary>PartyWndCompact.json plate width: <c>PartyStatusWndN</c> is authored 59 px wide.</summary>
    const float CompactPlateWidth = 59f;

    /// <summary>
    /// PartyWnd.uc <c>m_StatusIconBuff[idx].SetAnchor("PartyWnd.PartyStatusWnd" $ idx, "TopRight",
    /// "TopLeft", -3, 5)</c>: the tray's own top-left sits 3 px inside the plate's right edge and 5 px down.
    /// </summary>
    const float NormalTrayOffsetX = -3f;
    const float NormalTrayOffsetY = 5f;

    /// <summary>PartyWndCompact.uc: same call with offsets <c>1, 3</c> — 1 px past the plate's right edge.</summary>
    const float CompactTrayOffsetX = 1f;
    const float CompactTrayOffsetY = 3f;

    /// <summary>
    /// PartyWnd.json authors <c>PlayerName</c> at <c>x = 8, width = -14</c> inside the row and
    /// <c>ClassIcon</c> at <c>x = 4, width = 11</c> (the icon covers x = 4..15). Retail PartyWnd.uc
    /// writes the name into that fixed box and the class texture overlaps it, so the first letters slid
    /// under the archetype icon. The name box starts after the icon instead; the right edge stays where
    /// the authored <c>x = 8, width = -14</c> put it (a 6 px trim).
    /// </summary>
    const float NameLeft = 18f;
    const float NameRightInset = 6f;

    /// <summary>PlayerPrefs key for <c>m_bShowSmallPartyWnd</c> (PartyWndOption "Small Party Window").</summary>
    const string SmallPartyPreferenceKey = "PartyWnd.ShowSmall";

    /// <summary>Retail sysstring ids of the btnBuff tooltip states.</summary>
    const int SysStringViewBuffs = 1496;
    const int SysStringViewDebuffs = 1497;
    const int SysStringDisableBuffDebuff = 1498;

    /// <summary>The roster as last received (object ids survive member updates).</summary>
    private readonly NetPartyMemberEntry[] _members = new NetPartyMemberEntry[MaxMembers];

    /// <summary>Per-member abnormal rows from PartySpelled, keyed by object id.</summary>
    private readonly Dictionary<int, List<EffectHolder>> _memberEffects = new Dictionary<int, List<EffectHolder>>();

    private int _memberCount;
    private int _leaderObjectId;

    /// <summary>PartyWnd.uc <c>m_CurBf</c>: 0 hidden, 1 buffs, 2 debuffs.</summary>
    private int _currentBuffMode;

    /// <summary>PartyWnd.uc <c>m_bShowSmallPartyWnd</c> (the confirmed option).</summary>
    private bool _showSmallParty;

    /// <summary>PartyWndOption.uc: the box state while the dialog is open, written by <c>okbtn</c>.</summary>
    private bool _pendingSmallParty;

    private PartyWndRows _rows;
    private PartyWndRows _compactRows;
    private VisualElement _normalHost;
    private VisualElement _compactHost;
    private VisualElement _optionHost;
    private VisualElement _optionCheck;
    private Button _normalBuffButton;
    private Button _compactBuffButton;
    private Button _compactToggleButton;
    private Button _optionOkButton;

    /// <summary>One bound member plate (the extracted <c>PartyStatusWndN</c> subtree).</summary>
    private sealed class MemberRow
    {
        public VisualElement Root;
        public Label Name;
        public VisualElement ClassIcon;
        public VisualElement LeaderIcon;
        public VisualElement CpBar;
        public VisualElement CpBarBg;
        public VisualElement HpBar;
        public VisualElement HpBarBg;
        public VisualElement MpBar;
        public VisualElement MpBarBg;
        public VisualElement BuffTray;
        public VisualElement DebuffTray;

        /// <summary>True for a PartyWndCompact row (10 px abnormal faces instead of 16 px).</summary>
        public bool IsCompact;
    }

    private sealed class PartyWndRows
    {
        public MemberRow[] Rows = new MemberRow[MaxMembers];
        public float RowHeight;
    }
}
