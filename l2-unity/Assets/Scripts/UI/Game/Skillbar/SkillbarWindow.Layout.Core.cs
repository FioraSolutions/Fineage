using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillbarWindow
{
    private void InitializeSkillbars()
    {
        for (int x = 0; x < 2; x++)
        {
            for (int i = 0; i < PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT; i++)
            {
                bool horizontalBar = x == 0;
                var skillbar = CreateSkillbar(i, horizontalBar);
                StartCoroutine(BuildSkillbarWindow(skillbar, horizontalBar));
                _skillbars.Add(skillbar);
            }
        }
    }

    private AbstractSkillbar CreateSkillbar(int index, bool horizontalBar)
    {
        return index == 0 ?
            new SkillbarMain(_windowEle, index, index, horizontalBar) :
            new SkillbarMin(_windowEle, index, index, horizontalBar);
    }

    private IEnumerator BuildSkillbarWindow(AbstractSkillbar skillbar, bool horizontalBar)
    {
        var template = horizontalBar ? _skillbarHorizontalTemplate : _skillbarVerticalTemplate;
        var container = horizontalBar ? _skillbarContainerHorizontal : _skillbarContainerVertical;
        yield return skillbar.BuildWindow(template, container);
        if (IsReady)
            UpdateAllShortcuts();
    }

    public void AddSkillbar()
    {
        int maxExpanded = PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT - 1;
        if (_expandedSkillbarCount >= maxExpanded)
        {
            ResetSkillbar();
            return;
        }

        _expandedSkillbarCount++;
        bool atMax = _expandedSkillbarCount >= maxExpanded;

        for (int x = 0; x < 2; x++)
        {
            ((SkillbarMain)_skillbars[x * PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT]).UpdateExpandInput(atMax ? 1 : 0);
        }

        PersistExpandedCount();
        ExpandSkillbar();
        ApplyLayout();
    }

    public void ResetSkillbar()
    {
        _expandedSkillbarCount = 0;

        for (int x = 0; x < 2; x++)
        {
            ((SkillbarMain)_skillbars[x * PlayerShortcuts.MAXIMUM_SKILLBAR_COUNT]).UpdateExpandInput(0);
        }

        PersistExpandedCount();
        MinimizeSkillbar();
        ApplyLayout();
    }

    private void PersistExpandedCount()
    {
        PlayerPrefs.SetInt(PrefExpandedCount, _expandedSkillbarCount);
        PlayerPrefs.Save();
    }
}
