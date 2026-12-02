using System;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>PetStatusWnd</c> (176×46, TOP_LEFT at 0,84 under StatusWnd): the summon window retail shows
/// while a pet / servitor is out. Name, HP, MP and the fatigue (servitor lifetime) bar sit on the SmallWnd
/// plate; <c>StatusIcon</c> is the abnormal tray toggled by <c>btnBuff</c>.
///
/// Packets (Mobius): <c>PetStatusShow</c> opens it, <c>PetInfo</c> / <c>PetStatusUpdate</c> fill it,
/// <c>PetDelete</c> closes it. On the Fineage wire that is <see cref="SummonInfoNetMsg"/> /
/// <see cref="SummonGoneNetMsg"/>; abnormal rows for the summon arrive as AbnormalStatusUpdate for its object id.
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

    /// <summary>Current summon object id (0 = nothing shown).</summary>
    private int _summonObjectId;

    private Label _petName;
    private VisualElement _hpBar;
    private VisualElement _hpBarBg;
    private VisualElement _mpBar;
    private VisualElement _mpBarBg;
    private VisualElement _fatigueBar;
    private VisualElement _fatigueBarBg;
    private VisualElement _statusIcon;
    private Button _buffButton;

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
}
