using UnityEngine.UIElements;

public partial class SkillbarMin : AbstractSkillbar
{
    public SkillbarMin(VisualElement skillbarWindowElement, int skillbarIndex, int page, bool horizontalBar)
        : base(skillbarWindowElement, skillbarIndex, page, horizontalBar)
    {
    }

    protected override void UpdateVisuals()
    {
        PaintInterludeHudChrome();

        VisualElement footer = _windowEle.Q<VisualElement>("Footer");
        if (footer != null) footer.style.display = DisplayStyle.None;

        VisualElement expandBtn = _windowEle.Q<VisualElement>("ExpandButton");
        if (expandBtn != null) expandBtn.style.display = DisplayStyle.None;

        VisualElement reduceBtn = _windowEle.Q<VisualElement>("ReduceButton");
        if (reduceBtn != null) reduceBtn.style.display = DisplayStyle.None;

        if (_horizontalBar)
            _windowEle.style.marginBottom = 0;
        else
            _windowEle.style.marginRight = 0;

        HideBar();
    }
}
