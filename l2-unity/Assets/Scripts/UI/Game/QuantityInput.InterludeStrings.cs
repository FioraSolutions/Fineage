using UnityEngine;
using UnityEngine.UIElements;

public partial class QuantityInput
{
    static bool _quantityLocaleHookInstalled;

    public const int SysstringButtonOk = DealerWindowCatalog.SysstringButtonOk;
    public const int SysstringButtonCancel = DealerWindowCatalog.SysstringButtonCancel;
    public const int SysstringButtonAll = 144;

    void EnsureQuantityLocaleHook()
    {
        if (_quantityLocaleHookInstalled)
            return;
        _quantityLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForQuantityInput;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForQuantityInput;
            _quantityLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForQuantityInput()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyCalculatorStaticLabels(_windowEle);
    }

    public void ApplyCalculatorChrome()
    {
        EnsureQuantityLocaleHook();
        ApplyCalculatorStaticLabels(_windowEle);
    }

    /// <summary>Paints calculator OK / Cancel / ALL button faces from sysstrings.</summary>
    public static void ApplyCalculatorStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        TryApplyButton(root, "SuccessButton", SysstringButtonOk);
        TryApplyButton(root, "CloseButton", SysstringButtonCancel);
        TryApplyButton(root, "ButtonALL", SysstringButtonAll);
    }

    static void TryApplyButton(VisualElement root, string buttonName, int sysstringId)
    {
        var button = root.Q<Button>(buttonName);
        if (button == null)
        {
            Debug.LogError("[QuantityInput] missing button \"" + buttonName + "\" in calculator layout.");
            return;
        }

        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "QuantityInput");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[QuantityInput] " + ex.Message);
        }
    }
}