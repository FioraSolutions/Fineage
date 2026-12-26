using System;
using UnityEngine;

/// <summary>
/// Shared Mobius <c>RequestActionUse</c> client entry: every ActionWnd / PetWnd / hotkey wired action
/// sends the Interlude action id to the zone and relies on the zone reply
/// (<c>ChangeWaitType</c>, <c>ChangeMoveType</c>, <c>SocialAction</c>, …) for pose and UI.
/// </summary>
public static class InterludeRequestActionUse
{
    /// <summary>Optional transport sink; when null, sends through the bound <see cref="NetSession"/>.</summary>
    public static Func<int, bool, bool, bool> SendTransport { get; set; }

    public static bool TrySend(int actionId, bool ctrlPressed = false, bool shiftPressed = false)
    {
        if (actionId < 0)
        {
            Debug.LogError("[Action] RequestActionUse refused: invalid actionId=" + actionId);
            return false;
        }

        if (PlayerStatePacketServices.PlayerState != null &&
            PlayerStatePacketServices.PlayerState.State == PlayerState.DEAD)
            return false;

        // Only pet / servitor commands are gated here: with no matching summon out they are a silent no-op.
        // Other rows with availability rules (e.g. Mount/Dismount 38) keep their own client handlers' rules.
        if (InterludeActionCatalog.TryGet(actionId, out InterludeActionCatalog.Entry entry) &&
            (entry.Section == InterludeActionSection.Pet || entry.Section == InterludeActionSection.Summon) &&
            entry.Availability != InterludeActionAvailabilityKind.None &&
            !ActionAvailabilityPacketServices.Availability.IsAvailable(in entry))
        {
            return false;
        }

        if (SendTransport != null)
            return SendTransport(actionId, ctrlPressed, shiftPressed);

        NetSession session = NetSession.TryGetBound();
        if (session == null)
        {
            Debug.LogError(
                "[Action] RequestActionUse not sent: NetSession not bound actionId=" + actionId);
            return false;
        }

        _ = session.SendActionUse(actionId, ctrlPressed, shiftPressed);
        return true;
    }
}