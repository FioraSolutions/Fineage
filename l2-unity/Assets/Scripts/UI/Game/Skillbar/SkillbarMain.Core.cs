using UnityEngine.UIElements;

public partial class SkillbarMain : AbstractSkillbar
{
    public SkillbarMain(VisualElement skillbarWindowElement, int skillbarIndex, int page, bool horizontalBar)
        : base(skillbarWindowElement, skillbarIndex, page, horizontalBar)
    {
    }

    protected override void UpdateVisuals()
    {
        PaintInterludeHudChrome();

        _expandButton = _windowEle.Q<Button>("ExpandButton");
        if (_expandButton != null)
        {
            _expandButton.AddManipulator(new ButtonClickSoundManipulator(_expandButton));
            _expandButton.RegisterCallback<ClickEvent>(_ => SkillbarPacketServices.Skillbar?.AddSkillbar());
        }

        _reduceButton = _windowEle.Q<Button>("ReduceButton");
        if (_reduceButton != null)
        {
            _reduceButton.AddManipulator(new ButtonClickSoundManipulator(_reduceButton));
            _reduceButton.RegisterCallback<ClickEvent>(_ => SkillbarPacketServices.Skillbar?.ResetSkillbar());
        }

        _rotateButton = _windowEle.Q<Button>("RotateBtn");
        if (_rotateButton != null)
        {
            _rotateButton.AddManipulator(new ButtonClickSoundManipulator(_rotateButton));
            _rotateButton.RegisterCallback<ClickEvent>(_ => HandleRotateClick());
        }

        _lockButton = _windowEle.Q<Button>("LockBtn");
        if (_lockButton != null)
        {
            _lockButton.AddManipulator(new ButtonClickSoundManipulator(_lockButton));
            _lockButton.RegisterCallback<ClickEvent>(_ => HandleLockClick());
        }

        _unlockButton = _windowEle.Q<Button>("UnlockBtn");
        if (_unlockButton != null)
        {
            _unlockButton.AddManipulator(new ButtonClickSoundManipulator(_unlockButton));
            _unlockButton.RegisterCallback<ClickEvent>(_ => HandleLockClick());
        }

        UpdateExpandInput(0);
        UpdateLockVisual(SkillbarPacketServices.Skillbar != null && SkillbarPacketServices.Skillbar.Locked);
    }

    public void UpdateExpandInput(int mode)
    {
        if (_expandButton == null || _reduceButton == null)
            return;

        if (mode == 0)
        {
            _reduceButton.style.display = DisplayStyle.None;
            _expandButton.style.display = DisplayStyle.Flex;
            return;
        }

        _reduceButton.style.display = DisplayStyle.Flex;
        _expandButton.style.display = DisplayStyle.None;
    }
}
