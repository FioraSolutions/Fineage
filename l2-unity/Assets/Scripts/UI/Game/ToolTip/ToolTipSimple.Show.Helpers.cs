using System;
using System.Collections;
using UnityEngine.UIElements;
using static L2Slot;
using System.Collections.Generic;
using UnityEngine;

public partial class ToolTipSimple : L2PopupWindow, IToolTips
{
    private void SetIdElement(VisualElement item, int position , int type)
    {
        item.name = position + "_"+ type.ToString();
    }

    private IEnumerator EndNewPosition(VisualElement ve)
    {
        ForceHide();
        yield return new WaitForEndOfFrame();
    }

    public IEnumerator AllHide()
    {
        ForceHide();
        yield return new WaitForEndOfFrame();
    }

    public void ForceHide()
    {
        StopBuffPanelHoverWatch();
        TooltipLifecycle.Unwatch(ForceHide);
        if (_windowEle != null)
            _windowEle.style.display = DisplayStyle.None;
        if (_selectShow != null && _showToolTip != null)
            _showToolTip.Hide(_selectShow);
        _selectShow = null;
        _visibleTemplate = null;
    }

    private IEnumerator StartNewPosition(VisualElement ve)
    {
        string[] ids = GetUniquePosition(ve);
        TemplateContainer template = SwitchToolTip(ids , false);
        if(template != null)
        {
            _windowEle.style.display = DisplayStyle.Flex;
            _contentInside.MarkDirtyRepaint();

            AddData(ids, template);
            int slotType = int.Parse(ids[1]);
            bool isBuffPanel = slotType == (int)SlotType.BuffPanel;
            bool isBelow = isBuffPanel ? false : GetForceBelow(ids);
            _selectShow = ve;
            TooltipLifecycle.WatchSource(ve, ForceHide);
            if (isBuffPanel)
            {
                int layoutFrames = 0;
                while (_contentInside != null
                       && _contentInside.worldBound.height == 0f
                       && layoutFrames < 60)
                {
                    layoutFrames++;
                    yield return null;
                }

                PositionBuffTooltip(ve);
                BeginBuffPanelHoverWatch(ids, ve);
                yield return null;
            }
            else if (_contentInside.worldBound.height != 0)
            {
                _showToolTip.Show(_selectShow , isBelow);
                yield return new WaitForEndOfFrame();
            }
        }
    }
}
