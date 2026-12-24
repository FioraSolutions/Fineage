using System;
using System.Reflection;
using UnityEngine;

/// <summary>EditMode helpers for Assembly-CSharp presentation lighting without *ForTests production hooks.</summary>
internal static class ClientPresentationLightingEditModeTestState
{
    public static void ResetActivePhase()
    {
        FieldInfo field = typeof(ClientPresentationLighting).GetField(
            "<ActivePhase>k__BackingField",
            BindingFlags.Static | BindingFlags.NonPublic);
        if (field == null)
            throw new MissingFieldException(typeof(ClientPresentationLighting).FullName, "ActivePhase");
        field.SetValue(null, ClientPresentationLighting.Phase.None);
    }

    public static bool IsLobbyOutdoorSunEnabled()
    {
        System.Type vista = typeof(L2LoginVista);
        FieldInfo lobbyField = vista.GetField("_lobbyOutdoorDirectional", BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo sunField = vista.GetField("_sun", BindingFlags.Static | BindingFlags.NonPublic);
        Light lobby = lobbyField?.GetValue(null) as Light;
        Light sun = sunField?.GetValue(null) as Light;
        Light target = lobby != null ? lobby : sun;
        return target != null && target.enabled;
    }
}