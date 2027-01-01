using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public abstract partial class AbstractSkillbar
{
    public AbstractSkillbar(VisualElement skillbarWindowElement, int skillbarIndex, int page, bool horizontalBar)
    {
        _skillbarIndex = skillbarIndex;
        _skillbarWindow = skillbarWindowElement;
        _page = NormalizePage(page);
        _horizontalBar = horizontalBar;
        _slotAnchors = new List<VisualElement>();
    }

    public IEnumerator BuildWindow(VisualTreeAsset template, VisualElement container)
    {
        InstantiateInto(template, container);
        yield return new WaitForEndOfFrame();
        BindBuiltElements();
    }

    /// <summary>Synchronous instantiation + binding for EditMode tests and deterministic setup.</summary>
    public void BuildImmediate(VisualTreeAsset template, VisualElement container)
    {
        InstantiateInto(template, container);
        BindBuiltElements();
    }

    private void InstantiateInto(VisualTreeAsset template, VisualElement container)
    {
        _windowEle = template.Instantiate()[0];
        container.Add(_windowEle);
    }

    private void BindBuiltElements()
    {
        VisualElement dragArea = _windowEle.Q<VisualElement>("DragArea");
        InterludeHudLeftFrameRail.WireDragHandle(
            dragArea,
            _skillbarWindow,
            GetType().Name,
            () => SkillbarPacketServices.Skillbar?.PersistPosition());

        _slotAnchors.Clear();
        for (int i = 1; i <= PlayerShortcuts.MAXIMUM_SHORTCUTS_PER_BAR; i++)
        {
            VisualElement anchor = _windowEle.Q<VisualElement>("SlotAnchor" + i);
            _slotAnchors.Add(anchor);
        }

        _nextPageButton = _windowEle.Q<Button>("NextBtn");
        _prevPageButton = _windowEle.Q<Button>("PrevBtn");
        _pageNumLabel = _windowEle.Q<Label>("PageNumTextBox");

        if (_nextPageButton != null)
        {
            _nextPageButton.AddManipulator(new ButtonClickSoundManipulator(_nextPageButton));
            _nextPageButton.RegisterCallback<ClickEvent>(_ => StepPage(+1));
        }

        if (_prevPageButton != null)
        {
            _prevPageButton.AddManipulator(new ButtonClickSoundManipulator(_prevPageButton));
            _prevPageButton.RegisterCallback<ClickEvent>(_ => StepPage(-1));
        }

        UpdatePageLabel();
        UpdateVisuals();
        ApplyHotkeyLabelVisibility();
        ResetShortcuts();
    }

    void ApplyHotkeyLabelVisibility()
    {
        if (_skillbarIndex == 0)
        {
            SkillbarHotkeyRowLabels.ApplyRowOneLabels(_windowEle, Application.platform, _horizontalBar);
            return;
        }

        for (int i = 1; i <= PlayerShortcuts.MAXIMUM_SHORTCUTS_PER_BAR; i++)
        {
            VisualElement fTex = _windowEle.Q("F" + i + "Tex");
            if (fTex != null)
                fTex.style.display = DisplayStyle.None;

            Label digit = _windowEle.Q<Label>("HotkeyDigitLabel" + i);
            if (digit != null)
                digit.style.display = DisplayStyle.None;
        }
    }

    public void StepPage(int delta)
    {
        int next = NormalizePage(_page + delta);
        SkillbarWindow sb = SkillbarPacketServices.Skillbar;
        if (sb != null)
            sb.OnPageChanged(SkillbarIndex, next);
        else
            ChangePage(next);
    }

    public static int NormalizePage(int page)
    {
        int m = page % PageCount;
        return m < 0 ? m + PageCount : m;
    }

    protected void UpdatePageLabel()
    {
        if (_pageNumLabel != null)
            _pageNumLabel.text = (_page + 1).ToString();
    }
}
