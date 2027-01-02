using System;

using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class TargetWindow : L2Window
{
    protected override IEnumerator BuildWindow(VisualElement root) {
        InitWindow(root);
        if (_windowEle == null)
        {
            Debug.LogError("[TargetWindow] TargetWindow.uxml did not instantiate — the target HUD is missing.");
            yield break;
        }

        yield return new WaitForEndOfFrame();

        _windowEle.style.visibility = Visibility.Hidden;

        VisualElement rail = InterludeHudLeftFrameRail.PaintRootGutter(_windowEle, "TargetStatusWnd");
        if (rail == null)
        {
            Debug.LogError("[TargetWindow] Failed to attach shared left frame rail (InterludeSmallWndLeftRail).");
        }

        PlaceHostOnceAtExtractedSlot();
        LoadSavedTopLeft();
        RegisterLayoutGeometryHooks();

        yield return new WaitForEndOfFrame();

        ApplyScreenPosition();

        WireTargetWindowDragManipulator();

        Button closeBtnHandle = RequireButton("btnClose");
        if (closeBtnHandle != null)
        {
            closeBtnHandle.AddManipulator(new ButtonClickSoundManipulator(closeBtnHandle));
            closeBtnHandle.RegisterCallback<MouseUpEvent>(evt => {
                TargetPacketServices.Targets?.ClearTarget();
            });
        }

        _nameLabel = RequireLabel("UserName");
        _HPBarBG = RequireElement("barHP");
        _HPBar = RequireElement("barHP__fill");
        _effectsRow = RequireElement("EffectsRow");
        _propertiesRow = RequireElement("NpcInfo");
        if (_propertiesRow != null)
            _propertiesRow.pickingMode = PickingMode.Position;
        _expandButton = RequireButton("ExpandBtn");
        _clanRows = RequireElement("ClanRows");

        if (_expandButton != null)
        {
            _expandButton.AddManipulator(new ButtonClickSoundManipulator(_expandButton));
            _expandButton.RegisterCallback<MouseDownEvent>(OnExpandPressed, TrickleDown.TrickleDown);
            _expandButton.style.display = DisplayStyle.None;
        }

        ApplyLayout(TargetWindowLayoutResolver.Resolve(TargetKind.None, null, false, false));
        ApplyPledgeStaticLabels();
        EnsureTargetLocaleHook();
        RefreshPlateHeight();
    }

    VisualElement RequireElement(string elementName)
    {
        VisualElement element = _windowEle.Q<VisualElement>(elementName);
        if (element == null)
        {
            Debug.LogError("[TargetWindow] TargetWindow.uxml is missing element '" + elementName + "'.");
        }

        return element;
    }

    Label RequireLabel(string elementName)
    {
        Label label = _windowEle.Q<Label>(elementName);
        if (label == null)
        {
            Debug.LogError("[TargetWindow] TargetWindow.uxml is missing label '" + elementName + "'.");
        }

        return label;
    }

    Button RequireButton(string elementName)
    {
        Button button = _windowEle.Q<Button>(elementName);
        if (button == null)
        {
            Debug.LogError("[TargetWindow] TargetWindow.uxml is missing button '" + elementName + "'.");
        }

        return button;
    }

    static StyleColor StyleColorFromHex(string hex)
    {
        var style = new StyleColor();
        if (ColorUtility.TryParseHtmlString(hex, out Color color))
            style.value = color;
        return style;
    }

    /// <summary>Shared TargetStatusWnd UserName tint path (FixedUpdate + EditMode parity tests).</summary>
    internal static void ApplyUserNameLabelColor(Label nameLabel, TargetManager targets)
    {
        if (nameLabel == null || targets == null)
            return;
        nameLabel.style.color = StyleColorFromHex(targets.ResolveTargetDisplayNameHex());
    }

    private void FixedUpdate()
    {
        if(_windowEle == null) {
            return;
        }

        TargetManager targets = TargetPacketServices.Targets;
        if (targets != null && targets.HasTarget())
        {
            ShowWindow();

            TargetData targetData = targets.Target;
            if(_nameLabel != null) {
                _nameLabel.text = targetData.Identity.Name;
                ApplyUserNameLabelColor(_nameLabel, targets);
            }
            if (CombatTrace.Enabled)
                TraceTargetHp(targetData);
            if(_HPBarBG != null && _HPBar != null) {
                // Percentage fill: the 8x6 barHP strip stays exact at any plate width.
                L2ResourceBarView.SetFill(
                    _HPBar,
                    _HPBarBG,
                    PlayerResourceCaps.BarFillRatio(
                        targetData.Status.GetHp(),
                        targetData.Stats.MaxHp));

            }
            BindTarget(targetData);
            TickEffectTimers();
        } else {
            BindTarget(null);
            HideWindow();
        }
    }

    int _tracedHpTargetId = -1;
    double _tracedHp = double.NaN;

    // Combat trace: the moment the target window's HP gauge value changes (what the player sees drop).
    void TraceTargetHp(TargetData targetData)
    {
        int id = targetData.Identity != null ? targetData.Identity.Id : 0;
        double hp = targetData.Status != null ? targetData.Status.GetHp() : double.NaN;
        if (id == _tracedHpTargetId && hp.Equals(_tracedHp))
            return;
        bool retarget = id != _tracedHpTargetId;
        _tracedHpTargetId = id;
        _tracedHp = hp;
        // Gauge as drawn: the fill's resolved width against its background, so an empty-looking bar can be told
        // from an empty value (ratio) and from a layout that collapsed the fill (fillW 0 with ratio > 0).
        string gauge = _HPBar != null && _HPBarBG != null
            ? " fillW=" + _HPBar.resolvedStyle.width.ToString("F1") + " bgW=" + _HPBarBG.resolvedStyle.width.ToString("F1") +
              " fillDisplay=" + _HPBar.resolvedStyle.display + " bgDisplay=" + _HPBarBG.resolvedStyle.display +
              " hasFillTex=" + (_HPBar.resolvedStyle.backgroundImage.texture != null)
            : " gauge=missing";
        CombatTrace.Write(retarget ? "ui.target-sel" : "ui.target-hp", "tgt=" + id + " hp=" + hp.ToString("F0") +
            " max=" + (targetData.Stats != null ? targetData.Stats.MaxHp : 0) + gauge);
    }
}