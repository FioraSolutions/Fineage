using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Pet / servitor control window (PetWnd / SummonedWnd) access (#2464).
/// </summary>
public static class PetWindowPacketServices
{
    private static PetWindow _window;

    /// <summary>EditMode / tests: last item commands that would have been sent.</summary>
    public static readonly List<SummonCommandNetMsg> SentItemCommands = new List<SummonCommandNetMsg>();

    /// <summary>When set, item commands are delivered here instead of <see cref="NetSession"/> (EditMode only).</summary>
    public static System.Func<SummonCommandNetMsg, bool> ItemCommandTransport { get; set; }

    public static void Bind(PetWindow window = null)
    {
        if (window != null)
            _window = window;
    }

    private static PetWindow Window => _window != null ? _window : Object.FindFirstObjectByType<PetWindow>();

    public static void ApplySummonInfo(SummonInfoNetMsg msg) => Window?.ApplyInfo(msg);

    public static void ApplySummonGone(SummonGoneNetMsg msg)
    {
        OnSummonDismissed();
        Window?.ApplyGone(msg);
    }

    public static void ApplyPetInventory(PetInventoryNetMsg msg) => Window?.ApplyInventory(msg);

    public static void Reset()
    {
        OnSummonDismissed();
        Window?.Reset();
    }

    public static void OnSummonDismissed()
    {
        PetInventoryCommandGate.ReleaseAll();
        Window?.DismissGiveQuantityDialog();
    }

    public static void OnSystemMessageDisplayed() => PetInventoryCommandGate.OnSystemMessageDisplayed();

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

    public static bool TrySendItemCommand(SummonCommandKind kind, int itemObjectId, int count)
    {
        PetWindow window = Window;
        if (window == null || !window.HasActivePet())
            return false;

        if (count <= 0)
            return false;

        if (!PetInventoryCommandGate.TryBegin(itemObjectId, Time.unscaledTime))
            return false;

        var msg = new SummonCommandNetMsg { Kind = kind, ItemObjectId = itemObjectId, Count = count };

        if (ItemCommandTransport != null)
        {
            bool sent = ItemCommandTransport(msg);
            if (!sent)
                PetInventoryCommandGate.Release(itemObjectId);
            else
                SentItemCommands.Add(msg);
            return sent;
        }

        NetSession session = NetSession.TryGetBound();
        if (session == null)
        {
            PetInventoryCommandGate.Release(itemObjectId);
            Debug.LogError("[PetWnd] summon command " + kind + " not sent: NetSession not bound.");
            return false;
        }

        SentItemCommands.Add(msg);
        _ = session.SendSummonCommand(msg);
        return true;
    }

    public static void RequestGiveFromBag(ItemInstance item)
    {
        Window?.RequestGiveFromBag(item);
    }

    public static void RequestTakeFromPet(PetInventorySlot slot)
    {
        Window?.RequestTakeFromPet(slot);
    }

}