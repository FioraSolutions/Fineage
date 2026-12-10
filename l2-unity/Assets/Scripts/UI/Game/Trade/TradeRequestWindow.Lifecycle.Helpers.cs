using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class TradeRequestWindow : L2PopupWindow
{
    /// <summary>
    /// The request has no plate of its own: the shared DialogBox is the whole question, so the host exists
    /// only to satisfy the <see cref="L2Window"/> lifecycle and the packet binding.
    /// </summary>
    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/TradeRequestWindow");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
    }
}
