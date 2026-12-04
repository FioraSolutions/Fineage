using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PartyMemberListWindow : L2Window
{
    const string NormalLayoutName = "PartyWnd";
    const string CompactLayoutName = "PartyWndCompact";
    const string OptionLayoutName = "PartyWndOption";

    /// <summary>Interlude <c>l2ui.Control.CheckBox_Checked</c> — NCCheckBox's ticked frame.</summary>
    const string CheckedTexturePath = "Data/UI/Common/Interlude/Interlude_CheckBox_Checked";

    /// <summary>Interlude <c>l2ui.Control.CheckBox</c> — NCCheckBox's empty frame.</summary>
    const string UncheckedTexturePath = "Data/UI/Common/Interlude/Interlude_CheckBox";

    private readonly System.Collections.Generic.Dictionary<Button, TooltipManipulator> _tooltips =
        new System.Collections.Generic.Dictionary<Button, TooltipManipulator>();

    /// <summary>
    /// PartyWndCompact is a second Window in interface.xdat, not a child of PartyWnd: it needs its own host
    /// element cloned from its own UXML so the xdat controls land under it.
    /// </summary>
    private void BuildCompactHost(VisualElement root)
    {
        VisualTreeAsset compactAsset = LoadAsset("Data/UI/_Elements/Game/PartyWindowCompact");
        if (compactAsset == null)
        {
            Debug.LogError("[Party] PartyWindowCompact UXML missing — the small party window cannot exist.");
            return;
        }

        _compactHost = compactAsset.Instantiate()[0];
        _compactHost.name = CompactLayoutName;
        root.Add(_compactHost);
        InterludeWindowLayout.Apply(_compactHost, CompactLayoutName);
        _compactHost.style.display = DisplayStyle.None;
    }

    /// <summary>
    /// PartyWndOption (256×131 at 200,131): the "Small Party Window" modal the two option buttons raise.
    /// The xdat owns the plate, the title (sysstring 1487), the checkbox label (1488) and the OK button.
    /// </summary>
    private void BuildOptionWindow(VisualElement root)
    {
        var option = new VisualElement { name = OptionLayoutName };
        option.style.position = Position.Absolute;
        root.Add(option);
        InterludeWindowLayout.Apply(option, OptionLayoutName);
        _optionHost = option;

        VisualElement check = FindInHost(option, "ShowSmallPartyWndCheck");
        if (check == null)
        {
            Debug.LogError("[Party] PartyWndOption.ShowSmallPartyWndCheck missing after layout.");
        }
        else
        {
            // The extracted control is a label box 300 px wide; the toggle itself is the 16×16 square to
            // the left of the title, so it is carved out of the box as a child and the label stays text.
            Label label = check as Label;
            string title = label != null ? label.text : "";
            check.Clear();
            check.style.overflow = Overflow.Visible;

            var box = new VisualElement { name = "SmallPartyCheckBox" };
            box.style.position = Position.Absolute;
            box.style.left = 0f;
            box.style.top = 3f;
            box.style.width = 16f;
            box.style.height = 16f;
            box.pickingMode = PickingMode.Position;
            check.Add(box);
            _optionCheck = box;

            var text = new Label(title);
            text.name = "SmallPartyCheckLabel";
            text.style.position = Position.Absolute;
            text.style.left = 22f;
            text.style.top = 0f;
            text.style.height = 20f;
            text.style.unityTextAlign = TextAnchor.MiddleLeft;
            text.style.whiteSpace = WhiteSpace.NoWrap;
            text.pickingMode = PickingMode.Ignore;
            check.Add(text);

            // PartyWndOption.uc OnClickCheckBox: the box only flips its own visual state; the option is
            // written by okbtn (SetOptionBool), so the window swap happens on Confirm, not on the tick.
            check.RegisterCallback<ClickEvent>(_ => TogglePendingCheck());
        }

        Button ok = FindInHost(option, "okbtn") as Button;
        if (ok != null)
        {
            ok.AddManipulator(new ButtonClickSoundManipulator(ok));
            ok.RegisterCallback<ClickEvent>(_ => ConfirmOptionWindow());
            _optionOkButton = ok;
        }
        else
        {
            Debug.LogError("[Party] PartyWndOption.okbtn missing after layout — the dialog cannot be confirmed.");
        }

        option.style.display = DisplayStyle.None;
        SyncOptionCheck();
    }

    /// <summary>
    /// PartyWndOption.uc <c>ShowPartyWndOption</c>: both option buttons raise the same modal and the second
    /// press closes it. The dialog is anchored by <c>resize_parent0</c> to the first member plate's top
    /// right corner (5,5) — PartyWnd.uc / PartyWndCompact.uc <c>OnOpenPartyWndOption</c>.
    /// </summary>
    private void ToggleOptionWindow()
    {
        if (_optionHost == null)
            return;

        if (_optionHost.style.display == DisplayStyle.Flex)
        {
            CloseOptionWindow();
            return;
        }

        VisualElement host = _showSmallParty ? _compactHost : _normalHost;
        if (FindInHost(host, RowName(0)) == null)
        {
            Debug.LogError("[Party] PartyWndOption cannot anchor: the first member plate is missing.");
            return;
        }

        ApplyOptionAnchor(host);

        // PartyWndOption.uc OnShow: the check box is seeded from the stored client option.
        _pendingSmallParty = _showSmallParty;
        _optionHost.style.display = DisplayStyle.Flex;
        SyncOptionCheck();

        // The party plate may not have been laid out on the frame the dialog opens; re-anchor once the
        // layout pass has run so the dialog sits on the plate's top-right corner like the original.
        _optionHost.schedule.Execute(() =>
        {
            if (_optionHost.style.display == DisplayStyle.Flex)
                ApplyOptionAnchor(host);
        }).ExecuteLater(0);
    }

    private void CloseOptionWindow()
    {
        if (_optionHost == null)
            return;
        _optionHost.style.display = DisplayStyle.None;
    }

    /// <summary>
    /// PartyWndOption.uc <c>OnClickButton(okbtn)</c>: the ticked state is written to the client option and
    /// both windows re-run <c>ResizeWnd</c>, which is what actually swaps the big and the small form.
    /// </summary>
    private void ConfirmOptionWindow()
    {
        SetSmallPartyWindow(_pendingSmallParty);
        CloseOptionWindow();
    }

    /// <summary>PartyWndOption.uc <c>OnClickCheckBox</c>: only the box state changes until okbtn.</summary>
    private void TogglePendingCheck()
    {
        _pendingSmallParty = !_pendingSmallParty;
        SyncOptionCheck();
    }

    // ------------------------------------------------------------------------------------------
    // Roster
    // ------------------------------------------------------------------------------------------

    /// <summary>
    /// <see cref="NetOpcode.PartyMemberList"/>: the full roster. PartyWnd.uc rebuilds every row from it
    /// (that is the only place names and class icons come from) and the window is hidden at zero members.
    /// </summary>
    public void RefreshFromList(in NetPartyMemberList list)
    {
        if (!IsWindowBuilt)
            return;

        _leaderObjectId = list.LeaderObjectId;

        NetPartyMemberEntry[] members = list.Members ?? Array.Empty<NetPartyMemberEntry>();
        // Retail keeps one roster slot per member: the list order is the row order.
        _memberCount = Mathf.Min(members.Length, MaxMembers);
        for (int i = 0; i < MaxMembers; i++)
        {
            _members[i] = i < _memberCount ? members[i] : new NetPartyMemberEntry();
        }

        // Drop effect lists of members that left.
        List<int> stale = null;
        foreach (KeyValuePair<int, List<EffectHolder>> pair in _memberEffects)
        {
            if (!ContainsMember(pair.Key) && pair.Value.Count > 0)
                (stale ??= new List<int>()).Add(pair.Key);
        }
        if (stale != null)
        {
            for (int i = 0; i < stale.Count; i++)
                _memberEffects.Remove(stale[i]);
        }

        ApplyWindowState();
        RebuildAllRows();
    }

    /// <summary>
    /// <see cref="NetOpcode.PartyMemberUpdate"/> (Interlude PartySmallWindowUpdate): one member's level,
    /// class and CP/HP/MP. Retail applies it in place, without touching names or row order.
    /// </summary>
    public void ApplyMemberUpdate(in PartyMemberUpdateNetMsg msg)
    {
        if (!IsWindowBuilt || msg.ObjectId <= 0)
            return;

        int index = IndexOfMember(msg.ObjectId);
        if (index < 0)
            return;

        NetPartyMemberEntry entry = _members[index];
        entry.Level = msg.Level;
        entry.ClassId = msg.ClassId;
        entry.CurHp = msg.CurHp;
        entry.MaxHp = msg.MaxHp;
        entry.CurMp = msg.CurMp;
        entry.MaxMp = msg.MaxMp;
        entry.CurCp = msg.CurCp;
        entry.MaxCp = msg.MaxCp;
        _members[index] = entry;

        PaintRow(index);
    }

    /// <summary>
    /// <see cref="NetOpcode.PartySpelled"/>: one member's full abnormal list. PartyWnd.uc keeps two trays
    /// per row (<c>StatusIconBuff</c> / <c>StatusIconDebuff</c>) and fills them from skillgrp's debuff flag.
    /// </summary>
    public void ApplyMemberSpelled(int objectId, IReadOnlyList<EffectHolder> effects)
    {
        if (!IsWindowBuilt || objectId <= 0)
            return;

        var copy = new List<EffectHolder>();
        if (effects != null)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                EffectHolder effect = effects[i];
                if (effect != null && effect.Id > 0)
                    copy.Add(effect);
            }
        }

        _memberEffects[objectId] = copy;

        int index = IndexOfMember(objectId);
        if (index >= 0)
            RebuildAbnormalTray(index);
    }

    // ------------------------------------------------------------------------------------------
    // Row construction
    // ------------------------------------------------------------------------------------------

    private PartyWndRows BindRows(VisualElement host, string layoutName)
    {
        var rows = new PartyWndRows();
        if (host == null)
        {
            Debug.LogError("[Party] " + layoutName + " host missing — no member rows can be bound.");
            return rows;
        }

        rows.RowHeight = 0f;
        for (int i = 0; i < MaxMembers; i++)
        {
            string rowName = RowName(i);
            VisualElement rowRoot = FindInHost(host, rowName);
            if (rowRoot == null)
            {
                Debug.LogError(
                    "[Party] " + layoutName + "." + rowName + " missing after layout — that party slot cannot be shown.");
                continue;
            }

            // Every row family owns the same child names (PlayerName, ClassIcon, barHP, ...), so the
            // lookup has to be scoped to this row. A host-wide query returned row 0's control for all
            // seven rows, which is why a full party painted one name and the rest stayed empty.
            // The gauge track (barCP/barHP/barMP) is the BarCtrl box; InterludeWindowLayout nests the
            // coloured fill inside it as '<name>__fill', so the fill is the track's child and never a
            // direct child of the row (asking the row for barCP__fill returned null and the bars froze).
            VisualElement cpBarBg = FindChild(rowRoot, "barCP");
            VisualElement hpBarBg = FindChild(rowRoot, "barHP");
            VisualElement mpBarBg = FindChild(rowRoot, "barMP");
            var row = new MemberRow
            {
                Root = rowRoot,
                IsCompact = layoutName == CompactLayoutName,
                Name = FindChild(rowRoot, "PlayerName") as Label,
                ClassIcon = FindChild(rowRoot, "ClassIcon"),
                LeaderIcon = FindChild(rowRoot, "LeaderIcon"),
                CpBar = FindChild(cpBarBg, "barCP__fill"),
                CpBarBg = cpBarBg,
                HpBar = FindChild(hpBarBg, "barHP__fill"),
                HpBarBg = hpBarBg,
                MpBar = FindChild(mpBarBg, "barMP__fill"),
                MpBarBg = mpBarBg,
                BuffTray = FindChild(rowRoot, "StatusIconBuff"),
                DebuffTray = FindChild(rowRoot, "StatusIconDebuff")
            };

            // PartyWndCompact.uc has no PlayerName control at all (the small form is icon + three gauges),
            // so only the full form is required to have a name box.
            if (row.HpBar == null || row.MpBar == null || (!row.IsCompact && row.Name == null))
            {
                Debug.LogError(
                    "[Party] " + layoutName + "." + rowName + " is missing its name/gauge controls after layout; " +
                    "the extracted Interlude layout did not resolve.");
            }

            PrepareRow(row);
            int index = i;
            rowRoot.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0)
                    return;
                OnMemberClicked(index, evt.localPosition.x);
            });

            // Retail targets only on the primary button and assists on the secondary one; the assist path
            // needs an assist request that the zone does not implement yet, so it is logged rather than
            // silently dropped (ServerReminder: no silent fallbacks).
            rowRoot.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (evt.button != 1)
                    return;
                Debug.LogWarning("[Party] Right-click assist on a party member is not wired: the zone has no " +
                                 "assist request yet (PartyWnd.uc OnRButtonUp -> RequestAssist).");
            });

            rows.Rows[i] = row;
        }

        if (rows.Rows[0] != null)
            rows.RowHeight = rows.Rows[0].Root.resolvedStyle.height;

        return rows;
    }

    private static string RowName(int index) => "PartyStatusWnd" + index;

    /// <summary>
    /// Direct-child lookup by name. The party row families repeat their child names, so a descendant
    /// query from the host cannot address a row's own gauge; only the row is a valid scope. UI Toolkit's
    /// <c>Q(name)</c> takes a plain name, not a "Row/Child" path, so the old slash form silently fell
    /// back to the first match in the whole window.
    /// </summary>
    private static VisualElement FindChild(VisualElement parent, string name)
    {
        if (parent == null || string.IsNullOrEmpty(name))
            return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            VisualElement child = parent[i];
            if (child.name == name)
                return child;
        }

        return null;
    }

    private static VisualElement FindInHost(VisualElement host, string name)
    {
        if (host == null || string.IsNullOrEmpty(name))
            return null;

        VisualElement element = FindChild(host, name);
        return element ?? host.Q<VisualElement>(name);
    }

    private void PrepareRow(MemberRow row)
    {
        if (row.Name != null)
        {
            row.Name.pickingMode = PickingMode.Ignore;
            row.Name.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.Name.style.whiteSpace = WhiteSpace.NoWrap;
            if (!row.IsCompact)
            {
                // PartyWnd.json authors PlayerName at x = 8 in the row, but ClassIcon is authored at
                // x = 4 and is 11 px wide, so it covers x = 4..15 and retail's text starts after it.
                // Keep the box's right edge (width -14, the 8 px right inset) and move the left edge
                // to x = 18: the name no longer slides under the archetype icon.
                float rowWidth = row.Root.resolvedStyle.width;
                row.Name.style.left = NameLeft;
                if (!float.IsNaN(rowWidth) && rowWidth > 1f)
                    row.Name.style.width = rowWidth - NameLeft - NameRightInset;
            }
        }

        SetVisible(row.ClassIcon, false);
        SetVisible(row.LeaderIcon, false);
        SetVisible(row.BuffTray, false);
        SetVisible(row.DebuffTray, false);

        // InterludeWindowLayout clamps a plate to its authored 46 px (26 compact) box with overflow
        // Hidden. The trays are anchored on the plate's right edge and grow outside it (retail's
        // SetAnchor "TopRight"), so the plate has to let them out — otherwise every icon past x = 164
        // is clipped away and only the ones that fall back inside the plate were visible.
        // Re-applied in AnchorAbnormalTrays, because each layout pass resets it from the extract.
        if (row.Root != null)
            row.Root.style.overflow = Overflow.Visible;

        if (row.BuffTray != null)
        {
            row.BuffTray.style.overflow = Overflow.Visible;
            row.BuffTray.pickingMode = PickingMode.Ignore;
        }

        if (row.DebuffTray != null)
        {
            row.DebuffTray.style.overflow = Overflow.Visible;
            row.DebuffTray.pickingMode = PickingMode.Ignore;
        }

        AnchorAbnormalTrays(row);

        // InterludeWindowLayout re-applies every control's extracted rect on each host geometry pass, which
        // would put both trays back at the authored x = -3 / 5. Re-anchor after the plate is laid out again.
        if (row.Root != null)
        {
            MemberRow captured = row;
            row.Root.RegisterCallback<GeometryChangedEvent>(_ => AnchorAbnormalTrays(captured));
        }
    }

    /// <summary>
    /// PartyWnd.uc / PartyWndCompact.uc re-anchor both abnormal trays at runtime:
    /// <c>m_StatusIconBuff[idx].SetAnchor("PartyWnd.PartyStatusWnd" $ idx, "TopRight", "TopLeft", -3, 5)</c>
    /// (compact: <c>1, 3</c>). The xdat authors them at <c>x = -3, y = 5</c> TOP_LEFT inside the plate,
    /// which is only the pre-runtime position: without this call the icons pack on top of the name and
    /// the three gauges. Adding columns grows the tray to the right of the plate, as retail does.
    /// </summary>
    private static void AnchorAbnormalTrays(MemberRow row)
    {
        if (row.Root == null)
            return;

        // InterludeWindowLayout clamps a plate to its authored 46 px (26 compact) box with overflow Hidden.
        // The trays are anchored on the plate's right edge and grow outside it (retail's SetAnchor
        // "TopRight"), so the plate has to let them out — otherwise every icon past x = 164 is clipped away.
        // ApplyRect re-applies the extract's own overflow on each geometry pass, hence it is re-set here.
        row.Root.style.overflow = Overflow.Visible;

        float plateWidth = row.Root.resolvedStyle.width;
        if (float.IsNaN(plateWidth) || float.IsInfinity(plateWidth) || plateWidth <= 0f)
        {
            // Before the first geometry pass the plate has no resolved width; the extract's own numbers
            // are the only exact answer (PartyWnd 176-12, PartyWndCompact 59).
            plateWidth = row.IsCompact ? CompactPlateWidth : NormalPlateWidth;
        }

        float left = row.IsCompact ? plateWidth + CompactTrayOffsetX : plateWidth + NormalTrayOffsetX;
        float top = row.IsCompact ? CompactTrayOffsetY : NormalTrayOffsetY;

        if (row.BuffTray != null)
        {
            row.BuffTray.style.left = left;
            row.BuffTray.style.top = top;
        }

        if (row.DebuffTray != null)
        {
            row.DebuffTray.style.left = left;
            row.DebuffTray.style.top = top;
        }
    }

    // ------------------------------------------------------------------------------------------
    // Row painting
    // ------------------------------------------------------------------------------------------

    private void RebuildAllRows()
    {
        for (int i = 0; i < MaxMembers; i++)
            PaintRow(i);
    }

    private void PaintRow(int index)
    {
        if (index < 0 || index >= MaxMembers)
            return;

        MemberRow normal = _rows != null ? _rows.Rows[index] : null;
        MemberRow compact = _compactRows != null ? _compactRows.Rows[index] : null;
        bool hasMember = index < _memberCount;
        NetPartyMemberEntry entry = hasMember ? _members[index] : new NetPartyMemberEntry();

        PaintRow(normal, entry, hasMember);
        PaintRow(compact, entry, hasMember);

        if (hasMember)
            RebuildAbnormalTray(index);
    }

    private void PaintRow(MemberRow row, NetPartyMemberEntry entry, bool hasMember)
    {
        if (row == null)
            return;

        SetVisible(row.Root, hasMember);
        if (!hasMember)
            return;

        if (row.Name != null)
            row.Name.text = entry.Name ?? "";

        PaintClassIcon(row.ClassIcon, entry.ClassId);
        bool isLeader = entry.ObjectId != 0 && entry.ObjectId == _leaderObjectId;
        SetVisible(row.LeaderIcon, isLeader);
        if (isLeader)
            PlaceLeaderIcon(row);

        L2ResourceBarView.SetFill(row.CpBar, row.CpBarBg, Ratio(entry.CurCp, entry.MaxCp));
        L2ResourceBarView.SetFill(row.HpBar, row.HpBarBg, Ratio(entry.CurHp, entry.MaxHp));
        L2ResourceBarView.SetFill(row.MpBar, row.MpBarBg, Ratio(entry.CurMp, entry.MaxMp));
    }

    /// <summary>
    /// The xdat anchors <c>LeaderIcon</c> TOP_CENTER (a placeholder), and PartyWnd.uc puts the leader
    /// star right after <c>PlayerName</c> at runtime. The name is a variable-width string, so the
    /// position comes from the measured text — re-measuring once on the next frame because the font
    /// atlas may not be ready on the first paint.
    /// </summary>
    private void PlaceLeaderIcon(MemberRow row)
    {
        if (row.LeaderIcon == null || row.Name == null)
            return;

        float textWidth = MeasureNameWidth(row.Name);
        if (textWidth <= 0f)
        {
            row.LeaderIcon.schedule.Execute(() => PlaceLeaderIcon(row)).ExecuteLater(0);
            return;
        }

        // Star follows the name text with 1 px. The name box no longer starts at the authored x = 8 (see
        // PrepareRow: it starts after ClassIcon), so the left edge is read from the resolved name instead
        // of being hard-coded — otherwise the star would sit over the first letters.
        float nameLeft = row.Name.resolvedStyle.left;
        if (float.IsNaN(nameLeft) || !float.IsFinite(nameLeft))
            nameLeft = NameLeft;
        row.LeaderIcon.style.left = nameLeft + textWidth + 1f;
        row.LeaderIcon.style.top = 8f;
    }

    private static float MeasureNameWidth(Label name)
    {
        if (name == null || string.IsNullOrEmpty(name.text))
            return 0f;

        Vector2 size = name.MeasureTextSize(
            name.text,
            0f,
            VisualElement.MeasureMode.Undefined,
            0f,
            VisualElement.MeasureMode.Undefined);
        return size.x;
    }

    private static float Ratio(int value, int maxValue) =>
        maxValue > 0 ? Mathf.Clamp01((float)value / maxValue) : 0f;

    private static void SetVisible(VisualElement element, bool visible)
    {
        if (element != null)
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    /// <summary>
    /// PartyWnd.uc <c>GetClassIconName(ClassID)</c>: a family icon per archetype, with the <c>_3</c>
    /// third-profession variant and the <c>1_1</c> / <c>1_2</c> first-profession variants, resolved by the
    /// Interlude class tree (the same table the game server uses for ClassType2 / ClassLevel).
    /// </summary>
    private static void PaintClassIcon(VisualElement icon, int classId)
    {
        if (icon == null)
            return;

        string texture = InterludePartyClassIcon.Resolve(classId);
        if (string.IsNullOrEmpty(texture))
        {
            Debug.LogError(
                "[Party] GetClassIconName(" + classId + ") has no Interlude party style icon; " +
                "the row will show an empty class slot.");
            SetVisible(icon, false);
            return;
        }

        if (!L2SlotIconView.TrySetResourcesBackground(icon, texture))
        {
            Debug.LogError(
                "[Party] class icon texture '" + texture + "' for classId " + classId +
                " did not load — the row will show an empty class slot.");
            SetVisible(icon, false);
            return;
        }

        SetVisible(icon, true);
    }

    // ------------------------------------------------------------------------------------------
    // Abnormal trays
    // ------------------------------------------------------------------------------------------

    private void RebuildAbnormalTray(int index)
    {
        if (index < 0 || index >= MaxMembers)
            return;

        MemberRow normal = _rows != null ? _rows.Rows[index] : null;
        MemberRow compact = _compactRows != null ? _compactRows.Rows[index] : null;

        List<EffectHolder> effects = null;
        if (index < _memberCount)
            _memberEffects.TryGetValue(_members[index].ObjectId, out effects);

        RebuildTray(normal, effects);
        RebuildTray(compact, effects);
    }

    private void RebuildTray(MemberRow row, List<EffectHolder> effects)
    {
        if (row == null)
            return;

        bool showBuffs = _currentBuffMode == 1;
        bool showDebuffs = _currentBuffMode == 2;

        // PartyWnd.uc tiles 16 px faces in a 12-column grid; PartyWndCompact.uc uses 10 px faces.
        float size = row.IsCompact ? StatusIconSizeCompact : StatusIconSizeNormal;
        float step = size + 2f;

        FillTray(row.BuffTray, effects, wantDebuff: false, visible: showBuffs, size, step);
        FillTray(row.DebuffTray, effects, wantDebuff: true, visible: showDebuffs, size, step);
    }

    private void FillTray(
        VisualElement tray,
        List<EffectHolder> effects,
        bool wantDebuff,
        bool visible,
        float size,
        float step)
    {
        if (tray == null)
            return;

        tray.Clear();
        SetVisible(tray, visible);
        if (!visible || effects == null)
            return;

        int slot = 0;
        for (int i = 0; i < effects.Count; i++)
        {
            EffectHolder effect = effects[i];
            if (effect == null || effect.Id <= 0)
                continue;
            if (IsDebuff(effect.Id) != wantDebuff)
                continue;

            int column = slot % StatusIconMaxColumns;
            int row = slot / StatusIconMaxColumns;
            var icon = new VisualElement();
            icon.name = (wantDebuff ? "debuff-" : "buff-") + effect.Id;
            icon.AddToClassList("l2-abnormal-icon");
            icon.pickingMode = PickingMode.Ignore;
            icon.style.position = Position.Absolute;
            // The tray is anchored on the plate's right edge (see AnchorAbnormalTrays), so its own origin
            // is the first column: no extra inset, or every row gains a gap retail does not have.
            icon.style.left = column * step;
            icon.style.top = row * step;
            // PartyWnd.uc StatusIconCtrl is 16 px per face (the shared .l2-abnormal-icon class is the
            // 24 px buffer slot, so the min/max box has to be pinned too or the class wins).
            icon.style.width = size;
            icon.style.height = size;
            icon.style.minWidth = size;
            icon.style.minHeight = size;
            icon.style.maxWidth = size;
            icon.style.maxHeight = size;

            if (!TryPaintSkillIcon(icon, effect.Id))
            {
                Debug.LogError(
                    "[Party] abnormal skill id " + effect.Id + " has no icon (skillgrp/named icon missing) — " +
                    "the party tray would show an empty slot.");
                continue;
            }

            tray.Add(icon);
            slot++;
        }
    }

    /// <summary>Interlude skillgrp: <c>isDebuff</c> is the panel column that separates buffs from debuffs.</summary>
    private static bool IsDebuff(int skillId)
    {
        int level = AbnormalEffectTooltipBuilder.ResolveSkillLevel(skillId, 1);
        Skillgrp skill = TablePacketServices.SkillGrps != null
            ? TablePacketServices.SkillGrps.GetSkill(skillId, level)
            : null;
        return skill != null && skill.Debuff != 0;
    }

    private static bool TryPaintSkillIcon(VisualElement icon, int skillId)
    {
        int level = AbnormalEffectTooltipBuilder.ResolveSkillLevel(skillId, 1);
        Skillgrp skill = TablePacketServices.SkillGrps != null
            ? TablePacketServices.SkillGrps.GetSkill(skillId, level)
            : null;

        if (skill != null && L2SlotIconView.TrySetNamedIcon(icon, skill.Icon))
            return true;
        if (L2SlotIconView.TrySetNamedIcon(icon, "icon.skill" + skillId))
            return true;
        return L2SlotIconView.TrySetNamedIcon(icon, "skill" + skillId);
    }

    // ------------------------------------------------------------------------------------------
    // Buttons / window state
    // ------------------------------------------------------------------------------------------

    private void WireBuffButton(Button button)
    {
        if (button == null)
            return;

        button.AddManipulator(new ButtonClickSoundManipulator(button));
        button.RegisterCallback<ClickEvent>(_ => CycleBuffMode());

        var tooltip = new TooltipManipulator(button, BuffTooltipText());
        button.AddManipulator(tooltip);
        _tooltips[button] = tooltip;
    }

    private string BuffTooltipText()
    {
        string text = TablePacketServices.SysStrings != null
            ? TablePacketServices.SysStrings.Get(BuffTooltipSysString())
            : "";
        return string.IsNullOrEmpty(text) ? "" : text;
    }

    private int BuffTooltipSysString()
    {
        switch (_currentBuffMode)
        {
            case 1:
                return SysStringViewDebuffs;
            case 2:
                return SysStringDisableBuffDebuff;
            default:
                return SysStringViewBuffs;
        }
    }

    /// <summary>PartyWnd.uc <c>OnClickButton(btnBuff)</c>: hidden → buffs → debuffs → hidden.</summary>
    private void CycleBuffMode()
    {
        _currentBuffMode = (_currentBuffMode + 1) % 3;
        string text = BuffTooltipText();
        foreach (KeyValuePair<Button, TooltipManipulator> pair in _tooltips)
            pair.Value.SetText(text);
        for (int i = 0; i < _memberCount; i++)
            RebuildAbnormalTray(i);
    }

    /// <summary>PartyWnd.uc <c>OnLButtonDown</c> / PartyWndCompact.uc: X is inside the plate strip, and the
    /// row index is <c>(Y - window.top) / rowHeight</c>. Compact additionally drops anything left of the
    /// 30 px button rail.</summary>
    private void OnMemberClicked(int index, float localX)
    {
        if (index < 0 || index >= _memberCount)
            return;

        if (_showSmallParty && localX < CompactClickRail)
            return;

        int objectId = _members[index].ObjectId;
        if (objectId <= 0)
            return;

        if (!PartyTargetAssistServices.TrySelectPartyMember(objectId))
            Debug.LogWarning("[Party] Could not target party member objectId=" + objectId);
    }

    /// <summary>PartyWndCompact.uc <c>OnLButtonDown</c>: clicks left of x = 30 hit the buttons, not a member.</summary>
    const float CompactClickRail = 30f;

    /// <summary>
    /// PartyWnd.uc <c>ResizeWnd</c>: the window height is <c>46 × count</c> (26 × count compact) and only
    /// the first <c>m_CurCount</c> plates are shown; at zero members the window hides entirely.
    /// </summary>
    private void ApplyWindowState()
    {
        bool hasParty = _memberCount > 0;

        // PartyWnd and PartyWndCompact are two siblings in the HUD root: ResizeWnd shows exactly one of
        // them (the "SmallPartyWnd" client option) and hides the other, at zero members both disappear.
        bool small = _showSmallParty;
        if (_normalHost != null)
            _normalHost.style.display = hasParty && !small ? DisplayStyle.Flex : DisplayStyle.None;

        if (_compactHost != null)
            _compactHost.style.display = hasParty && small ? DisplayStyle.Flex : DisplayStyle.None;

        if (hasParty && !small)
            ApplyOptionAnchor(_normalHost);
        else if (hasParty)
            ApplyOptionAnchor(_compactHost);

        if (_windowEle != null)
        {
            if (hasParty && !_isWindowHidden)
                _mouseOverDetection?.Enable();
            else
                _mouseOverDetection?.Disable();
        }

        ApplyHostHeight(_rows, _normalHost, _memberCount);
        ApplyHostHeight(_compactRows, _compactHost, _memberCount);

        for (int i = 0; i < MaxMembers; i++)
        {
            bool used = i < _memberCount;
            if (_rows?.Rows[i] != null)
                SetVisible(_rows.Rows[i].Root, used);
            if (_compactRows?.Rows[i] != null)
                SetVisible(_compactRows.Rows[i].Root, used);
        }
    }

    private static void ApplyHostHeight(PartyWndRows rows, VisualElement host, int count)
    {
        if (rows == null || host == null)
            return;
        // Rows are stacked every RowHeight px from y = 0 inside the host (no title strip), so the
        // window's own height is exactly the stack of the used rows.
        float rowHeight = rows.RowHeight > 0f ? rows.RowHeight : DefaultRowHeight(host);
        host.style.height = rowHeight * Mathf.Max(0, count);
    }

    private static float DefaultRowHeight(VisualElement host) =>
        host != null && host.name == CompactLayoutName ? 26f : 46f;

    /// <summary>
    /// PartyWnd.uc / PartyWndCompact.uc <c>OnOpenPartyWndOption</c>: the dialog is re-anchored to the first
    /// member plate's top-right corner with a 5,5 offset, so it follows whichever form is on screen.
    /// </summary>
    private void ApplyOptionAnchor(VisualElement host)
    {
        if (_optionHost == null || host == null)
            return;

        VisualElement row0 = FindInHost(host, RowName(0));
        if (row0 == null)
            return;

        // The dialog is a sibling of the party window in the HUD root, so the plate's rect has to be taken
        // in root space (PartyWnd is placed at 0,84 and the plate starts at x = 12 inside it).
        UnityEngine.Rect plate = row0.worldBound;
        Vector2 origin = _optionHost.parent != null
            ? (Vector2)_optionHost.parent.WorldToLocal(plate.position)
            : (Vector2)plate.position;

        _optionHost.style.left = origin.x + plate.width + 5f;
        _optionHost.style.top = origin.y + 5f;
        _optionHost.style.right = StyleKeyword.Auto;
        _optionHost.style.bottom = StyleKeyword.Auto;
    }

    private void SetSmallPartyWindow(bool small)
    {
        _showSmallParty = small;
        _pendingSmallParty = small;
        PlayerPrefs.SetInt(SmallPartyPreferenceKey, _showSmallParty ? 1 : 0);
        PlayerPrefs.Save();
        SyncOptionCheck();
        ApplyWindowState();
    }

    private void ApplySmallPartyWindow(bool small)
    {
        _showSmallParty = small;
        SyncOptionCheck();
        ApplyWindowState();
    }

    private void SyncOptionCheck()
    {
        if (_optionCheck == null)
            return;

        // PartyWndOption.uc: the CheckBox swaps the client's 16×16 toggle art between the empty and the
        // ticked frame; the label next to it is the xdat title (sysstring 1488).
        Texture2D texture = Resources.Load<Texture2D>(_pendingSmallParty ? CheckedTexturePath : UncheckedTexturePath);
        if (texture == null)
        {
            Debug.LogError(
                "[Party] PartyWndOption checkbox texture '" +
                (_pendingSmallParty ? CheckedTexturePath : UncheckedTexturePath) + "' did not load.");
            return;
        }

        _optionCheck.style.backgroundImage = new StyleBackground(texture);
    }

    private int IndexOfMember(int objectId)
    {
        for (int i = 0; i < _memberCount; i++)
        {
            if (_members[i].ObjectId == objectId)
                return i;
        }
        return -1;
    }

    private bool ContainsMember(int objectId) => IndexOfMember(objectId) >= 0;
}
