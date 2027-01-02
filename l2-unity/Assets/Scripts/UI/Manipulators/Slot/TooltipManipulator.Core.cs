using UnityEngine.UIElements;
using UnityEngine;

public partial class TooltipManipulator : PointerManipulator
{
    public TooltipManipulator(VisualElement target, string text)
    {
        this.target = target;
        _text = text;
    }

    protected override void RegisterCallbacksOnTarget()
    {
        target.RegisterCallback<PointerEnterEvent>(PointerInHandler);
        target.RegisterCallback<MouseOverEvent>(PointerOverHandler);
        target.RegisterCallback<PointerOutEvent>(PointerOutHandler);
    }

    protected override void UnregisterCallbacksFromTarget()
    {
        target.UnregisterCallback<PointerEnterEvent>(PointerInHandler);
        target.UnregisterCallback<MouseOverEvent>(PointerOverHandler);
        target.UnregisterCallback<PointerOutEvent>(PointerOutHandler);
    }

    protected virtual void OnPointerEnterTooltip(PointerEnterEvent evt) => ShowTooltip();

    protected void ShowTooltip()
    {
        if (target == null || _text.Length == 0)
            return;

        L2ToolTip tip = HudCorePacketServices.ToolTip;
        if (tip == null)
            return;

        if (!TooltipLifecycle.IsInteractable(target))
        {
            if (_tooltipShown)
            {
                tip.HideWindow(target);
                _tooltipShown = false;
            }
            _pointerOver = false;
            return;
        }

        if (_tooltipShown && tip.IsShowingFor(target))
            return;

        tip.UpdateTooltip(_text, target);
        _tooltipShown = true;
    }

    private void PointerInHandler(PointerEnterEvent evt) => OnPointerEnterTooltip(evt);
}
