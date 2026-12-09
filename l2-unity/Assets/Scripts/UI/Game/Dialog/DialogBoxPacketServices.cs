using System;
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
    /// </summary>
    /// <exception cref="InterludeDataMissingException">
    /// There is no HUD root to attach the modal to, the component could not be created, or the UXML tree is
    /// missing. A question that cannot be drawn must not be silently dropped: the caller would record the
    /// request as open and answer nothing, and the player would never see the trade or the invitation.
    /// </exception>
    public static DialogBoxWindow Ensure()
    {
        DialogBoxWindow dialog = Dialog;
        if (dialog == null)
        {
            if (L2GameUI.Instance == null)
            {
                throw new InterludeDataMissingException(
                    "window", DialogBoxWindow.LayoutName, "L2GameUI.UiRoot",
                    "No HUD root exists in this profile, so the modal cannot be attached and the question "
                    + "cannot be drawn.");
            }

            dialog = L2GameUI.Instance.gameObject.AddComponent<DialogBoxWindow>();
            if (dialog == null)
            {
                throw new InterludeDataMissingException(
                    "window", DialogBoxWindow.LayoutName, "L2GameUI",
                    "AddComponent did not create the DialogBox component.");
            }

            Bind(dialog);
        }

        if (!dialog.IsWindowBuilt)
        {
            VisualElement root = L2GameUI.Instance != null ? L2GameUI.Instance.UiRoot : null;
            if (root == null)
            {
                throw new InterludeDataMissingException(
                    "window", DialogBoxWindow.LayoutName, "L2GameUI.UiRoot",
                    "The HUD root disappeared before the modal could be attached.");
            }

            dialog.AddWindow(root);
            dialog.HideWindow();
        }

        return dialog;
    }
}
