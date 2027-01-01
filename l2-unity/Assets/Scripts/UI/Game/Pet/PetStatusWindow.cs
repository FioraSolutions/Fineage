using System;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The Interlude summon window. Retail has two plates for it, both 176×46 at TOP_LEFT 0,84 under StatusWnd:
/// <c>PetStatusWnd</c> for a pet (wolf / dragon / hatchling — the third gauge is <c>barFATIGUE</c>, the hunger
/// meter) and <c>SummonedStatusWnd</c> for a servitor (the third gauge is <c>progFATIGUE</c>, a ProgressCtrl
/// showing the lifetime left). <c>PetStatusWnd.uc OnShow</c> only accepts summon type 2 and
/// <c>SummonedStatusWnd.uc OnShow</c> only type 1, so the plate the client draws is decided by
/// <see cref="SummonInfoNetMsg.Kind"/>. Both carry <c>PetName</c>, <c>barHP</c>, <c>barMP</c>, <c>btnBuff</c> and
/// the <c>StatusIcon</c> abnormal tray; neither has CP or a class icon.
///
/// Packets (Mobius): <c>PetStatusShow</c> opens it, <c>PetInfo</c> / <c>PetStatusUpdate</c> fill it,
/// <c>SetSummonRemainTime</c> moves the servitor lifetime bar, <c>PetDelete</c> closes it. On the Fineage wire
/// that is <see cref="SummonInfoNetMsg"/> / <see cref="SummonGoneNetMsg"/>; abnormal rows for the summon arrive
/// as AbnormalStatusUpdate for its object id.
/// </summary>
public partial class PetStatusWindow : L2Window
{
    private static PetStatusWindow _instance;

    [Obsolete("Use [Inject] / PetStatusPacketServices instead")]
    public static PetStatusWindow Instance => _instance;

    /// <summary>Interlude script constant <c>NSTATUSICON_MAXCOL</c>: the tray is a 10-wide grid.</summary>
    const int StatusIconMaxColumns = 10;

    /// <summary>Retail <c>StatusIconCtrl</c> icon edge in PetStatusWnd.uc (<c>Info.Size = 16</c>).</summary>
    const float StatusIconSize = 16f;

    /// <summary>Retail status icon column step: 16 px face plus the tray's 2 px gutter.</summary>
    const float StatusIconStepX = 18f;

    /// <summary>Retail status icon row step.</summary>
    const float StatusIconStepY = 18f;

    /// <summary>interface.xdat PetStatusWnd.StatusIcon: TOP_RIGHT anchor on the plate, offset x = −3, y = 5.</summary>
    const float StatusTrayAnchorOffsetX = -3f;

    const float StatusTrayAnchorOffsetY = 5f;

    /// <summary>docs/ui-original/PetStatusWnd.json window width (176).</summary>
    const float PetStatusPlateWidth = 176f;

    /// <summary>
    /// The two xdat plates this window can draw. Retail binds one summon at a time: PetStatusWnd.uc OnShow
    /// accepts <c>GetIsPetOrSummoned() == 2</c> (pet) and SummonedStatusWnd.uc OnShow only <c>== 1</c>
    /// (servitor), and both sit at TOP_LEFT 0,84 — showing both at once would stack two plates on one slot.
    /// </summary>
    const string PetLayoutName = "PetStatusWnd";
    const string ServitorLayoutName = "SummonedStatusWnd";

    /// <summary>Current summon object id (0 = nothing shown).</summary>
    private int _summonObjectId;

    /// <summary>Summon kind of the plate currently up (None until the first SummonInfo).</summary>
    private SummonKindNet _summonKind = SummonKindNet.None;

    private Label _petName;
    private VisualElement _hpBar;
    private VisualElement _hpBarBg;
    private VisualElement _mpBar;
    private VisualElement _mpBarBg;
    private VisualElement _fatigueBar;
    private VisualElement _fatigueBarBg;
    private VisualElement _statusIcon;

    /// <summary>PetStatusWnd.uc <c>m_bBuff</c>: the abnormal tray starts hidden and btnBuff toggles it.</summary>
    private bool _showBuffs;

    /// <summary>Abnormal rows of the shown summon (skill id + value + seconds left).</summary>
    private System.Collections.Generic.List<EffectHolder> _effects =
        new System.Collections.Generic.List<EffectHolder>();

    private int _effectsSignature;

    /// <summary>
    /// SummonInfo can land before BuildWindow finishes cloning the UXML (the zone sends it right after the spawn).
    /// Keep the last one so the first frame already shows the real name and bars instead of an empty plate.
    /// </summary>
    private SummonInfoNetMsg _pendingInfo;

    /// <summary>
    /// One built plate (PetStatusWnd or SummonedStatusWnd). Both xdat windows reuse the child names, so each
    /// plate keeps its own element references and only the active one is wired into the window's fields.
    /// </summary>
    private sealed class BoundPlate
    {
        public VisualElement Root;
        public Label Name;
        public VisualElement HpBar;
        public VisualElement HpBarBg;
        public VisualElement MpBar;
        public VisualElement MpBarBg;
        public VisualElement FatigueBar;
        public VisualElement FatigueBarBg;
        public VisualElement StatusIcon;
    }

    private readonly System.Collections.Generic.Dictionary<string, BoundPlate> _boundPlates =
        new System.Collections.Generic.Dictionary<string, BoundPlate>();
}
