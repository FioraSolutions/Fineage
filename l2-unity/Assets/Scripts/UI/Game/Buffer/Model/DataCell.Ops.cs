using UnityEngine;
using UnityEngine.UIElements;

public partial class DataCell : L2Slot
{
    public void ShowCell(bool show)
    {
        // The border is the flex cell of the tray grid: hide it with the icon so empty cells take no
        // space and the tray wraps / grows only for visible buffs.
        if (_slotElement != null)
            _slotElement.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        if (show)
        {
            _element.style.display = DisplayStyle.Flex;
            _labelTemplate.style.display = DisplayStyle.Flex;
        }
        else
        {
            _element.style.display = DisplayStyle.None;
            _labelTemplate.style.display = DisplayStyle.None;
        }
        
    }

    public bool IsHideElements()
    {
        float opacity = _element.resolvedStyle.opacity;

        if (opacity >= 1 & _switchHide != true)
        {
            _switchHide = true;
            _switchShow = false;
            _durationSmooth = 0;
        }
        
        return _switchHide;
    }

    public bool IsShowElements()
    {
        if (_element.resolvedStyle.opacity <= 0.4f & _switchShow != true)
        {
            _switchShow = true;
            _switchHide = false;
            _durationSmooth = 0;
        }

        return _switchShow;
    }

    public void SetTimeDeltaTime(float deltatime)
    {
        _durationSmooth += deltatime;
    }

    public float GetSmoothTime()
    {
        return _durationSmooth;
    }

    public VisualElement GetElement()
    {
        return _element;
    }

    public int GetPosition()
    {
        return _position;
    }

    public void SetIcon(int skillId, int level)
    {
        if (_skill == null)
            _skill = TablePacketServices.SkillGrps.GetSkill(skillId, level);
        VisualElement foundChild = _element.Query<VisualElement>(name: "SlotBg").First();
        if (_skill == null)
        {
            Debug.LogError(
                "[Buffer] skillgrp missing skillId=" + skillId +
                " level=" + level +
                " (tray icon not painted)");
            return;
        }

        if (foundChild == null)
        {
            Debug.LogError(
                "[Buffer] SlotBg missing skillId=" + skillId +
                " level=" + level);
            return;
        }

        if (!L2SlotIconView.TrySetNamedIcon(foundChild, _skill.Icon))
        {
            Debug.LogError(
                "[Buffer] icon missing skillId=" + skillId +
                " level=" + level +
                " icon=" + (_skill.Icon ?? "<null>"));
        }
    }

    public float GetRemainingTime(float time)
    {
        float elapsedTime = time - _startTime;
        float timeEnd = _activeTime - elapsedTime;
        _lastRemaningTime = Mathf.Max(0, timeEnd);
        return _lastRemaningTime;
    }

    public float GetLastRemainingTime()
    {
        return _lastRemaningTime;
    }

    public void SetActiveTime(float activeTime)
    {
        _activeTime  = activeTime;
        _startTime = Time.time;
    }

    public int GetIntervalUse()
    {
        return Mathf.RoundToInt(_activeTime * _intervalUse);
    }

    private void RegisterLabelChange(Label label)
    {
        label.RegisterValueChangedCallback(evt =>
        {
            _label.text = evt.newValue;
            _labelShadow.text = evt.newValue;
        });
    }
}
