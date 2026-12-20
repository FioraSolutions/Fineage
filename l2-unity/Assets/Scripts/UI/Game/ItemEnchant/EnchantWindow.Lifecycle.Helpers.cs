using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;

public partial class EnchantWindow : L2PopupWindow
{
    private void CacheTexture()
    {
        List<string> listWait = EnchantListTextures.GetNameTexturesLoading();
        List<string> listSuccess = EnchantListTextures.GetNameTexturesSuccess();
        List<string> listFail = EnchantListTextures.GetNameTexturesFail();

        AddCache(listWait, _loadingAnimWaitPng, "loading");
        AddCache(listSuccess, _loadingAnimSuccessPng, "success");
        AddCache(listFail, _loadingAnimFailPng, "fail");
    }

    private void AddCache(List<string> list, List<Texture2D> animList, string kind)
    {
        if (list == null || animList == null)
            return;

        foreach (string href in list)
        {
            string normalized = href.Replace('\\', '/');
            Texture2D tex = IconPacketServices.Icons != null
                ? IconPacketServices.Icons.LoadTextureOtherSources(href)
                : Resources.Load<Texture2D>(normalized);
            if (tex == null)
            {
                Debug.LogError("[ItemEnchantWnd] Missing enchant " + kind + " animation texture: '" + normalized + "'.");
                continue;
            }
            animList.Add(tex);
        }
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        _layoutReady = InterludeItemEnchantWnd.ApplyLayout(
            _windowEle,
            out _body,
            out _itemWnd,
            out _textLabel,
            out _btnOk,
            out _btnCancel,
            out _animElement);

        if (!_layoutReady)
            return;

        VisualElement dragArea = GetElementByClass("drag-area");
        if (dragArea != null)
            dragArea.AddManipulator(new DragManipulator(dragArea, _windowEle));
        RegisterClickWindowEvent(_windowEle, dragArea);
        WireFrameClose();

        InterludeButtonLabel.Wire(_btnOk, InterludeItemEnchantWnd.OkButtonId, InterludeItemEnchantWnd.LayoutName, OnOkClicked);
        InterludeButtonLabel.Wire(_btnCancel, InterludeItemEnchantWnd.CancelButtonId, InterludeItemEnchantWnd.LayoutName, OnCancelClicked);
        ApplyButtonLabels();

        BindGridSlots();
    }

    private void ApplyButtonLabels()
    {
        ApplySingleButtonLabel(_btnOk, InterludeItemEnchantWnd.SysStringOk, "OK");
        ApplySingleButtonLabel(_btnCancel, InterludeItemEnchantWnd.SysStringCancel, "Cancel");
    }

    private void ApplySingleButtonLabel(Button button, int sysstringId, string fallbackText)
    {
        if (button == null)
            return;

        if (TablePacketServices.SysStrings != null && !string.IsNullOrEmpty(TablePacketServices.SysStrings.Get(sysstringId)))
        {
            InterludeButtonLabel.Apply(button, sysstringId, InterludeItemEnchantWnd.LayoutName);
            return;
        }

        Label label = button.Q<Label>("ButtonLabel");
        if (label == null)
        {
            label = new Label { name = "ButtonLabel" };
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.top = 0f;
            label.style.right = 0f;
            label.style.bottom = 0f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.Add(label);
        }
        label.text = fallbackText;
    }

    private void BindGridSlots()
    {
        _slots.Clear();
        if (_itemWnd == null)
        {
            Debug.LogError("[ItemEnchantWnd] Cannot bind grid slots: ItemWnd is null.");
            return;
        }

        for (int i = 0; i < InterludeItemEnchantWnd.GridCapacity; i++)
        {
            VisualElement cell = _itemWnd.Q<VisualElement>(InterludeItemGrid.CellName(i));
            if (cell == null)
            {
                Debug.LogError("[ItemEnchantWnd] Missing ItemWnd cell '" + InterludeItemGrid.CellName(i) + "'.");
                break;
            }

            var slot = new EnchantSlot(i, cell, null, SlotType.Enchant, false, OnSlotSelected, OnSlotDoubleClicked);
            slot.AssignEmpty();
            _slots.Add(slot);
        }
    }
}
