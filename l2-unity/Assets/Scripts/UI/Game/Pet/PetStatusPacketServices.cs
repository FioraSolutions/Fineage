using System;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Pet / servitor status window access with [Inject] wiring and live fallback (#142).
/// One window serves the single summon Mobius allows at a time (PetStatusShow is sent on summon).
/// </summary>
public static class PetStatusPacketServices
{
    private static PetStatusWindow _window;

    public static void Bind(PetStatusWindow window = null)
    {
        if (window != null)
            _window = window;
    }

    [Obsolete("Use [Inject] PetStatusWindow instead")]
    public static PetStatusWindow Window =>
        _window != null ? _window : PetStatusWindow.Instance;

    /// <summary>Zone → owner <c>SummonInfo</c>: the summon appeared or its bars / mode changed.</summary>
    public static void ApplySummonInfo(SummonInfoNetMsg msg)
    {
        PetStatusWindow window = Window;
        if (window == null)
        {
            Debug.LogError(
                "[Pet] SummonInfo for objectId=" + (msg != null ? msg.ObjectId : 0) +
                " arrived with no PetStatusWindow — the summon would have no stat window.");
            return;
        }

        window.ApplyInfo(msg);
    }

    /// <summary>Zone → owner <c>SummonGone</c>: the summon left, dismiss the window.</summary>
    public static void ApplySummonGone(SummonGoneNetMsg msg)
    {
        PetStatusWindow window = Window;
        if (window == null)
            return;
        window.ApplyGone(msg);
    }
}
