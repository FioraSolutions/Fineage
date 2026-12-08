using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// <c>DialogBox</c> host access. The window is not always on the Game UI host (profiles build their own),
/// so the modal is created on demand and its UXML is attached to the HUD root the first time a dialog is
/// raised (same pattern as <see cref="PartyInvitationWindow"/>).
/// </summary>
public static class DialogBoxPacketServices
{
    private static DialogBoxWindow _dialog;

    public static void Bind(DialogBoxWindow dialog = null)
    {
        if (dialog != null)
            _dialog = dialog;
    }

    public static DialogBoxWindow Dialog => _dialog != null ? _dialog : DialogBoxWindow.Instance;

    /// <summary>
    /// Returns the modal, creating its component and attaching its UXML when the profile has none.
    /// A null result means no HUD root exists (login screens) and the caller must drop the dialog.
    /// </summary>
    public static DialogBoxWindow Ensure()
    {
        DialogBoxWindow dialog = Dialog;
        if (dialog == null)
        {
            if (L2GameUI.Instance == null)
                return null;

            dialog = L2GameUI.Instance.gameObject.AddComponent<DialogBoxWindow>();
            if (dialog == null)
            {
                Debug.LogError("[DialogBox] AddComponent did not create the modal.");
                return null;
            }

            Bind(dialog);
        }

        if (!dialog.IsWindowBuilt)
        {
            VisualElement root = L2GameUI.Instance != null ? L2GameUI.Instance.UiRoot : null;
            if (root == null)
            {
                Debug.LogError("[DialogBox] no HUD root — the modal cannot be attached.");
                return null;
            }

            dialog.AddWindow(root);
            dialog.HideWindow();
        }

        return dialog;
    }
}
