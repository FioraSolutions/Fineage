using UnityEngine;
using UnityEngine.UIElements;

public partial class TargetWindow
{
    /// <summary>Every Interlude pledge / alliance control from TargetStatusWnd (layout extract + UXML host).</summary>
    public static readonly string[] PledgeAllianceControlNames =
    {
        "txtPledge", "txtPledgeName", "txtAlliance", "txtPledgeAllianceName",
        "texPledgeCrest", "texPledgeAllianceCrest",
    };

    static readonly string[] RetailAlwaysHiddenControlNames =
    {
        "RankName", "barMP",
    };

    TargetKind _targetKind = TargetKind.None;
    TargetData _lastTargetData;

    readonly VisualElement[] _pledgeAllianceElements = new VisualElement[PledgeAllianceControlNames.Length];
    readonly bool[] _loggedMissingPledgeAlliance = new bool[PledgeAllianceControlNames.Length];
    readonly VisualElement[] _retailAlwaysHidden = new VisualElement[RetailAlwaysHiddenControlNames.Length];

    /// <summary>Used by <see cref="TargetWindowLayoutResolver"/> and EditMode tests.</summary>
    public static bool CanShowTargetAbnormals(TargetData targetData) => CanShowTargetEffects(targetData);

    /// <summary>Idempotent: sets every control group's display from <paramref name="layout"/>.</summary>
    void ApplyLayout(TargetWindowLayout layout)
    {
        if (_windowEle == null)
            return;

        ApplyRetailAlwaysHidden();

        for (int i = 0; i < PledgeAllianceControlNames.Length; i++)
        {
            bool show = PledgeAllianceVisible(PledgeAllianceControlNames[i], layout);
            string controlName = PledgeAllianceControlNames[i];
            VisualElement element = PledgeAllianceElement(i);
            if (element == null)
            {
                LogMissingPledgeAllianceControl(controlName, i);
                continue;
            }
            element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        if (!layout.ShowPledge && !layout.ShowAlliance)
            ClearPledgeAlliancePresentation();

        if (_expandButton != null)
            _expandButton.style.display = layout.ShowExpandButton ? DisplayStyle.Flex : DisplayStyle.None;

        if (_propertiesRow != null)
            _propertiesRow.style.display = layout.ShowMobProperties ? DisplayStyle.Flex : DisplayStyle.None;

        if (_effectsRow != null && !layout.ShowMobEffectIcons)
            _effectsRow.style.display = DisplayStyle.None;

        TooogleHide(!layout.ShowHealth);
    }

    static bool PledgeAllianceVisible(string controlName, TargetWindowLayout layout)
    {
        switch (controlName)
        {
            case "txtPledge":
            case "txtPledgeName":
                return layout.ShowPledge;
            case "txtAlliance":
            case "txtPledgeAllianceName":
                return layout.ShowAlliance;
            case "texPledgeCrest":
                return layout.ShowPledgeCrest;
            case "texPledgeAllianceCrest":
                return layout.ShowAllianceCrest;
            default:
                return false;
        }
    }

    void ApplyRetailAlwaysHidden()
    {
        for (int i = 0; i < RetailAlwaysHiddenControlNames.Length; i++)
        {
            VisualElement element = _retailAlwaysHidden[i];
            if (element == null && _windowEle != null)
            {
                element = _windowEle.Q<VisualElement>(RetailAlwaysHiddenControlNames[i]);
                if (element != null)
                    _retailAlwaysHidden[i] = element;
            }
            if (element != null && element.style.display != DisplayStyle.None)
                element.style.display = DisplayStyle.None;
        }
    }

    VisualElement PledgeAllianceElement(int index)
    {
        VisualElement element = _pledgeAllianceElements[index];
        if (element == null && _windowEle != null)
        {
            element = _windowEle.Q<VisualElement>(PledgeAllianceControlNames[index]);
            _pledgeAllianceElements[index] = element;
        }
        return element;
    }

    void LogMissingPledgeAllianceControl(string controlName, int index)
    {
        if (_loggedMissingPledgeAlliance[index])
            return;
        _loggedMissingPledgeAlliance[index] = true;
        Debug.LogError(
            "[TargetWindow] Missing pledge/alliance control '" + controlName +
            "' in '" + TargetWindowLayoutName + "'.");
    }

    void ClearPledgeAlliancePresentation()
    {
        _pledgeSignature = null;
        ClearLabelIfPresent("txtPledgeName");
        ClearLabelIfPresent("txtPledgeAllianceName");
    }

    void ClearLabelIfPresent(string name)
    {
        Label label = _windowEle?.Q<Label>(name);
        if (label == null)
            return;
        label.text = string.Empty;
    }

    bool PledgePanelOpen => (_targetKind == TargetKind.Self || _targetKind == TargetKind.Player) && _expanded;
}