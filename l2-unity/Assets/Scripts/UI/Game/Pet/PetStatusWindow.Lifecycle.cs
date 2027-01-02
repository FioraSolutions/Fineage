using System;
using System.Collections;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PetStatusWindow : L2Window
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            PetStatusPacketServices.Bind(this);
        }
        else if (_instance != this)
        {
            Destroy(this);
        }
    }

    protected override void LoadAssets()
    {
        // The Interlude windows have no authored .uc layout body beyond their xdat controls, and the HUD chrome
        // (plate, gauges, name, abnormal tray) all comes from the extracted layout asset. The UXML is only the
        // empty host element, exactly like StatusWindow.
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/PetStatusWindow");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        if (_windowEle == null)
        {
            Debug.LogError("[Pet] summon status host element missing — the summon window cannot be built.");
            yield break;
        }

        // Both plates are built up front, exactly like retail keeps PetStatusWnd and SummonedStatusWnd as two
        // sibling Windows in the same HUD slot: switching kind only flips which plate is visible, so an updated
        // SummonInfo never has to rebuild the xdat tree mid-fight.
        PlaceHostAtSummonSlot();
        ApplySummonHostSize();
        BuildPlate(_windowEle, PetLayoutName);
        BuildPlate(_windowEle, ServitorLayoutName);

        yield return new WaitForEndOfFrame();

        BindPlate(PetLayoutName, "barFATIGUE");
        BindPlate(ServitorLayoutName, "progFATIGUE");
        ApplyPlateVisibility();

        _windowEle.AddToClassList("pet-status-window");
        _windowEle.RegisterCallback<ClickEvent>(OnWindowClicked);

        DragManipulator drag = new DragManipulator(_windowEle, _windowEle);
        _windowEle.AddManipulator(drag);

        HideWindow();

        // The zone may have pushed SummonInfo while this window was still cloning its tree.
        if (_pendingInfo != null)
        {
            SummonInfoNetMsg pending = _pendingInfo;
            _pendingInfo = null;
            ApplyInfo(pending);
        }
    }

    /// <summary>
    /// Puts the outer host on the summon slot the xdat gives both plates (TOP_LEFT 0,84 — the first party row's
    /// position). Both pet and servitor windows use exactly that record, so it is read once from PetStatusWnd and
    /// a disagreement between the two is reported instead of silently drawing the wrong slot.
    /// </summary>
    /// <summary>PetStatusWnd / SummonedStatusWnd are 176×46 in interface.xdat — host must match, not grow with tray overflow.</summary>
    private void ApplySummonHostSize()
    {
        if (!InterludeWindowLayout.TryWindowSize(PetLayoutName, out float width, out float height))
        {
            Debug.LogError(
                "[Pet] " + PetLayoutName + " has no size in WindowLayouts.json — the summon status host cannot be sized.");
            return;
        }

        _windowEle.style.width = width;
        _windowEle.style.height = height;
    }

    /// <summary>
    /// docs/ui-original/PetStatusWnd.json <c>PetName</c> NameCtrl at x = 16, y = 6 (no ClassIcon on this plate).
    /// </summary>
    private static void ApplyNameCtrlLayout(string layoutName, Label name)
    {
        if (name == null)
            return;

        if (!InterludeWindowLayout.TryControlRect(layoutName, "PetName", out float x, out float y, out float w, out float h))
        {
            Debug.LogError(
                "[Pet] " + layoutName + ".PetName is missing from the extracted layout — the summon name cannot be placed.");
            return;
        }

        name.style.left = x;
        name.style.top = y;
        name.style.width = w;
        name.style.height = h;
        name.style.unityTextAlign = TextAnchor.MiddleLeft;
        name.style.whiteSpace = WhiteSpace.NoWrap;
        name.style.overflow = Overflow.Hidden;
    }

    /// <summary>interface.xdat StatusIconCtrl anchored outside the plate's right edge (PartyWnd abnormal trays use the same offsets).</summary>
    private static void AnchorStatusIconTray(VisualElement plate, VisualElement tray)
    {
        if (plate == null || tray == null)
            return;

        float plateWidth = plate.resolvedStyle.width;
        if (float.IsNaN(plateWidth) || !float.IsFinite(plateWidth) || plateWidth <= 0f)
            plateWidth = PetStatusPlateWidth;

        tray.style.position = Position.Absolute;
        tray.style.left = plateWidth + StatusTrayAnchorOffsetX;
        tray.style.top = StatusTrayAnchorOffsetY;
    }

    private void PlaceHostAtSummonSlot()
    {
        // Both plates are one xdat record each and both live at TOP_LEFT 0,84. If they ever disagree the host
        // would carry one slot and the other plate its own, so the mismatch is reported instead of guessed.
        bool known = InterludeWindowLayout.TryWindowPlacement(
            PetLayoutName, out string alignment, out float x, out float y);
        if (known &&
            InterludeWindowLayout.TryWindowPlacement(
                ServitorLayoutName, out string servitorAlignment, out float servitorX, out float servitorY) &&
            (servitorAlignment != alignment || !Mathf.Approximately(servitorX, x) || !Mathf.Approximately(servitorY, y)))
        {
            Debug.LogError(
                "[Pet] " + PetLayoutName + " sits at " + alignment + " " + x + "," + y + " but " +
                ServitorLayoutName + " at " + servitorAlignment + " " + servitorX + "," + servitorY +
                " — the two summon plates no longer share one slot.");
        }

        if (!InterludeWindowLayout.PlaceOnly(_windowEle, PetLayoutName))
        {
            Debug.LogError(
                "[Pet] " + PetLayoutName + " has no usable screen placement in the extracted layout; " +
                "the summon window cannot be put on its HUD slot.");
        }
    }

    /// <summary>
    /// Builds one xdat window as an absolute plate under the summon-window host. Retail has PetStatusWnd and
    /// SummonedStatusWnd as two independent 176×46 Windows at TOP_LEFT 0,84; each is laid out at the host's own
    /// origin (the host carries that slot) so switching kind is only a visibility flip.
    /// </summary>
    private void BuildPlate(VisualElement host, string layoutName)
    {
        var plate = new VisualElement { name = layoutName + "Plate" };
        host.Add(plate);

        if (!InterludeWindowLayout.ApplyAtOrigin(plate, layoutName))
        {
            Debug.LogError(
                "[Pet] '" + layoutName + "' is missing from the extracted Interlude layout " +
                "(WindowLayouts.json) — regenerate with tools/ui-extract/compile_window_layout.py.");
        }
    }

    /// <summary>
    /// Resolves the live elements of one plate. Both plates carry the same names (PetName, barHP, barMP,
    /// btnBuff, StatusIcon) and differ only in the third gauge, which is why the gauge name is a parameter.
    /// </summary>
    private void BindPlate(string layoutName, string fatigueControlName)
    {
        VisualElement plate = GetElementById(layoutName + "Plate");
        if (plate == null)
        {
            Debug.LogError(
                "[Pet] '" + layoutName + "' plate element vanished after layout.");
            return;
        }

        Label name = plate.Q<Label>("PetName");
        VisualElement hpBg = plate.Q<VisualElement>("barHP");
        VisualElement hp = hpBg != null ? hpBg.Q<VisualElement>("barHP__fill") : null;
        VisualElement mpBg = plate.Q<VisualElement>("barMP");
        VisualElement mp = mpBg != null ? mpBg.Q<VisualElement>("barMP__fill") : null;
        VisualElement fatigueBg = plate.Q<VisualElement>(fatigueControlName);
        VisualElement fatigue = fatigueBg != null
            ? fatigueBg.Q<VisualElement>(fatigueControlName + "__fill")
            : null;
        VisualElement statusIcon = plate.Q<VisualElement>("StatusIcon");
        var buff = plate.Q<Button>("btnBuff");

        if (name == null || hp == null || mp == null || fatigue == null)
        {
            Debug.LogError(
                "[Pet] " + layoutName + " gauges missing after layout (PetName/barHP/barMP/" +
                fatigueControlName + "): the extracted Interlude layout or its textures did not resolve.");
        }

        if (buff != null)
        {
            buff.AddManipulator(new ButtonClickSoundManipulator(buff));
            buff.RegisterCallback<ClickEvent>(_ => ToggleBuffs());
        }

        if (statusIcon != null)
        {
            // Retail hides the tray until btnBuff shows it (UpdateBuff(m_bBuff) starts false).
            statusIcon.style.display = _showBuffs ? DisplayStyle.Flex : DisplayStyle.None;
            statusIcon.style.overflow = Overflow.Visible;
            statusIcon.pickingMode = PickingMode.Ignore;
            AnchorStatusIconTray(plate, statusIcon);
            statusIcon.RegisterCallback<GeometryChangedEvent>(_ => AnchorStatusIconTray(plate, statusIcon));
        }

        if (plate != null)
            plate.style.overflow = Overflow.Visible;

        ApplyNameCtrlLayout(layoutName, name);
        InterludeHudNameStyle.Apply(name);

        _boundPlates[layoutName] = new BoundPlate
        {
            Root = plate,
            Name = name,
            HpBar = hp,
            HpBarBg = hpBg,
            MpBar = mp,
            MpBarBg = mpBg,
            FatigueBar = fatigue,
            FatigueBarBg = fatigueBg,
            StatusIcon = statusIcon
        };
    }

    /// <summary>The plate retail would draw for this summon kind: servitor → SummonedStatusWnd, pet → PetStatusWnd.</summary>
    private static string LayoutFor(SummonKindNet kind) =>
        kind == SummonKindNet.Servitor ? ServitorLayoutName : PetLayoutName;

    /// <summary>
    /// PetStatusWnd.uc / SummonedStatusWnd.uc OnShow: exactly one plate is up. An unknown kind is a wire
    /// contract break, so it is reported rather than silently drawing the pet plate.
    /// </summary>
    private void ApplyPlateVisibility()
    {
        BoundPlate active = null;
        if (_summonKind == SummonKindNet.Pet || _summonKind == SummonKindNet.Servitor)
            _boundPlates.TryGetValue(LayoutFor(_summonKind), out active);
        else if (_summonKind != SummonKindNet.None)
            Debug.LogError(
                "[Pet] SummonInfo carries unknown summon kind " + (byte)_summonKind +
                "; neither PetStatusWnd nor SummonedStatusWnd matches it.");

        foreach (var pair in _boundPlates)
            pair.Value.Root.style.display = pair.Value == active ? DisplayStyle.Flex : DisplayStyle.None;

        ActivatePlate(active);
    }

    /// <summary>Points the window-level gauge fields at the plate that is up.</summary>
    private void ActivatePlate(BoundPlate plate)
    {
        _petName = plate?.Name;
        _hpBar = plate?.HpBar;
        _hpBarBg = plate?.HpBarBg;
        _mpBar = plate?.MpBar;
        _mpBarBg = plate?.MpBarBg;
        _fatigueBar = plate?.FatigueBar;
        _fatigueBarBg = plate?.FatigueBarBg;
        _statusIcon = plate?.StatusIcon;
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    /// <summary>
    /// PetStatusWnd.uc <c>OnShow</c>: the client refuses to show the plate unless the summon data
    /// exists (<c>GetPetID() &gt; 0</c> and <c>GetIsPetOrSummoned() &lt;= 2</c>), otherwise it hides
    /// the window. The xdat authors PetStatusWnd at TOP_LEFT 0,84 — the exact slot of PartyWnd's first
    /// member plate — so a pet plate that shows up with no summon covers a party row.
    /// </summary>
    public override void ShowWindow()
    {
        if (_summonObjectId <= 0)
        {
            HideWindow();
            return;
        }

        base.ShowWindow();
    }

    /// <summary>
    /// Late bind for tests / re-attach: a rebuilt HUD host drops the component reference but the packet path still
    /// resolves through <see cref="PetStatusPacketServices"/>.
    /// </summary>
    internal void BindForRuntime()
    {
        _instance = this;
        PetStatusPacketServices.Bind(this);
    }

    /// <summary>
    /// PetStatusWnd.uc <c>OnLButtonDown</c>: clicking the plate (but not the frame edges under 13 px
    /// and past width − 10) sends <c>RequestAction(m_PetID)</c> — the summon becomes the target.
    /// </summary>
    private void OnWindowClicked(ClickEvent evt)
    {
        if (evt.button != 0 || _windowEle == null || _summonObjectId <= 0)
            return;

        Vector2 local = evt.localPosition;
        float width = _windowEle.resolvedStyle.width;
        if (local.x < 13f || local.x > width - 10f)
            return;

        TargetWindowPet();
        evt.StopPropagation();
    }

    private void TargetWindowPet()
    {
        TargetManager targets = TargetPacketServices.Targets;
        if (targets == null)
            return;

        World world = WorldApplyIncomingPacketServices.GameWorld;
        Entity entity = world != null ? world.GetEntityNoLockSync(_summonObjectId) : null;
        if (entity == null)
        {
            // The summon may leave view before its window drops; targeting is a no-op then, like retail.
            return;
        }

        targets.SetTarget(new ObjectData(entity.gameObject), "#ffffff");
    }

    private void ToggleBuffs()
    {
        _showBuffs = !_showBuffs;
        if (_statusIcon != null)
            _statusIcon.style.display = _showBuffs ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
