using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillListWindow : L2PopupWindow
{
    void ResetSkillsPanelMountState()
    {
        if (_builderTabs != null)
            _builderTabs.EventSwitchOut -= OnSwitchEventOut;

        _builderTabs = new BuilderTabs();
        _skillsPanelRoot = null;
        _skillListTabsReady = false;
        _skillsPanelRootFaultLogged = false;
        _skillsPanelRootPermanentlyMissing = false;
        _loggedDeferReason = null;
    }

    VisualElement ResolveSkillsPanelRoot()
    {
        if (_skillsPanelRoot != null)
        {
            // EmbedInto reparents `content` out of the shell; EditMode hosts may exist without a panel briefly.
            if (_skillsPanelRoot.parent != null)
                return _skillsPanelRoot;

            _skillsPanelRoot = null;
        }

        return TryBindSkillsPanelRootFromWindowShell() ? _skillsPanelRoot : null;
    }

    bool TryBindSkillsPanelRootFromWindowShell()
    {
        if (_windowEle == null)
            return false;

        VisualElement found = _windowEle.Q<VisualElement>("content");
        if (found == null)
            return false;

        _skillsPanelRoot = found;
        return true;
    }

    void LogSkillsPanelRootFaultOnce(string phase)
    {
        if (_skillsPanelRootFaultLogged)
            return;

        _skillsPanelRootFaultLogged = true;
        _skillsPanelRootPermanentlyMissing = true;
        _pendingSkills = null;
        Debug.LogError(
            "[SkillList] " + phase +
            ": SkillListWindow.uxml control 'content' missing under this window shell — cannot refresh skill list layout.");
    }

    VisualElement QuerySkillsPanelElement(string name)
    {
        VisualElement panelRoot = ResolveSkillsPanelRoot();
        return panelRoot != null ? panelRoot.Q<VisualElement>(name) : null;
    }

    public SkillInstance GetSkillInstanceBySkillId(int skillId)
    {
        if (_allSkills == null)
            return null;

        _allSkills.TryGetValue(skillId, out var skill);
        return skill; 
    }

    public void ShowCooldown(int skillId, int reuseDelayMs)
    {
        if (reuseDelayMs <= 0)
            return;
        // The timeline is shared with the shortcut bar; record it even while the window is closed
        // so reopening the window shows the exact current sweep frame.
        SkillCooldownState.Begin(Shortcut.TYPE_SKILL, skillId, reuseDelayMs);
        RefreshCooldownOverlays();
    }

    /// <summary>Reuse cancelled or reset early: clears the sweep on the skill slot.</summary>
    public void CancelCooldown(int skillId)
    {
        SkillCooldownState.Cancel(Shortcut.TYPE_SKILL, skillId);
        RefreshCooldownOverlays();
    }

    /// <summary>Repaints every active-skill slot from the shared clock-driven reuse timeline.</summary>
    public void RefreshCooldownOverlays()
    {
        if (_supportActiveSkills == null)
            return;

        float now = SkillCooldownState.Now;
        _supportActiveSkills.ForEachSlot((skillId, slot) =>
        {
            if (slot == null)
                return;
            VisualElement reuse = slot.GetReuseElement();
            if (reuse == null)
                return;

            if (SkillCooldownState.TryGetProgress(Shortcut.TYPE_SKILL, skillId, now, out float progress))
            {
                _cooldownAnimationService.ApplyProgress(reuse, slot.GetRechargeMaskElement(), progress);
            }
            else if (reuse.style.display.value != DisplayStyle.None)
            {
                _cooldownAnimationService.ClearOverlay(reuse, slot.GetRechargeMaskElement());
            }
        });
    }

    void Update()
    {
        SkillCooldownState.PruneExpiredOncePerFrame();
        if (SkillCooldownState.ActiveCount > 0 || _cooldownOverlayWasActive)
            RefreshCooldownOverlays();
        _cooldownOverlayWasActive = SkillCooldownState.ActiveCount > 0;
    }

    bool EnsureSingletonOwnerForSkillListApply(string phase, int skillCount)
    {
        if (_instance == this && _allSkills != null)
            return true;

        string ownerLabel = DescribeSkillListSingletonOwner();
        Debug.LogError(
            "[SkillList] " + phase + ": apply rejected — '" + gameObject.name + "' (id=" + GetInstanceID() +
            ") is not the SkillListWindow singleton; skillCount=" + skillCount + ". Owner=" + ownerLabel + ".");
        return false;
    }

    static string DescribeSkillListSingletonOwner()
    {
        if (_instance == null)
            return "none";
        return "'" + _instance.gameObject.name + "' (id=" + _instance.GetInstanceID() + ")";
    }

    bool TryCopyInDictionry(List<SkillInstance> list, string phase)
    {
        if (_allSkills == null)
        {
            int count = list != null ? list.Count : 0;
            Debug.LogError(
                "[SkillList] " + phase + ": dictionary missing on '" + gameObject.name + "' (id=" + GetInstanceID() +
                "); skillCount=" + count + ". Owner=" + DescribeSkillListSingletonOwner() + ".");
            return false;
        }

        _allSkills = list.ToDictionary(si => si.SkillID);
        return true;
    }

    private void OnSwitchEventOut(ITab tab, bool isTrade)
    {
        var tabName = tab.GetTabName();
        var element = _builderTabs.GetActiveContent();
        switch (tabName)
        {
            case _activeName:
                _supportActiveSkills.GetOrCreateTab(element);
                FlushPendingSkillList("OnSwitchEventOut.Active");
                break;

            case _passiveName:
                _supportPassiveSkills.GetOrCreateTab(element);
                FlushPendingSkillList("OnSwitchEventOut.Passive");
                break;
        }


    }
}
