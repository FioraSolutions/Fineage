using System.Collections;
using UnityEngine;

/// <summary>
/// Starts login-time roster preload from Assembly-CSharp so Fineage.Di/GameManager stays free of lobby roster types.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyRosterLoginStartupBridge : MonoBehaviour
{
    public static void AttachTo(GameObject host)
    {
        if (host == null)
            return;
        if (host.GetComponent<LobbyRosterLoginStartupBridge>() != null)
            return;

        host.AddComponent<LobbyRosterLoginStartupBridge>();
    }

    void OnEnable() => LobbyRosterWorkHost.EnsureHost(this);

    void OnDestroy()
    {
        LobbyRosterLoginWarmup.Cancel();
        LobbyRosterWorkHost.ClearHostIf(this);
    }

    IEnumerator Start()
    {
        while (!LoginPresentationGate.IsAccountLobbyReady && !LoginPresentationGate.HasStartupFailed)
            yield return null;

        if (LoginPresentationGate.IsAccountLobbyReady)
            LobbyRosterLoginWarmup.TryStartOnAccountLobbyReady(this);
    }
}