using System;
using System.Collections;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PetStatusWindow : L2Window
{
    const string LayoutName = "PetStatusWnd";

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
        // The Interlude window has no authored .uc layout body beyond its xdat controls, and the HUD chrome
        // (plate, gauges, name, abnormal tray) all comes from the extracted layout asset. The UXML is only the
        // empty host element, exactly like StatusWindow.
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/PetStatusWindow");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        if (_windowEle == null)
        {
            Debug.LogError("[Pet] PetStatusWnd host element missing — the summon window cannot be built.");
            yield break;
        }

        InterludeWindowLayout.Apply(_windowEle, LayoutName);

        yield return new WaitForEndOfFrame();

        _petName = (Label)GetElementById("PetName");
        _hpBarBg = GetElementById("barHP");
        _hpBar = GetElementById("barHP__fill");
        _mpBarBg = GetElementById("barMP");
        _mpBar = GetElementById("barMP__fill");
        _fatigueBarBg = GetElementById("barFATIGUE");
        _fatigueBar = GetElementById("barFATIGUE__fill");
        _statusIcon = GetElementById("StatusIcon");
        _buffButton = GetElementById("btnBuff") as Button;

        if (_hpBar == null || _mpBar == null || _fatigueBar == null)
        {
            Debug.LogError(
                "[Pet] PetStatusWnd gauges missing after layout (barHP/barMP/barFATIGUE): " +
                "the extracted Interlude layout or its textures did not resolve.");
        }

        if (_buffButton != null)
        {
            _buffButton.AddManipulator(new ButtonClickSoundManipulator(_buffButton));
            _buffButton.RegisterCallback<ClickEvent>(_ => ToggleBuffs());
        }

        if (_statusIcon != null)
        {
            // Retail hides the tray until btnBuff shows it (UpdateBuff(m_bBuff) starts false).
            _statusIcon.style.display = _showBuffs ? DisplayStyle.Flex : DisplayStyle.None;
            _statusIcon.pickingMode = PickingMode.Ignore;
        }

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
