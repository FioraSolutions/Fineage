using UnityEngine.UIElements;

public partial class SkillbarMain : AbstractSkillbar
{
    private void HandleLockClick()
    {
        SkillbarPacketServices.Skillbar?.ToggleLockSkillBar();
    }

    /// <summary>
    /// Interlude ShortcutWnd semantics: visible <c>LockBtn</c> means locked (click to unlock);
    /// visible <c>UnlockBtn</c> means unlocked (click to lock).
    /// </summary>
    public void UpdateLockVisual(bool locked)
    {
        if (_lockButton != null)
            _lockButton.style.display = locked ? DisplayStyle.Flex : DisplayStyle.None;
        if (_unlockButton != null)
            _unlockButton.style.display = locked ? DisplayStyle.None : DisplayStyle.Flex;
    }

    public void ToggleLockSkillBar()
    {
        UpdateLockVisual(SkillbarPacketServices.Skillbar != null && SkillbarPacketServices.Skillbar.Locked);
    }

    private void HandleRotateClick()
    {
        SkillbarPacketServices.Skillbar?.ToggleRotate();
    }
}
