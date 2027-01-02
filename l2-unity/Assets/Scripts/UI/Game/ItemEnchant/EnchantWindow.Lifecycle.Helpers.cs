using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class EnchantWindow : L2PopupWindow
{
    private void CacheTexture()
    {
        AddCache("loading", EnchantListTextures.GetNameTexturesLoading(), _loadingAnimWaitPng);
        AddCache("success", EnchantListTextures.GetNameTexturesSuccess(), _loadingAnimSuccessPng);
        AddCache("fail", EnchantListTextures.GetNameTexturesFail(), _loadingAnimFailPng);
    }

    private void AddCache(string sequenceName, List<string> paths, List<Texture2D> target)
    {
        target.Clear();
        if (paths == null || paths.Count == 0)
        {
            Debug.LogError("[ItemEnchantWnd] Animation texture list '" + sequenceName + "' is empty.");
            return;
        }

        int missing = 0;
        foreach (string href in paths)
        {
            Texture2D tex = IconPacketServices.Icons != null
                ? IconPacketServices.Icons.LoadTextureOtherSources(href)
                : Resources.Load<Texture2D>(href.Replace('\\', '/'));
            if (tex != null)
                target.Add(tex);
            else
                missing++;
        }

        if (missing > 0)
            Debug.LogError("[ItemEnchantWnd] Missing " + missing + " frame(s) in enchant '" + sequenceName + "' animation sequence.");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        if (!InterludeWindowLayout.Apply(_windowEle, LayoutName))
        {
            throw new InterludeDataMissingException(
                "window layout", LayoutName, "Resources/Data/UI/Interlude/WindowLayouts.json",
                "ItemEnchantWnd has no retail plate, grid or buttons.");
        }

        VisualElement dragArea = GetElementByClass("drag-area");
        if (dragArea != null)
            dragArea.AddManipulator(new DragManipulator(dragArea, _windowEle));
        RegisterClickWindowEvent(_windowEle, dragArea);
        WireFrameClose();

        _textLabel = GetLabelById(TitleTextName);
        if (_textLabel == null)
        {
            throw new InterludeDataMissingException(
                "control", TitleTextName, LayoutName + " layout",
                "ItemEnchantWnd header label (txtTitle) is missing.");
        }

        _itemWnd = GetElementById(ItemWndName);
        if (_itemWnd == null)
        {
            throw new InterludeDataMissingException(
                "control", ItemWndName, LayoutName + " layout",
                "ItemEnchantWnd item grid (ItemWnd) is missing.");
        }

        _okButton = GetElementById(OkButtonName) as Button;
        _cancelButton = GetElementById(CancelButtonName) as Button;

        BindItemGrid(_itemWnd);
        BuildAnimOverlay();

        InterludeButtonLabel.Wire(_okButton, OkButtonName, LayoutName, OnOkClicked);
        InterludeButtonLabel.Wire(_cancelButton, CancelButtonName, LayoutName, OnCancelClicked);
        ApplyButtonLabels();
        EnsureEnchantStaticLabelsHook();
        SetStatusText(GetChooseTargetPrompt());
    }

    private void BuildAnimOverlay()
    {
        VisualElement host = _windowEle.Q(InterludeWindowTitleChrome.BodyName) ?? _windowEle;
        _animElement = host.Q<VisualElement>(AnimOverlayName);
        if (_animElement == null)
        {
            _animElement = new VisualElement { name = AnimOverlayName };
            host.Add(_animElement);
        }

        _animElement.pickingMode = PickingMode.Ignore;
        _animElement.style.position = Position.Absolute;
        _animElement.style.width = AnimOverlaySize;
        _animElement.style.height = AnimOverlaySize;
        _animElement.style.left = (256f - AnimOverlaySize) * 0.5f;
        _animElement.style.top = 48f + (318f - AnimOverlaySize) * 0.5f;
        _animElement.style.display = DisplayStyle.None;
    }
}
