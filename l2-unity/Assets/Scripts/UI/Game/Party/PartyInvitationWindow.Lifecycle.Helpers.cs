using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PartyInvitationWindow : L2PopupWindow
{
    /// <summary>
    /// The invitation is the shared DialogBox; this host exists only for the packet binding and the
    /// <see cref="L2Window"/> lifecycle, so it carries no plate.
    /// </summary>
    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/JoinPartyWindow");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
    }
}
