using UnityEngine;
using UnityEngine.UIElements;

public partial class RecipeBookWindow
{
    static bool _recipeLocaleHookInstalled;

    public const int SysstringRecipeBookTitle = 649;

    void EnsureRecipeBookLocaleHook()
    {
        if (_recipeLocaleHookInstalled)
            return;
        _recipeLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForRecipeBook;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForRecipeBook;
            _recipeLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForRecipeBook() => ApplyRecipeBookTitle();

    public void ApplyRecipeBookChrome()
    {
        EnsureRecipeBookLocaleHook();
        ApplyRecipeBookTitle();
    }

    public static string ResolveRecipeBookTitle()
    {
        if (!TryGetSysstring(SysstringRecipeBookTitle, out string title))
            return string.Empty;
        return title;
    }

    void ApplyRecipeBookTitle()
    {
        if (_windowEle == null)
            return;
        string title = ResolveRecipeBookTitle();
        if (string.IsNullOrEmpty(title))
            return;
        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[RecipeBookWindow] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted.");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[RecipeBookWindow] missing sysstring id=" + sysstringId + ".");
            return false;
        }

        return true;
    }
}