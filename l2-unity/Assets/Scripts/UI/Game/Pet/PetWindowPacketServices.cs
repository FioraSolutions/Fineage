using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Pet / servitor control window (PetWnd / SummonedWnd) access (#2464).
/// </summary>
public static class PetWindowPacketServices
{
    private static PetWindow _window;

    public static void Bind(PetWindow window = null)
    {
        if (window != null)
            _window = window;
    }

    private static PetWindow Window => _window != null ? _window : Object.FindFirstObjectByType<PetWindow>();

    public static void ApplySummonInfo(SummonInfoNetMsg msg) => Window?.ApplyInfo(msg);

    public static void ApplySummonGone(SummonGoneNetMsg msg) => Window?.ApplyGone(msg);

    public static void ApplyPetInventory(PetInventoryNetMsg msg) => Window?.ApplyInventory(msg);

    public static void Reset() => Window?.Reset();

    /// <summary>The owner talked to its own pet / servitor (second click on the already selected summon).</summary>
    public static void ShowForTalk()
    {
        PetWindow window = Window;
        if (window == null)
        {
            Debug.LogError("[PetWnd] talk to own summon but PetWindow is not attached to the Game UI.");
            return;
        }
        window.ShowForTalk();
    }

    /// <summary>
    /// Interlude rule (Mobius PetAction / SummonAction): the first click on a summon only targets it; a click on
    /// the already selected own summon is the talk that opens the control window. Ctrl is force-attack.
    /// </summary>
    public static bool IsTalkToOwnSummon(bool owned, bool alreadySelected, bool forceAttack) =>
        owned && alreadySelected && !forceAttack;

    public static void SendSummonCommand(SummonCommandKind kind, int itemObjectId)
    {
        NetSession session = NetSession.TryGetBound();
        if (session == null)
        {
            Debug.LogError("[PetWnd] summon command " + kind + " not sent: NetSession not bound.");
            return;
        }
        _ = session.SendSummonCommand(new SummonCommandNetMsg { Kind = kind, ItemObjectId = itemObjectId, Count = 1 });
    }
}
