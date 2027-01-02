using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The Interlude journal tab body: QuestTreeWnd (Interface.u QuestTreeWnd.uc) laid out from the extracted xdat layout,
/// tree rows built exactly as AddQuestInfo, target writes as UpdateTargetInfo → <see cref="QuestTargetService.SetJournalTarget"/>.
/// The only quest journal view; it lives in the 5th MainWnd tab (CharacterInfoWindow QuestHost).
/// </summary>
public sealed class QuestTreeView : IDisposable
{
    const string Wnd = "QuestTreeWnd";
    const string TexRoot = "Data/UI/Quest/Interlude/";
    static readonly Color Gold = new Color32(176, 155, 121, 255);
    static readonly Color Grey = new Color32(140, 140, 140, 255);
    static readonly Color Title = new Color32(220, 220, 220, 255);

    readonly VisualElement _host;
    readonly ScrollView _tree;
    readonly Label _count;
    readonly VisualElement _check;
    readonly List<int> _expandedQuests = new();
    readonly HashSet<long> _expandedSteps = new();
    readonly Dictionary<int, int> _knownStepProg = new();
    readonly List<(Label label, string template, int itemId)> _itemCounts = new();
    readonly Dictionary<string, Texture2D> _textures = new();
    VisualElement _tooltip;
    PlayerInventory _hookedInventory;
    // xdat QuestTreeWnd.chkNpcPosBox: checked = true.
    bool _checked = true;
    int _pendingAbortQuestId;

    public QuestTreeView(VisualElement host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        if (!InterludeWindowLayout.ApplyAtOrigin(host, Wnd))
            throw new InvalidDataException($"[QuestTree] layout '{Wnd}' is missing from Data/UI/Interlude/WindowLayouts.json.");

        VisualElement treeHost = Control("MainTree");
        _tree = new ScrollView(ScrollViewMode.Vertical) { name = "QuestTreeScroll" };
        _tree.style.position = Position.Absolute;
        _tree.style.left = 0;
        _tree.style.top = 0;
        _tree.style.right = 0;
        _tree.style.bottom = 0;
        treeHost.Add(_tree);
        // Shared Interlude scrollbar (#2461); the TreeCtrl bar sits on the right edge in the original.
        _tree.AddToClassList("l2-scroll-view");
        _tree.verticalScrollerVisibility = ScrollerVisibility.Auto;
        _tree.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        VisualElement scrollContainer = _tree.Q(className: "unity-scroll-view__content-and-vertical-scroll-container");
        if (scrollContainer != null)
            scrollContainer.style.flexDirection = FlexDirection.Row;

        _count = Control("txtQuestNum") as Label ?? throw new InvalidDataException($"[QuestTree] {Wnd}.txtQuestNum is not a TextBox label.");
        if (Control("txt324") is Label caption)
            caption.text = Sys(324);

        if (Control("btnClose") is Button abort)
        {
            abort.text = Sys(385);
            abort.AddManipulator(new ButtonClickSoundManipulator(abort));
            abort.RegisterCallback<ClickEvent>(_ => OnAbortClicked());
        }
        else
        {
            throw new InvalidDataException($"[QuestTree] {Wnd}.btnClose is not a Button.");
        }

        _check = Control("chkNpcPosBox");
        _check.pickingMode = PickingMode.Position;
        _check.RegisterCallback<ClickEvent>(_ =>
        {
            _checked = !_checked;
            PaintCheck();
            UpdateTargetInfo();
        });
        PaintCheck();

        VisualElement tip = Control("QuestToolTip");
        tip.pickingMode = PickingMode.Position;
        tip.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(tip));
        tip.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());

        QuestJournalState.Changed += Rebuild;
        QuestJournalState.CurrentQuestSelected += OnSetCurrentId;
        FineageLocalization.LanguageChanged += OnLocaleChangedForQuestTree;
        _host.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForQuestTree;
        });
        ApplyQuestTreeStaticLabels();
        Rebuild();
    }

    void OnLocaleChangedForQuestTree()
    {
        if (_host.panel == null)
            return;
        ApplyQuestTreeStaticLabels();
    }

    void ApplyQuestTreeStaticLabels()
    {
        if (Control("txt324") is Label caption)
            caption.text = Sys(324);
        if (Control("btnClose") is Button abort)
            abort.text = Sys(385);
    }

    public void Dispose()
    {
        FineageLocalization.LanguageChanged -= OnLocaleChangedForQuestTree;
        QuestJournalState.Changed -= Rebuild;
        QuestJournalState.CurrentQuestSelected -= OnSetCurrentId;
        if (_hookedInventory != null)
            _hookedInventory.InventoryChanged -= UpdateItemCounts;
        _hookedInventory = null;
    }

    /// <summary>OnShow → QuestAPI.RequestQuestList.</summary>
    public void OnShow()
    {
        if (ZoneCommands.IsConnected)
            ZoneCommands.Send(new RequestQuestListCommand());
    }

    VisualElement Control(string name) =>
        _host.Q<VisualElement>(name) ?? throw new InvalidDataException($"[QuestTree] control {Wnd}.{name} was not created by the layout.");

    static string Sys(int id) =>
        TablePacketServices.SysStrings != null
            ? TablePacketServices.SysStrings.Get(id)
            : "[text " + id + "]";

    Texture2D Tex(string name)
    {
        if (_textures.TryGetValue(name, out Texture2D t))
            return t;
        t = Resources.Load<Texture2D>(TexRoot + name);
        if (t == null)
            throw new FileNotFoundException($"[QuestTree] texture Resources/{TexRoot}{name} is missing.");
        _textures[name] = t;
        return t;
    }

    void PaintCheck()
    {
        _check.Clear();
        var box = new VisualElement { name = "chkNpcPosBoxFrame", pickingMode = PickingMode.Ignore };
        box.style.width = 12;
        box.style.height = 12;
        Texture2D frame = Resources.Load<Texture2D>(_checked ? InterludeCheckBox.CheckedTexturePath : InterludeCheckBox.UncheckedTexturePath);
        if (frame == null)
            throw new FileNotFoundException($"[QuestTree] checkbox texture Resources/{(_checked ? InterludeCheckBox.CheckedTexturePath : InterludeCheckBox.UncheckedTexturePath)} is missing.");
        box.style.backgroundImage = new StyleBackground(frame);
        _check.style.flexDirection = FlexDirection.Row;
        _check.style.alignItems = Align.Center;
        _check.Add(box);
        // xdat chkNpcPosBox titleIndex 860 = "Location".
        Label label = TextAt(Sys(860), Title, 4, 0);
        label.name = "chkNpcPosBoxLabel";
        label.style.fontSize = 9;
        _check.Add(label);
    }

    // ---- tree (events 700/710/720) ----

    void Rebuild()
    {
        HookInventory();
        EnsureExpandedQuestForLocationIndicator();
        ReconcileExpansionOnJournalChange(QuestJournalState.Active);
        _tree.Clear();
        _itemCounts.Clear();
        IReadOnlyList<QuestInstance> active = QuestJournalState.Active;
        var present = new HashSet<int>();
        int questNum = 0;
        for (int i = 0; i < active.Count; i++)
        {
            QuestInstance quest = active[i];
            if (quest == null || quest.IsComplete())
                continue;
            present.Add(quest.QuestID);
            questNum++;
            AddQuest(quest);
        }

        _expandedQuests.RemoveAll(id => !present.Contains(id));
        _count.text = $"({questNum}/{QuestTreeJournal.MaxQuests})";
        UpdateItemCounts();
        UpdateTargetInfo();
    }

    /// <summary>Step expand/collapse runs only when StepProg changes for a quest, not on every tree rebuild.</summary>
    void ReconcileExpansionOnJournalChange(IReadOnlyList<QuestInstance> active)
    {
        var present = new HashSet<int>();
        for (int i = 0; i < active.Count; i++)
        {
            QuestInstance quest = active[i];
            if (quest == null || quest.IsComplete())
                continue;

            int questId = quest.QuestID;
            present.Add(questId);
            int stepProg = quest.StepProg;
            if (_knownStepProg.TryGetValue(questId, out int previous))
            {
                if (stepProg != previous)
                {
                    try
                    {
                        QuestTreeJournal.TryApplyStepProgressExpansion(
                            questId, previous, stepProg, _expandedQuests, _expandedSteps);
                    }
                    catch (ArgumentException ex)
                    {
                        Debug.LogError(ex.Message);
                    }
                }
            }

            _knownStepProg[questId] = stepProg;
        }

        var droppedQuests = new List<int>();
        foreach (KeyValuePair<int, int> entry in _knownStepProg)
        {
            if (!present.Contains(entry.Key))
                droppedQuests.Add(entry.Key);
        }

        for (int i = 0; i < droppedQuests.Count; i++)
        {
            int questId = droppedQuests[i];
            _knownStepProg.Remove(questId);
            QuestTreeJournal.ClearQuestExpansion(questId, _expandedQuests, _expandedSteps);
        }
    }

    void AddQuest(QuestInstance quest)
    {
        int questId = quest.QuestID;
        IReadOnlyList<int> steps = QuestTreeJournal.Steps(quest.StepProg, questId);
        QuestName first = Step(questId, 1);
        bool expanded = _expandedQuests.Contains(questId);

        var node = new VisualElement { name = "root." + questId };
        node.style.marginLeft = 3;
        node.style.marginTop = _tree.contentContainer.childCount == 0 ? 5 : 0;
        _tree.Add(node);

        var head = Row(node);
        if (expanded)
            AddExpandedBack(head);
        AddToggle(head, expanded ? "QuestWndMinusBtn" : "QuestWndPlusBtn", () => ToggleQuest(questId));
        AddText(head, first.Main_name, Title, 5, 2);
        (int icon1, int icon2) = QuestTreeJournal.TypeIcons(first.QuestType, questId);
        AddImage(head, "QuestWndInfoIcon_" + icon1, 11, 11, 5, 0);
        AddImage(head, "QuestWndInfoIcon_" + icon2, 11, 11, 5, 0);
        Row(node).Add(TextAt(QuestTreeJournal.LevelLine(first.LvlMin, first.LvlMax, Sys), Gold, 22, 0));
        Spacer(node, 7);

        if (!expanded)
            return;

        for (int i = 0; i < steps.Count; i++)
        {
            bool isLast = i == steps.Count - 1;
            // Engine rows: every step before the current one is reported Completed.
            AddStep(node, questId, Step(questId, steps[i]), completed: !isLast);
        }
    }

    void AddStep(VisualElement parent, int questId, QuestName step, bool completed)
    {
        long key = QuestTreeJournal.StepKey(questId, step.QuestProg);
        bool expanded = _expandedSteps.Contains(key);
        var node = new VisualElement { name = $"root.{questId}.{step.QuestProg}.{(completed ? 1 : 0)}" };
        node.style.marginLeft = 7;
        parent.Add(node);

        var head = Row(node);
        AddToggle(head, expanded ? "QuestWndUpBtn" : "QuestWndDownBtn", () =>
        {
            if (!_expandedSteps.Remove(key))
                _expandedSteps.Add(key);
            Rebuild();
        });
        AddText(head, step.ProgName, Title, 5, 0);
        if (!string.IsNullOrEmpty(step.EntityName))
            AddImage(head, "QuestWndInfoIcon_5", 11, 11, 5, 0);
        // "Complete" (sys898) needs IsShowableJournalQuest (FL2QuestData+0x24), a field not mapped to a questname column yet.
        Spacer(node, 5);

        if (!expanded)
            return;

        var desc = new VisualElement { name = "desc" };
        desc.style.marginLeft = 2;
        desc.style.width = 211;
        node.Add(desc);
        var text = TextAt(step.Description, Grey, 5, 0);
        text.style.whiteSpace = WhiteSpace.Normal;
        text.style.maxWidth = 206;
        desc.Add(text);

        IReadOnlyList<QuestStepItemCount> items = step.RequiredItemCounts;
        for (int i = 0; i < items.Count; i++)
            AddItem(desc, questId, step, items[i]);
        Spacer(desc, 9);
    }

    void AddItem(VisualElement desc, int questId, QuestName step, QuestStepItemCount item)
    {
        AbstractItem data = TablePacketServices.Items?.GetItem(item.ItemId)
            ?? throw new InvalidDataException($"[QuestTree] quest {questId} step {step.QuestProg}: item {item.ItemId} is not in the item tables.");
        string iconName = data.Icon;
        if (string.IsNullOrEmpty(iconName))
            return; // retail: GetItemTextureName empty → the item row is skipped

        Spacer(desc, 4);
        var row = Row(desc);
        row.style.height = 34;
        var outline = Image(Tex("menu_outline"), 34, 34);
        outline.style.marginLeft = 4;
        row.Add(outline);
        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.style.width = 32;
        icon.style.height = 32;
        icon.style.marginLeft = -33;
        icon.style.marginTop = 1;
        icon.style.backgroundImage = new StyleBackground(IconPacketServices.Icons.GetIcon(item.ItemId));
        row.Add(icon);

        var texts = new VisualElement();
        texts.style.marginLeft = 5;
        row.Add(texts);
        var name = TextAt(data.ItemName.Name, Gold, 0, 1);
        texts.Add(name);
        string template = QuestTreeJournal.ItemCountTemplate(item.Required, showCompleted: false, Sys);
        var count = TextAt(template, Title, 0, 0);
        texts.Add(count);
        _itemCounts.Add((count, template, item.ItemId));
    }

    QuestName Step(int questId, int level)
    {
        QuestName row = TablePacketServices.QuestNames?.GetQuestName(questId, level);
        if (row == null)
            throw new InvalidDataException($"[QuestTree] questname-e has no row quest {questId} step {level}.");
        return row;
    }

    void ToggleQuest(int questId)
    {
        if (!_expandedQuests.Remove(questId))
            _expandedQuests.Add(questId);
        Rebuild();
    }

    /// <summary>Event 730 SetCurrentID: expand root.&lt;id&gt; and its last step, then UpdateTargetInfo.</summary>
    void OnSetCurrentId(int questId)
    {
        if (questId <= 0)
            return;
        QuestInstance quest = Find(questId);
        if (quest != null)
        {
            IReadOnlyList<int> steps = QuestTreeJournal.Steps(quest.StepProg, questId);
            QuestTreeJournal.SetActiveStepExpanded(questId, steps, _expandedQuests, _expandedSteps);
            _knownStepProg[questId] = quest.StepProg;
        }

        Rebuild();
    }

    /// <summary>
    /// Retail UpdateTargetInfo needs an expanded quest node; when Location is on but nothing is expanded yet,
    /// expand the first incomplete active quest (common after the first real quest replaces a hidden tutorial).
    /// </summary>
    void EnsureExpandedQuestForLocationIndicator()
    {
        if (!_checked || FirstExpanded() != null)
            return;

        IReadOnlyList<QuestInstance> active = QuestJournalState.Active;
        for (int i = 0; i < active.Count; i++)
        {
            QuestInstance quest = active[i];
            if (quest == null || quest.IsComplete())
                continue;

            int questId = quest.QuestID;
            if (_expandedQuests.Contains(questId))
                return;

            IReadOnlyList<int> steps = QuestTreeJournal.Steps(quest.StepProg, questId);
            _expandedQuests.Add(questId);
            QuestTreeJournal.SetActiveStepExpanded(questId, steps, _expandedQuests, _expandedSteps);
            return;
        }
    }

    /// <summary>First expanded quest in tree order (TreeCtrl GetExpandedNode("root") first entry).</summary>
    QuestInstance FirstExpanded()
    {
        IReadOnlyList<QuestInstance> active = QuestJournalState.Active;
        for (int i = 0; i < active.Count; i++)
        {
            QuestInstance q = active[i];
            if (q != null && !q.IsComplete() && _expandedQuests.Contains(q.QuestID))
                return q;
        }

        return null;
    }

    static QuestInstance Find(int questId)
    {
        IReadOnlyList<QuestInstance> active = QuestJournalState.Active;
        for (int i = 0; i < active.Count; i++)
        {
            if (active[i] != null && active[i].QuestID == questId)
                return active[i];
        }

        return null;
    }

    /// <summary>UpdateTargetInfo: box off / nothing expanded → off; else the expanded quest's last step target.</summary>
    void UpdateTargetInfo()
    {
        QuestInstance quest = _checked ? FirstExpanded() : null;
        if (quest == null)
        {
            QuestTargetService.SetJournalTarget(null);
            return;
        }

        IReadOnlyList<int> steps = QuestTreeJournal.Steps(quest.StepProg, quest.QuestID);
        QuestTreeTargetInfo? info = QuestTreeJournal.Target(quest.QuestID, Step(quest.QuestID, steps[steps.Count - 1]));
        QuestTargetService.SetJournalTarget(info.HasValue
            ? new QuestTarget(info.Value.QuestId, info.Value.X, info.Value.Y, info.Value.Z, info.Value.ShowInRadar, info.Value.ShowArrow)
            : (QuestTarget?)null);
    }

    // ---- item counts (events 2600/2610) ----

    void HookInventory()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == _hookedInventory)
            return;
        if (_hookedInventory != null)
            _hookedInventory.InventoryChanged -= UpdateItemCounts;
        if (inv != null)
            inv.InventoryChanged += UpdateItemCounts;
        _hookedInventory = inv;
    }

    void UpdateItemCounts()
    {
        for (int i = 0; i < _itemCounts.Count; i++)
        {
            (Label label, string template, int itemId) = _itemCounts[i];
            label.text = QuestTreeJournal.ItemCountText(template, QuestJournalResolver.CountInBag(itemId));
        }
    }

    // ---- abort (btnClose → HandleQuestCancel, event 1710) ----

    void OnAbortClicked()
    {
        SystemMessageWindow dialog = SystemMessagePacketServices.Window
            ?? throw new InvalidOperationException("[QuestTree] SystemMessageWindow is not bound; abort dialog cannot open.");
        QuestInstance quest = FirstExpanded();
        if (quest == null)
        {
            dialog.ShowWindow(SystemMessage(1201));
            return;
        }

        _pendingAbortQuestId = quest.QuestID;
        dialog.OnButtonOk += ConfirmAbort;
        dialog.OnButtonClosed += CancelAbort;
        dialog.ShowWindowDialogYesOrNot(SystemMessage(182));
    }

    void ConfirmAbort()
    {
        int questId = _pendingAbortQuestId;
        CancelAbort();
        if (questId <= 0)
            return;
        ZoneCommands.Send(new RequestQuestAbortCommand(questId));
        QuestTargetService.SetJournalTarget(null);
        _expandedQuests.Remove(questId);
    }

    void CancelAbort()
    {
        _pendingAbortQuestId = 0;
        SystemMessageWindow dialog = SystemMessagePacketServices.Window;
        if (dialog == null)
            return;
        dialog.OnButtonOk -= ConfirmAbort;
        dialog.OnButtonClosed -= CancelAbort;
    }

    static string SystemMessage(int id) =>
        TablePacketServices.SystemMessages != null
            ? TablePacketServices.SystemMessages.GetSystemMessage(id).Message
            : "[text " + id + "]";

    // ---- tooltip (InitQuestTooltip: icons 1..5 with sysstrings 861..865) ----

    void ShowTooltip(VisualElement anchor)
    {
        HideTooltip();
        _tooltip = new VisualElement { name = "QuestToolTipPanel", pickingMode = PickingMode.Ignore };
        _tooltip.style.position = Position.Absolute;
        _tooltip.style.left = anchor.layout.xMax + 4;
        _tooltip.style.top = anchor.layout.yMin;
        _tooltip.style.backgroundColor = new Color(0f, 0f, 0f, 0.8f);
        _tooltip.style.paddingLeft = 6;
        _tooltip.style.paddingRight = 6;
        _tooltip.style.paddingTop = 4;
        _tooltip.style.paddingBottom = 4;
        for (int i = 1; i <= 5; i++)
        {
            var row = Row(_tooltip);
            if (i > 1)
                row.style.marginTop = 2;
            row.Add(Image(Tex("QuestWndInfoIcon_" + i), 16, 16));
            var text = TextAt(Sys(860 + i), Title, 5, 0);
            text.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(text);
        }

        _host.Add(_tooltip);
    }

    void HideTooltip()
    {
        _tooltip?.RemoveFromHierarchy();
        _tooltip = null;
    }

    // ---- TreeCtrl node items ----

    static VisualElement Row(VisualElement parent)
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.FlexStart;
        parent.Add(row);
        return row;
    }

    static void Spacer(VisualElement parent, int height)
    {
        var s = new VisualElement { pickingMode = PickingMode.Ignore };
        s.style.height = height;
        parent.Add(s);
    }

    static Label TextAt(string text, Color color, float offX, float offY)
    {
        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.style.color = color;
        label.style.fontSize = 9;
        label.style.marginLeft = offX;
        label.style.marginTop = offY;
        label.style.paddingLeft = 0;
        label.style.paddingRight = 0;
        label.style.paddingTop = 0;
        label.style.paddingBottom = 0;
        return label;
    }

    static void AddText(VisualElement row, string text, Color color, float offX, float offY) => row.Add(TextAt(text, color, offX, offY));

    static VisualElement Image(Texture2D tex, float w, float h)
    {
        var img = new VisualElement { pickingMode = PickingMode.Ignore };
        img.style.width = w;
        img.style.height = h;
        img.style.flexShrink = 0;
        img.style.backgroundImage = new StyleBackground(tex);
        return img;
    }

    void AddImage(VisualElement row, string tex, float w, float h, float offX, float offY)
    {
        var img = Image(Tex(tex), w, h);
        img.style.marginLeft = offX;
        img.style.marginTop = offY;
        row.Add(img);
    }

    void AddToggle(VisualElement row, string tex, Action onClick)
    {
        var btn = Image(Tex(tex), 14, 14);
        btn.pickingMode = PickingMode.Position;
        btn.RegisterCallback<PointerEnterEvent>(_ => btn.style.backgroundImage = new StyleBackground(Tex(tex + "_over")));
        btn.RegisterCallback<PointerLeaveEvent>(_ => btn.style.backgroundImage = new StyleBackground(Tex(tex)));
        btn.RegisterCallback<ClickEvent>(_ => onClick());
        row.Add(btn);
    }

    /// <summary>Expanded quest node background: TextSelect (16 px left cap) + TextSelect2 (rest), 13 px high at offY 1.</summary>
    void AddExpandedBack(VisualElement head)
    {
        head.style.position = Position.Relative;
        var left = Image(Tex("TextSelect"), 16, 13);
        left.style.position = Position.Absolute;
        left.style.left = 0;
        left.style.top = 1;
        head.Add(left);
        var right = Image(Tex("TextSelect2"), 0, 13);
        right.style.position = Position.Absolute;
        right.style.left = 16;
        right.style.right = 0;
        right.style.top = 1;
        right.style.width = StyleKeyword.Auto;
        head.Add(right);
    }
}
