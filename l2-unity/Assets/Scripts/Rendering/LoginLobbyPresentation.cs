using UnityEngine;

/// <summary>
/// Login vs account-lobby camera presentation (forest vista vs character select/create).
/// </summary>
public static class LoginLobbyPresentation
{
    static Camera _presentationCamera;

    /// <summary>
    /// The login or account-lobby camera that currently owns the pointer (set via <see cref="OnSwitchCamera"/>).
    /// </summary>
    public static bool PresentationCameraOwnsPointer =>
        _presentationCamera != null
        && _presentationCamera.enabled
        && _presentationCamera.gameObject.activeInHierarchy;

    public static bool IsForestLoginCamera(Camera cam) => cam != null && cam.name == "Login";

    public static bool IsAccountLobbyCamera(Camera cam)
    {
        if (cam == null)
            return false;
        if (cam.name == "CharSelect")
            return true;

        Transform t = cam.transform;
        while (t != null)
        {
            switch (t.name)
            {
                case "CharSelect":
                case "Human":
                case "Elf":
                case "DarkElf":
                case "Dark Elf":
                case "Orc":
                case "Dwarf":
                    return true;
            }
            t = t.parent;
        }

        return false;
    }

    public static void EnterForestLogin(Camera loginCamera)
    {
        _presentationCamera = loginCamera;
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login, loginCamera);
        LoginForestPresenter.RememberVistaCamera(loginCamera);
        LoginForestPresenter.PresentAfterLighting(loginCamera);
    }

    public static void EnterAccountLobby(Camera accountLobbyCamera)
    {
        _presentationCamera = accountLobbyCamera;
        L2LoginVista.SetLobbyDirectionalSunEnabled(false);
        LoginForestPresenter.DismissVistaOnly();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Castle);
        LoginForestMusic.PlayAccountLobby();
    }

    public static void LeaveLoginFlow()
    {
        _presentationCamera = null;
        LoginForestPresenter.Dismiss();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.None);
    }

    public static void OnSwitchCamera(Camera cam)
    {
        if (IsForestLoginCamera(cam))
            EnterForestLogin(cam);
        else if (IsAccountLobbyCamera(cam))
            EnterAccountLobby(cam);
        else
            LeaveLoginFlow();
    }
}