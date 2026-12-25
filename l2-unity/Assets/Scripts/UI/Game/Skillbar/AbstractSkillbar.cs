using System.Collections.Generic;
using UnityEngine.UIElements;

public abstract partial class AbstractSkillbar
{
    public const int PageCount = 10;

    protected VisualElement _windowEle;
    protected VisualElement _skillbarWindow;
    private int _skillbarIndex;
    protected int _page;
    protected bool _horizontalBar;
    protected List<VisualElement> _slotAnchors;
    protected List<SkillbarSlot> _barSlots;
    protected Button _nextPageButton;
    protected Button _prevPageButton;
    protected Label _pageNumLabel;

    public int Page { get { return _page; } }
    public int SkillbarIndex { get { return _skillbarIndex; } }
    public bool IsHorizontal { get { return _horizontalBar; } }
    public VisualElement RootElement { get { return _windowEle; } }
    public List<SkillbarSlot> BarSlots { get { return _barSlots; } }

    protected abstract void UpdateVisuals();
}
