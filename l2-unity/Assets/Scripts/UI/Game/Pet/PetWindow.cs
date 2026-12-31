using System;
using System.Collections;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude pet / servitor control window (#2464). Retail opens it when the owner talks to (clicks again) its own
/// summoned pet or servitor: Mobius <c>PetAction</c> / <c>SummonAction</c> → <c>PetStatusShow</c>. Two xdat plates:
/// <c>PetWnd</c> (256×229, tabs Details / Action / Items, Name button) for a pet and <c>SummonedWnd</c>
/// (256×201, tabs Details / Action) for a servitor — see Interface.u PetWnd.uc / SummonedWnd.uc and
/// docs/ui-original/PetWnd.json / SummonedWnd.json. Both are laid out by <see cref="InterludeWindowLayout"/>
/// from the extracted layout and the original L2UI_CH3 textures.
///
/// Data: <see cref="SummonInfoNetMsg"/> (Mobius PetInfo / PetStatusUpdate) and <see cref="PetInventoryNetMsg"/>
/// (Mobius PetItemList). Commands: the Interlude action ids from ActionName (category 4 pet / 5 servitor) go out
/// through <see cref="InterludeRequestActionUse"/> exactly like the ActionWnd slots.
/// </summary>
public partial class PetWindow : L2PopupWindow
{
    const string PetLayout = "PetWnd";
    const string ServitorLayout = "SummonedWnd";

    /// <summary>PetWnd.uc NPET_SMALLBARSIZE / NPET_LARGEBARSIZE.</summary>
    const float SmallBarSize = 85f;
    const float LargeBarSize = 206f;
    /// <summary>SummonedWnd.uc NPET_SMALLBARSIZE.</summary>
    const float ServitorBarSize = 125f;
    const float BarHeight = 12f;

    /// <summary>ItemWindow cells in PetWnd / SummonedWnd xdat: 6 columns of 32 px icons.</summary>
    const int GridColumns = 6;
    const float GridCell = 34f;
    const float GridIcon = 32f;

    static readonly (string control, int sysstring)[] DetailHeads =
    {
        ("txtLvHead", 88),
        ("txtHeadPhysicalAttack", 94), ("txtHeadPhysicalDefense", 95), ("txtHeadHitRate", 96),
        ("txtHeadCriticalRate", 113), ("txtHeadPhysicalAttackSpeed", 111), ("txtHeadSoulShotCosume", 404),
        ("txtHeadMagicalAttack", 98), ("txtHeadMagicDefense", 99), ("txtHeadPhysicalAvoid", 97),
        ("txtHeadMovingSpeed", 432), ("txtHeadMagicCastingSpeed", 112), ("txtHeadSpiritShotConsume", 496),
    };

    private VisualElement _petPlate;
    private VisualElement _servitorPlate;
    private SummonInfoNetMsg _info;
    private PetInventoryNetMsg _inventory;
    private SummonInfoNetMsg _pendingInfo;
    private bool _pendingShow;
    private Action _availabilityChanged;
    private InterludeActionAvailabilityService _availabilityService;
    /// <summary>Summon kind and action ids currently stamped into the Action tab grid (skip rebuild when unchanged).</summary>
    private SummonKindNet _renderedKind = SummonKindNet.None;
    private int[] _renderedActionIds;
    private readonly Dictionary<VisualElement, string> _activeTab = new Dictionary<VisualElement, string>();

    /// <summary>L2UI_CH3.PetWnd.petinterface_tab1 — tray icon after minimize (retail PetWnd frame mini).</summary>
    const string MinimizedIconResource = "Data/UI/Pet/Interlude/Pet_Interlude_PetinterfaceTab1";

    /// <summary>Owner closed/minimized PetWnd/SummonedWnd; stay hidden until the next talk-to-summon (ShowForTalk).</summary>
    bool _controlWindowDismissedByUser;

    bool _minimizeIconRegistered;

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/PetWindow");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        if (_windowEle == null)
        {
            Debug.LogError("[PetWnd] host element missing — the pet control window cannot be built.");
            yield break;
        }

        _petPlate = BuildPlate(PetLayout);
        _servitorPlate = BuildPlate(ServitorLayout);
        yield return new WaitForEndOfFrame();

        BindPlate(_petPlate, PetLayout, true);
        BindPlate(_servitorPlate, ServitorLayout, false);

        _windowEle.AddManipulator(new DragManipulator(_windowEle, _windowEle));
        HideWindow();
        PetWindowPacketServices.Bind(this);

        _availabilityChanged = OnAvailabilityChanged;
        _availabilityService = ActionAvailabilityPacketServices.Availability;
        _availabilityService.Changed += _availabilityChanged;

        if (_pendingInfo != null)
        {
            SummonInfoNetMsg info = _pendingInfo;
            _pendingInfo = null;
            ApplyInfo(info);
        }
        if (_pendingShow)
        {
            _pendingShow = false;
            ShowForTalk();
        }
    }

    private VisualElement BuildPlate(string layout)
    {
        var plate = new VisualElement { name = layout };
        plate.style.position = Position.Absolute;
        plate.style.left = 0;
        plate.style.top = 0;
        _windowEle.Add(plate);
        if (!InterludeWindowLayout.ApplyAtOrigin(plate, layout))
            Debug.LogError("[PetWnd] \u0027" + layout + "\u0027 is missing from WindowLayouts.json — regenerate with tools/ui-extract/compile_window_layout.py.");
        WirePlateTitleChrome(plate, layout);
        return plate;
    }

    /// <summary>Wire close/minimize on each layout plate (PetWnd / SummonedWnd), not on PetWndHost.Q — the hidden plate would steal hits.</summary>
    void WirePlateTitleChrome(VisualElement plate, string layout)
    {
        if (plate == null)
            return;

        Button close = plate.Q<Button>(InterludeWindowTitleChrome.CloseButtonName);
        if (close == null)
        {
            Debug.LogError("[PetWnd] " + layout + " missing " + InterludeWindowTitleChrome.CloseButtonName + " after layout.");
            return;
        }

        close.AddManipulator(new ButtonClickSoundManipulator(close));
        close.clicked += DismissControlWindow;

        Button minimize = plate.Q<Button>(InterludeWindowTitleChrome.MinimizeButtonName);
        if (minimize == null)
        {
            Debug.LogError("[PetWnd] " + layout + " missing " + InterludeWindowTitleChrome.MinimizeButtonName + " after layout.");
            return;
        }

        if (!_minimizeIconRegistered)
        {
            if (Resources.Load<Texture2D>(MinimizedIconResource) == null)
                Debug.LogError("[PetWnd] missing minimized tray texture Resources/" + MinimizedIconResource);

            RegisterMinimizeToIcon(
                minimize,
                MinimizedIconResource,
                string.Empty,
                "PetWindowMinimized");
            minimize.clicked -= MinimizeToIcon;
            minimize.clicked += MinimizeControlWindow;
            _minimizeIconRegistered = true;
        }
        else
        {
            minimize.AddManipulator(new ButtonClickSoundManipulator(minimize));
            minimize.clicked += MinimizeControlWindow;
        }
    }

    void DismissControlWindow()
    {
        _controlWindowDismissedByUser = true;
        HideMinimizedIcon();
        HideWindow();
    }

    void MinimizeControlWindow()
    {
        _controlWindowDismissedByUser = true;
        MinimizeToIcon();
    }

    private bool IsPet => _info == null || _info.Kind != SummonKindNet.Servitor;
    private VisualElement ActivePlate => IsPet ? _petPlate : _servitorPlate;
    private string ActiveLayout => IsPet ? PetLayout : ServitorLayout;

    private void BindPlate(VisualElement plate, string layout, bool pet)
    {
        if (plate == null)
            return;

        foreach (var head in DetailHeads)
            SetText(plate, head.control, Sys(head.sysstring));

        string[] tabs = pet
            ? new[] { "PetWnd_Status", "PetWnd_Action", "PetWnd_Inventory" }
            : new[] { "SummonedWnd_Status", "SummonedWnd_Action" };
        int[] tabStrings = { 491, 492, 493 };
        for (int i = 0; i < tabs.Length; i++)
        {
            string target = tabs[i];
            var tab = plate.Q<Button>("TabCtrl_" + target);
            if (tab == null)
            {
                Debug.LogError("[PetWnd] " + layout + ".TabCtrl_" + target + " missing after layout.");
                continue;
            }
            tab.text = Sys(tabStrings[i]);
            tab.AddManipulator(new ButtonClickSoundManipulator(tab));
            tab.clicked += () => SelectTab(plate, layout, target);
        }

        if (pet)
        {
            var nameBtn = plate.Q<Button>("btnName");
            if (nameBtn != null)
            {
                nameBtn.text = Sys(497);
                // PetWnd.uc OnShowNameBtn: shown only while the server allows naming (event 1020). The Fineage wire
                // carries no such flag yet, so the button stays hidden instead of offering a rename that may be refused.
                nameBtn.style.display = DisplayStyle.None;
            }
        }

        _activeTab[plate] = tabs[0];
        SelectTab(plate, layout, tabs[0]);
    }

    private void SelectTab(VisualElement plate, string layout, string target)
    {
        _activeTab[plate] = target;
        string prefix = layout == PetLayout ? "PetWnd_" : "SummonedWnd_";
        foreach (string suffix in new[] { "Status", "Action", "Inventory" })
        {
            string name = prefix + suffix;
            VisualElement body = plate.Q<VisualElement>(name);
            if (body != null)
                body.style.display = name == target ? DisplayStyle.Flex : DisplayStyle.None;
            var tab = plate.Q<Button>("TabCtrl_" + name);
            if (tab != null)
                InterludeWindowLayout.SetPressed(tab, layout, "TabCtrl_" + name, name == target);
        }
    }

    private void OnDestroy()
    {
        if (_availabilityChanged != null && _availabilityService != null)
            _availabilityService.Changed -= _availabilityChanged;
        _availabilityChanged = null;
        _availabilityService = null;
    }

    private void OnAvailabilityChanged()
    {
        if (IsWindowBuilt)
            PaintActions();
    }

    /// <summary>Zone SummonInfo: keep the latest stats; repaint when the window is up, always sync action slots.</summary>
    public void ApplyInfo(SummonInfoNetMsg msg)
    {
        if (msg == null || msg.ObjectId <= 0)
            return;
        if (!IsWindowBuilt)
        {
            _pendingInfo = msg;
            return;
        }
        _info = msg;
        if (IsWindowVisible && !_controlWindowDismissedByUser)
            Paint();
        else
            PaintActions();
    }

    public void ApplyInventory(PetInventoryNetMsg msg)
    {
        if (msg == null)
            return;
        _inventory = msg;
        if (IsWindowBuilt && IsWindowVisible)
            PaintInventory();
    }

    /// <summary>Summon gone (PetDelete): clear action/inventory slots and close the control window.</summary>
    public void ApplyGone(SummonGoneNetMsg msg)
    {
        if (msg == null)
            return;
        if (_info != null && msg.ObjectId != 0 && msg.ObjectId != _info.ObjectId)
            return;
        _info = null;
        _inventory = null;
        _pendingShow = false;
        _controlWindowDismissedByUser = false;
        if (IsWindowBuilt)
        {
            ClearAllActions();
            ClearInventory();
            HideWindow();
        }
    }

    /// <summary>Session / character-change reset: drop cached summon info, clear slots, hide window.</summary>
    public void Reset()
    {
        _info = null;
        _pendingInfo = null;
        _inventory = null;
        _pendingShow = false;
        _controlWindowDismissedByUser = false;
        if (IsWindowBuilt)
        {
            ClearAllActions();
            ClearInventory();
            HideWindow();
        }
    }

    /// <summary>PetWnd.uc / SummonedWnd.uc HandlePetShow: fill from the current pet info, show and focus.</summary>
    public void ShowForTalk()
    {
        if (!IsWindowBuilt)
        {
            _pendingShow = true;
            return;
        }
        if (_info == null)
        {
            Debug.LogError("[PetWnd] talk to own summon but no SummonInfo has arrived — the pet control window has nothing to show.");
            return;
        }

        _controlWindowDismissedByUser = false;

        bool pet = IsPet;
        _petPlate.style.display = pet ? DisplayStyle.Flex : DisplayStyle.None;
        _servitorPlate.style.display = pet ? DisplayStyle.None : DisplayStyle.Flex;
        if (!InterludeWindowLayout.TryWindowSize(ActiveLayout, out float w, out float h))
            Debug.LogError("[PetWnd] no size for " + ActiveLayout + " in WindowLayouts.json.");
        else
        {
            _windowEle.style.width = w;
            _windowEle.style.height = h;
        }
        if (!InterludeWindowLayout.PlaceOnly(_windowEle, ActiveLayout))
            Debug.LogError("[PetWnd] no placement for " + ActiveLayout + " in WindowLayouts.json.");

        Label title = ActivePlate.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        if (title != null)
            title.text = Sys(pet ? 494 : 495);

        Paint();
        ShowWindow();
        _windowEle.BringToFront();
    }

    private void Paint()
    {
        VisualElement plate = ActivePlate;
        if (plate == null || _info == null)
            return;
        SummonInfoNetMsg m = _info;
        bool pet = IsPet;

        SetText(plate, "txtLvName", m.Level + " " + (m.Name ?? ""));
        SetText(plate, "txtHP", m.Hp + "/" + m.MaxHp);
        SetText(plate, "txtMP", m.Mp + "/" + m.MaxMp);
        float small = pet ? SmallBarSize : ServitorBarSize;
        SetBar(plate, "texHP", m.Hp, m.MaxHp, small);
        SetBar(plate, "texMP", m.Mp, m.MaxMp, small);

        if (pet)
        {
            float exp = ExpPercent(m);
            SetText(plate, "txtExp", exp.ToString("0.00") + "%");
            SetBar(plate, "texExp", exp, 100f, LargeBarSize);
            float food = Percent(m.Feed, m.MaxFeed);
            SetText(plate, "txtFatigue", food.ToString("0") + "%");
            SetBar(plate, "texFatigue", m.Feed, m.MaxFeed, LargeBarSize);
            float weight = Percent(m.Load, m.MaxLoad);
            SetText(plate, "txtWeight", weight.ToString("0") + "%");
            SetBar(plate, "texWeight", m.Load, m.MaxLoad, SmallBarSize);
            SetWeightTexture(plate, weight);
            // SP is not on the Fineage SummonInfo wire.
            SetText(plate, "txtSP", "");
        }

        SetText(plate, "txtPhysicalAttack", m.PAtk.ToString());
        SetText(plate, "txtPhysicalDefense", m.PDef.ToString());
        SetText(plate, "txtHitRate", m.Accuracy.ToString());
        SetText(plate, "txtCriticalRate", m.Critical.ToString());
        SetText(plate, "txtPhysicalAttackSpeed", m.PAtkSpd.ToString());
        SetText(plate, "txtMagicalAttack", m.MAtk.ToString());
        SetText(plate, "txtMagicDefense", m.MDef.ToString());
        SetText(plate, "txtPhysicalAvoid", m.Evasion.ToString());
        SetText(plate, "txtMovingSpeed", m.RunSpeed.ToString());
        SetText(plate, "txtMagicCastingSpeed", m.CastSpd.ToString());
        // Soulshot / spiritshot consumption is not on the Fineage SummonInfo wire.
        SetText(plate, "txtSoulShotCosume", "");
        SetText(plate, "txtSpiritShotConsume", "");

        PaintActions();
        if (pet)
            PaintInventory();
    }

    public static float Percent(float value, float max) => max > 0f ? Mathf.Clamp(100f * value / max, 0f, 100f) : 0f;

    public static float ExpPercent(SummonInfoNetMsg m)
    {
        if (m == null || m.ExpLevelEnd <= m.ExpLevelStart)
            return 0f;
        return Mathf.Clamp(100f * (m.Exp - m.ExpLevelStart) / (float)(m.ExpLevelEnd - m.ExpLevelStart), 0f, 100f);
    }

    /// <summary>PetWnd.uc Update*Bar: the bar texture is resized, NPET_*BARSIZE at full.</summary>
    private static void SetBar(VisualElement plate, string name, float value, float max, float fullSize)
    {
        VisualElement bar = plate.Q<VisualElement>(name);
        if (bar == null)
            return;
        float ratio = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        bar.style.width = Mathf.Round(fullSize * ratio);
        bar.style.height = BarHeight;
    }

    /// <summary>PetWnd.uc UpdateWeightBar: ps_weightbar1 ≤50%, 2 ≤66.66%, 3 ≤80%, 4 above.</summary>
    private static void SetWeightTexture(VisualElement plate, float percent)
    {
        VisualElement bar = plate.Q<VisualElement>("texWeight");
        if (bar == null)
            return;
        int level = percent <= 50f ? 1 : percent <= 66.66f ? 2 : percent <= 80f ? 3 : 4;
        Texture2D tex = Resources.Load<Texture2D>("Data/UI/Pet/Interlude/Pet_Interlude_PsWeightbar" + level);
        if (tex == null)
        {
            Debug.LogError("[PetWnd] missing texture Data/UI/Pet/Interlude/Pet_Interlude_PsWeightbar" + level);
            return;
        }
        bar.style.backgroundImage = new StyleBackground(tex);
    }

    /// <summary>
    /// Resolves the exact Interlude ActionName rows for the active pet or servitor (standing commands + template-bound
    /// special actions for this NPC id). Returns empty when no live summon is active.
    /// </summary>
    public static List<InterludeActionCatalog.Entry> ResolveActions(
        SummonInfoNetMsg info,
        InterludeActionAvailabilityService availability)
    {
        var result = new List<InterludeActionCatalog.Entry>();
        if (info == null || info.Dead || info.Kind == SummonKindNet.None)
            return result;

        InterludeActionSection section = info.Kind == SummonKindNet.Pet
            ? InterludeActionSection.Pet
            : InterludeActionSection.Summon;

        IReadOnlyList<InterludeActionCatalog.Entry> entries = InterludeActionCatalog.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            InterludeActionCatalog.Entry entry = entries[i];
            if (entry.Section != section)
                continue;
            if (!MatchesSummon(entry, info))
                continue;
            if (availability != null && !availability.IsAvailable(in entry))
                continue;
            result.Add(entry);
        }

        return result;
    }

    /// <summary>Action tab: Interlude pet (category 4) / servitor (category 5) commands plus the summon-template skills.</summary>
    private void PaintActions()
    {
        if (_info == null || _info.Dead)
        {
            ClearAllActions();
            return;
        }

        VisualElement plate = ActivePlate;
        VisualElement grid = plate != null ? plate.Q<VisualElement>(IsPet ? "PetActionWnd" : "SummonedActionWnd") : null;
        if (grid == null)
            return;

        List<InterludeActionCatalog.Entry> actions = ResolveActions(_info, ActionAvailabilityPacketServices.Availability);
        // SummonInfo arrives on every HP/MP change in combat. Rebuilding identical buttons between pointer down and
        // pointer up would drop the pressed button and lose the click, so keep the existing buttons when nothing changed.
        if (_renderedActionIds != null && _renderedKind == _info.Kind && SameRenderedActions(actions) &&
            RenderedButtonsPresent(grid, actions.Count))
            return;

        ClearAllActions();
        bool hasItemGridCells = grid.Q<VisualElement>(InterludeItemGrid.CellName(0)) != null;
        for (int i = 0; i < actions.Count; i++)
        {
            InterludeActionCatalog.Entry entry = actions[i];
            Button btn = MakeActionButton(entry);
            if (hasItemGridCells)
            {
                VisualElement cell = grid.Q<VisualElement>(InterludeItemGrid.CellName(i));
                if (cell == null)
                    break;
                cell.Add(btn);
            }
            else
            {
                grid.Add(btn);
            }
        }

        _renderedKind = _info.Kind;
        _renderedActionIds = new int[actions.Count];
        for (int i = 0; i < actions.Count; i++)
            _renderedActionIds[i] = actions[i].Id;
    }

    private bool SameRenderedActions(List<InterludeActionCatalog.Entry> actions)
    {
        if (_renderedActionIds.Length != actions.Count)
            return false;
        for (int i = 0; i < actions.Count; i++)
        {
            if (_renderedActionIds[i] != actions[i].Id)
                return false;
        }
        return true;
    }

    private static bool RenderedButtonsPresent(VisualElement grid, int count)
    {
        for (int i = 0; i < count; i++)
        {
            VisualElement slot = grid.Q<VisualElement>(InterludeItemGrid.CellName(i)) ?? grid;
            if (slot.Q<Button>() == null)
                return false;
        }
        return true;
    }

    private void ClearAllActions()
    {
        _renderedKind = SummonKindNet.None;
        _renderedActionIds = null;
        ClearActionGrid(_petPlate, "PetActionWnd");
        ClearActionGrid(_servitorPlate, "SummonedActionWnd");
    }

    private static void ClearActionGrid(VisualElement plate, string gridName)
    {
        VisualElement grid = plate != null ? plate.Q<VisualElement>(gridName) : null;
        if (grid == null)
            return;

        bool hasItemGridCells = grid.Q<VisualElement>(InterludeItemGrid.CellName(0)) != null;
        if (!hasItemGridCells)
        {
            grid.Clear();
            return;
        }

        for (int i = 0; i < grid.childCount; i++)
        {
            VisualElement cell = grid[i];
            cell.Clear();
            cell.tooltip = string.Empty;
            cell.userData = null;
        }
    }

    private void ClearInventory()
    {
        VisualElement grid = _petPlate != null ? _petPlate.Q<VisualElement>("PetInvenWnd") : null;
        if (grid != null)
            grid.Clear();
    }

    private static Button MakeActionButton(InterludeActionCatalog.Entry entry)
    {
        int actionId = entry.Id;
        string tip = string.IsNullOrEmpty(entry.Description)
            ? entry.CmdName
            : entry.CmdName + "\n" + entry.Description;
        var btn = new Button
        {
            name = "pet-action-" + actionId,
            text = string.Empty,
            userData = actionId,
            pickingMode = PickingMode.Position,
            tooltip = tip,
        };
        btn.style.position = Position.Absolute;
        btn.style.left = 0f;
        btn.style.top = 0f;
        btn.style.width = GridIcon;
        btn.style.height = GridIcon;
        btn.style.marginLeft = 0f;
        btn.style.marginRight = 0f;
        btn.style.marginTop = 0f;
        btn.style.marginBottom = 0f;
        btn.style.paddingLeft = 0f;
        btn.style.paddingRight = 0f;
        btn.style.paddingTop = 0f;
        btn.style.paddingBottom = 0f;
        btn.style.borderLeftWidth = 0f;
        btn.style.borderRightWidth = 0f;
        btn.style.borderTopWidth = 0f;
        btn.style.borderBottomWidth = 0f;
        btn.style.backgroundColor = Color.clear;

        if (InterludeActionIcons.TryResolveResourcesPath(actionId, out string resPath))
            L2SlotIconView.TrySetResourcesBackground(btn, resPath);

        btn.AddManipulator(new ButtonClickSoundManipulator(btn));
        // Runtime in-game tooltip (L2ToolTip via HudCorePacketServices), same manipulator the ActionWnd slots use.
        btn.AddManipulator(new TooltipManipulator(btn, tip));
        btn.clicked += () => InterludeRequestActionUse.TrySend(actionId, GameCtrl.IsHeld, false);
        return btn;
    }

    /// <summary>ActionName category2: {-2} / empty = every summon of the category, otherwise the template npc ids.</summary>
    public static bool MatchesSummon(InterludeActionCatalog.Entry entry, SummonInfoNetMsg info)
    {
        int[] t = entry.TemplateNpcIds;
        if (t == null || t.Length == 0)
            return true;
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i] == -2 || (info != null && t[i] == info.NpcId))
                return true;
        }
        return false;
    }

    private void PaintInventory()
    {
        VisualElement grid = _petPlate != null ? _petPlate.Q<VisualElement>("PetInvenWnd") : null;
        if (grid == null)
            return;
        grid.Clear();
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        if (_inventory == null || _inventory.Items == null)
            return;
        if (_info != null && _inventory.PetObjectId != 0 && _inventory.PetObjectId != _info.ObjectId)
            return;

        for (int i = 0; i < _inventory.Items.Length; i++)
        {
            PetItemNet item = _inventory.Items[i];
            if (item == null)
                continue;
            AbstractItem data = TablePacketServices.Items != null ? TablePacketServices.Items.GetItem(item.ItemId) : null;
            if (data == null)
                Debug.LogError("[PetWnd] pet inventory item id " + item.ItemId + " is missing from the item table.");
            VisualElement cell = MakeCell(i, data != null ? data.Icon : null, item.Count > 1 ? item.Count.ToString() : null);
            if (item.Equipped)
            {
                Texture2D mark = Resources.Load<Texture2D>("Data/UI/Pet/Interlude/Pet_Interlude_PetitemClick");
                if (mark != null)
                {
                    var overlay = new VisualElement { pickingMode = PickingMode.Ignore };
                    overlay.style.position = Position.Absolute;
                    overlay.style.left = 0; overlay.style.top = 0;
                    overlay.style.width = GridIcon; overlay.style.height = GridIcon;
                    overlay.style.backgroundImage = new StyleBackground(mark);
                    cell.Add(overlay);
                }
            }
            int objectId = item.ObjectId;
            // PetWnd.uc OnDBClickItem / OnRClickItem: RequestPetUseItem.
            cell.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 1 || (evt.button == 0 && evt.clickCount >= 2))
                {
                    PetWindowPacketServices.SendSummonCommand(SummonCommandKind.UseItem, objectId);
                    evt.StopPropagation();
                }
            });
            grid.Add(cell);
        }
    }

    private static VisualElement MakeCell(int index, string iconName, string count)
    {
        var cell = new VisualElement();
        cell.style.width = GridCell;
        cell.style.height = GridCell;
        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.style.position = Position.Absolute;
        icon.style.left = 1; icon.style.top = 1;
        icon.style.width = GridIcon; icon.style.height = GridIcon;
        if (!string.IsNullOrEmpty(iconName) && !L2SlotIconView.TrySetNamedIcon(icon, iconName))
            Debug.LogError("[PetWnd] icon \u0027" + iconName + "\u0027 not found.");
        cell.Add(icon);
        if (!string.IsNullOrEmpty(count))
        {
            var label = new Label(count) { pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.right = 1; label.style.bottom = 0;
            label.style.fontSize = 9;
            cell.Add(label);
        }
        return cell;
    }

    private static void SetText(VisualElement plate, string name, string text)
    {
        Label label = plate.Q<Label>(name);
        if (label != null)
            label.text = text ?? "";
    }

    private static string Sys(int id)
    {
        string s = TablePacketServices.SysStrings != null ? TablePacketServices.SysStrings.Get(id) : null;
        if (string.IsNullOrEmpty(s))
        {
            Debug.LogError("[PetWnd] sysstring " + id + " missing.");
            return "";
        }
        return s;
    }
}
