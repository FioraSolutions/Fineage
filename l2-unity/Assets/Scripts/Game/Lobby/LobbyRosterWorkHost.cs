using System.Collections;
using UnityEngine;

/// <summary>
/// Single stable coroutine host for lobby roster background work.
/// </summary>
public static class LobbyRosterWorkHost
{
    public readonly struct Handle
    {
        public readonly MonoBehaviour Host;
        public readonly Coroutine Coroutine;

        public Handle(MonoBehaviour host, Coroutine coroutine)
        {
            Host = host;
            Coroutine = coroutine;
        }

        public bool IsValid => Coroutine != null;
    }

    static MonoBehaviour s_host;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration() => s_host = null;

    /// <summary>Registers the one process-wide host (ignored when a host is already bound).</summary>
    public static void EnsureHost(MonoBehaviour coroutineHost)
    {
        if (coroutineHost == null)
            return;
        if (s_host != null && s_host != coroutineHost)
            return;
        s_host = coroutineHost;
    }

    public static void ClearHostIf(MonoBehaviour coroutineHost)
    {
        if (coroutineHost != null && ReferenceEquals(s_host, coroutineHost))
            s_host = null;
    }

    public static bool TryStartCoroutine(CharacterSelector selector, IEnumerator routine, out Handle handle)
    {
        handle = default;
        if (routine == null)
            return false;

        if (selector != null && selector.isActiveAndEnabled)
        {
            handle = new Handle(selector, selector.StartCoroutine(routine));
            return handle.IsValid;
        }

        return TryStartOnBoundHost(routine, out handle);
    }

    public static bool TryStartOnBoundHost(IEnumerator routine, out Handle handle) =>
        TryStartOnExplicitHost(s_host, routine, out handle);

    public static bool TryStartOnExplicitHost(MonoBehaviour host, IEnumerator routine, out Handle handle)
    {
        handle = default;
        if (routine == null || host == null || !host.isActiveAndEnabled)
            return false;
        handle = new Handle(host, host.StartCoroutine(routine));
        return handle.IsValid;
    }

    public static void Stop(in Handle handle)
    {
        if (!handle.IsValid || handle.Host == null)
            return;
        handle.Host.StopCoroutine(handle.Coroutine);
    }
}