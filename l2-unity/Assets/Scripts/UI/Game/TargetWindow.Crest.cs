using UnityEngine;
using UnityEngine.UIElements;

public partial class TargetWindow
{
    int _pledgeClanCrestId;
    int _pledgeAllyCrestId;

    public void RefreshPledgeCrestPresentation() => RefreshPledgeCrests();

    void RefreshPledgeCrests()
    {
        if (!PledgePanelOpen)
            return;

        ApplyCrestElement("texPledgeCrest", _pledgeClanCrestId > 0, L2InterludeCrestKind.Pledge, _pledgeClanCrestId);
        ApplyCrestElement("texPledgeAllianceCrest", _pledgeAllyCrestId > 0, L2InterludeCrestKind.Ally, _pledgeAllyCrestId);
    }

    void ApplyCrestElement(string controlName, bool show, int kind, int crestId)
    {
        VisualElement element = _windowEle?.Q<VisualElement>(controlName);
        if (element == null)
            return;

        if (!show)
        {
            element.style.backgroundImage = null;
            return;
        }

        L2InterludeCrestRegistry.EnsureRequested(
            kind == L2InterludeCrestKind.Pledge ? crestId : 0,
            kind == L2InterludeCrestKind.Ally ? crestId : 0);
        Texture2D tex = L2InterludeCrestRegistry.GetCachedTexture(kind, crestId);
        element.style.backgroundImage = tex != null ? new StyleBackground(tex) : null;
    }

    void BindPledgeCrestIds(TargetData targetData)
    {
        _pledgeClanCrestId = 0;
        _pledgeAllyCrestId = 0;
        if (targetData?.Identity == null)
            return;
        _pledgeClanCrestId = targetData.Identity.ClanCrestId;
        _pledgeAllyCrestId = targetData.Identity.AllyCrestId;
        L2InterludeCrestRegistry.EnsureRequested(_pledgeClanCrestId, _pledgeAllyCrestId);
    }
}