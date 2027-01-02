using UnityEngine.UIElements;

public partial class ToolTipSimple
{
    static bool _tooltipLocaleHookInstalled;
    TemplateContainer _visibleTemplate;

    void EnsureTooltipLocaleHook()
    {
        if (_tooltipLocaleHookInstalled)
            return;
        _tooltipLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForToolTip;
    }

    void OnLocaleChangedForToolTip()
    {
        if (_visibleTemplate != null)
            ToolTipWindowInterludeStrings.ApplyTemplateChrome(_visibleTemplate);
    }

    TemplateContainer AttachTooltipTemplate(TemplateContainer template)
    {
        EnsureTooltipLocaleHook();
        _content.Clear();
        _content.Add(template);
        _contentInside = template.Q<VisualElement>(className: "content")
                         ?? template.Q<VisualElement>(className: AbnormalStatusTooltipBinder.AbnormalTooltipClass);
        _contentInside?.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        ToolTipWindowInterludeStrings.ApplyTemplateChrome(template);
        _visibleTemplate = template;
        return template;
    }
}