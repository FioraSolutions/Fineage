using UnityEngine.UIElements;

public partial class SellCropListWindow : L2PopupWindow
{
    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        SellCropListWindowChrome.Apply(this, _windowEle);
        ApplySellCropChrome();
    }
}