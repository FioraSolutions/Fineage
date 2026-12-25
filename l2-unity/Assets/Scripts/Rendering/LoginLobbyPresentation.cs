using UnityEngine;

/// <summary>
/// Login vs account-lobby camera presentation (forest vista vs character select/create).
/// </summary>
public static class LoginLobbyPresentation
{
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
        LoginForestPresenter.RememberVistaCamera(loginCamera);
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login, loginCamera);
        LoginForestPresenter.PresentAfterLighting(loginCamera);
    }

    public static void EnterAccountLobby(Camera _)
    {
        L2LoginVista.SetLobbyDirectionalSunEnabled(false);
        LoginForestPresenter.DismissVistaOnly();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Castle);
        LoginForestMusic.PlayAccountLobby();
    }

    public static void LeaveLoginFlow()
    {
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