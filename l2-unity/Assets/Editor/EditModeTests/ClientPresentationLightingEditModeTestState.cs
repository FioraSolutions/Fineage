using System;
using System.Reflection;
using UnityEngine;

/// <summary>EditMode helpers for Assembly-CSharp presentation lighting without *ForTests production hooks.</summary>
internal static class ClientPresentationLightingEditModeTestState
{
    public static void ResetActivePhase()
    {
        MethodInfo reset = typeof(ClientPresentationLighting).GetMethod(
            "ResetPhaseOnDomainReload",
            BindingFlags.Static | BindingFlags.NonPublic);
        if (reset == null)
            throw new MissingMethodException(typeof(ClientPresentationLighting).FullName, "ResetPhaseOnDomainReload");
        reset.Invoke(null, null);
    }

    public static bool IsLobbyOutdoorSunEnabled()
    {
        Type vista = typeof(L2LoginVista);
        FieldInfo lobbyField = vista.GetField("_lobbyOutdoorDirectional", BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo sunField = vista.GetField("_sun", BindingFlags.Static | BindingFlags.NonPublic);
        if (lobbyField == null)
            throw new MissingFieldException(vista.FullName, "_lobbyOutdoorDirectional");
        if (sunField == null)
            throw new MissingFieldException(vista.FullName, "_sun");
        Light lobby = lobbyField.GetValue(null) as Light;
        Light sun = sunField.GetValue(null) as Light;
        Light target = lobby != null ? lobby : sun;
        return target != null && target.enabled;
    }
}