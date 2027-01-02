using UnityEngine.UIElements;

public partial class MultiSellWindow
{
    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        MultiSellWindowChrome.Apply(this, _windowEle, MultiSellWindowCatalog.DefaultTitle);
        ApplyInterludeChrome();
    }
}