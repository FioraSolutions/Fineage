using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class SkillbarWindow : L2PopupWindow
{
    public const string PrefLeft = "fineage.ui.skillbar.left";
    public const string PrefTop = "fineage.ui.skillbar.top";
    public const string PrefMenuWidthMigrated = "fineage.ui.skillbar.menu_width_173_migrated";
    public const string PrefLocked = "fineage.ui.skillbar.locked";
    public const string PrefVertical = "fineage.ui.skillbar.vertical";
    public const string PrefExpandedCount = "fineage.ui.skillbar.expanded_count";

    [Inject] PlayerShortcuts _shortcuts;
    [Inject] PlayerInventory _inventory;

    private PlayerShortcuts Shortcuts => SkillbarPacketServices.Shortcuts;

    private bool _locked = false;
    // Intentional deviation from Interlude default (vertical): default horizontal as in current Fineage HUD.
    private bool _vertical = false;
    [SerializeField] private int _defaultSkillbarCount;
    [SerializeField] private int _expandedSkillbarCount;

    private List<Coroutine> _expandCoroutines;
    private List<Coroutine> _minimizeCoroutines;
    private VisualElement _skillbarContainerHorizontal;
    private VisualElement _skillbarContainerVertical;
    private VisualTreeAsset _skillbarHorizontalTemplate;
    private VisualTreeAsset _skillbarVerticalTemplate;
    private VisualTreeAsset _barSlotTemplate;
    private List<AbstractSkillbar> _skillbars;
    private static SkillbarWindow _instance;
    private CooldownAnimationService _cooldownAnimationService;

    private readonly Dictionary<(int type, int id), float> _cooldownEndTimes =
        new Dictionary<(int type, int id), float>();
    private readonly Dictionary<SkillbarSlot, Coroutine> _slotCooldownCoroutines =
        new Dictionary<SkillbarSlot, Coroutine>();

    /// <summary>Injectable clock for deterministic cooldown EditMode tests (defaults to realtimeSinceStartup).</summary>
    public Func<float> CooldownClock { get; set; } = () => Time.realtimeSinceStartup;

    public bool Locked { get { return _locked; } set { _locked = value; } }
    public bool Vertical { get { return _vertical; } set { _vertical = value; } }
    public int ExpandedSkillbarCount { get { return _expandedSkillbarCount; } }
    public VisualTreeAsset BarSlotTemplate { get { return _barSlotTemplate; } }
    public IReadOnlyList<AbstractSkillbar> Skillbars { get { return _skillbars; } }
    public bool IsReady => _skillbars != null && _skillbars.Count > 0 && _skillbars[0].BarSlots != null;

    [System.Obsolete("Use [Inject] or SkillbarPacketServices.Skillbar instead")]
    public static SkillbarWindow Instance { get { return _instance; } }
}
