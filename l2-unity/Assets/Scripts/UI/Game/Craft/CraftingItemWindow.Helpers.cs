using UnityEngine.UIElements;

public partial class CraftingItemWindow
{
    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        CraftingItemWindowChrome.Apply(this, _windowEle, ResolveCraftingItemTitle());
        ApplyCraftingItemChrome();
    }
}