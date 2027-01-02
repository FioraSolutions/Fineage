using UnityEngine.UIElements;

public partial class ShowListWindow : L2PopupWindow
{
    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset(ShowListWindowCatalog.UxmlResource);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        ShowListWindowChrome.Apply(this, _windowEle);
        ApplyShowListChrome();
    }
}