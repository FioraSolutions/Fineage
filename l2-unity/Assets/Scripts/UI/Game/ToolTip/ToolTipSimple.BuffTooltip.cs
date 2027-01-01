using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;

public partial class ToolTipSimple
{
    Coroutine _buffTooltipWatch;
    int _buffTrayPosition = -1;
    int _buffHoverSkillId = -1;
    TemplateContainer _buffTooltipTemplate;

    private TemplateContainer SwitchToAbnormalStatus()
    {
        if (_content == null || _windowTemplateAbnormal == null)
            return null;

        _content.Clear();
        var template = _windowTemplateAbnormal.CloneTree();
        _content.Add(template);
        _content.pickingMode = PickingMode.Ignore;
        if (_windowEle != null)
            _windowEle.pickingMode = PickingMode.Ignore;
        _contentInside = template.Q<VisualElement>(className: "content")
                         ?? template.Q<VisualElement>(className: AbnormalStatusTooltipBinder.AbnormalTooltipClass);
        if (_contentInside != null)
            _contentInside.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        return template;
    }

    private void BeginBuffPanelHoverWatch(string[] ids, VisualElement anchor)
    {
        StopBuffPanelHoverWatch();
        _buffTrayPosition = int.Parse(ids[0]);
        _buffHoverSkillId = -1;
        _buffTooltipTemplate = null;
        _buffTooltipWatch = StartCoroutine(WatchBuffPanelTooltip(ids, anchor));
    }

    private void StopBuffPanelHoverWatch()
    {
        if (_buffTooltipWatch != null)
        {
            StopCoroutine(_buffTooltipWatch);
            _buffTooltipWatch = null;
        }

        _buffTrayPosition = -1;
        _buffHoverSkillId = -1;
        _buffTooltipTemplate = null;
    }

    private IEnumerator WatchBuffPanelTooltip(string[] ids, VisualElement anchor)
    {
        var wait = new WaitForSecondsRealtime(0.25f);
        while (anchor != null && _selectShow == anchor && _windowEle != null
               && _windowEle.resolvedStyle.display == DisplayStyle.Flex)
        {
            SkillInstance cell = AuxiliaryGameUIPacketServices.Buffer.GetCellByPosition(_buffTrayPosition);
            if (cell == null || cell.SkillID <= 0)
            {
                ForceHide();
                yield break;
            }

            if (cell.SkillID != _buffHoverSkillId || _buffTooltipTemplate == null)
            {
                _buffHoverSkillId = cell.SkillID;
                TemplateContainer template = SwitchToolTip(ids, false);
                if (template == null)
                {
                    ForceHide();
                    yield break;
                }

                AddData(ids, template);
                _buffTooltipTemplate = template;
                _contentInside?.MarkDirtyRepaint();
                if (_contentInside != null && _contentInside.worldBound.height > 0f)
                    PositionBuffTooltip(anchor);
            }
            else
            {
                float remain = AuxiliaryGameUIPacketServices.Buffer.GetLeftTimeByPosition(_buffTrayPosition);
                AbnormalStatusTooltipBinder.UpdateRemainingSeconds(
                    _buffTooltipTemplate,
                    remain,
                    ResolveSysString,
                    SecondsSuffix);
            }

            if (_contentInside != null && _contentInside.worldBound.height > 0f)
                PositionBuffTooltip(anchor);

            yield return wait;
        }
    }

    private static string ResolveSysString(int id)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
            return "[" + id + "]";
        return table.Get(id);
    }

    private static string SecondsSuffix => "s";

    private void PositionBuffTooltip(VisualElement anchor)
    {
        if (anchor == null || _contentInside == null)
            return;

        float width = _contentInside.worldBound.width;
        float height = _contentInside.worldBound.height;
        if (height <= 0f || width <= 0f)
            return;

        Rect viewport = anchor.panel?.visualTree != null && anchor.panel.visualTree.worldBound.width > 0f
            ? anchor.panel.visualTree.worldBound
            : new Rect(0f, 0f, Screen.width, Screen.height);

        Vector2 pos = TooltipViewportLayout.ComputePosition(
            anchor.worldBound,
            new Vector2(width, height),
            viewport);

        _content.transform.position = pos;
        BringToFront();
    }
}