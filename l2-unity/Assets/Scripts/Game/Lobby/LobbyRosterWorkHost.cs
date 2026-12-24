using System.Collections;
using UnityEngine;

/// <summary>
/// Runs lobby roster coroutines when <see cref="CharacterSelector"/> is on an inactive hierarchy.
/// </summary>
public static class LobbyRosterWorkHost
{
    static MonoBehaviour s_host;

    public static void Bind(MonoBehaviour coroutineHost)
    {
        if (coroutineHost == null)
        {
            s_host = null;
            return;
        }

        if (s_host != null && s_host != coroutineHost)
        {
            Debug.LogWarning(
                "[LobbyRosterWorkHost] replacing coroutine host "
                + s_host.name
                + " with "
                + coroutineHost.name);
        }

        s_host = coroutineHost;
    }

    public static bool TryStartCoroutine(CharacterSelector selector, IEnumerator routine, out Coroutine started)
    {
        started = null;
        if (routine == null)
            return false;

        if (selector != null && selector.isActiveAndEnabled)
        {
            started = selector.StartCoroutine(routine);
            return true;
        }

        if (s_host != null && s_host.isActiveAndEnabled)
        {
            started = s_host.StartCoroutine(routine);
            return true;
        }

        return false;
    }

    public static void StopCoroutine(CharacterSelector selector, Coroutine coroutine)
    {
        if (coroutine == null)
            return;

        if (selector != null && selector.isActiveAndEnabled)
            selector.StopCoroutine(coroutine);
        else if (s_host != null && s_host.isActiveAndEnabled)
            s_host.StopCoroutine(coroutine);
    }
}