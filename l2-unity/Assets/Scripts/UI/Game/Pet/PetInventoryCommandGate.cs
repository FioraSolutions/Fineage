using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Blocks duplicate in-flight <see cref="Fineage.Net.Contract.SummonCommandKind"/> item commands per object id
/// until the server sends <see cref="Fineage.Net.Contract.PetInventoryNetMsg"/>, the summon leaves, a refusal
/// system message, or <see cref="PetInventoryConstants.PendingCommandTimeoutSeconds"/>.
/// </summary>
public static class PetInventoryCommandGate
{
    static readonly Dictionary<int, float> PendingUntil = new Dictionary<int, float>();

    public static bool HasPending => PendingUntil.Count > 0;

    public static bool IsPending(int itemObjectId) =>
        itemObjectId != 0 && PendingUntil.ContainsKey(itemObjectId);

    public static bool TryBegin(int itemObjectId, float nowUnscaled)
    {
        if (itemObjectId == 0)
            return false;
        Expire(nowUnscaled);
        if (PendingUntil.ContainsKey(itemObjectId))
            return false;
        PendingUntil[itemObjectId] = nowUnscaled + PetInventoryConstants.PendingCommandTimeoutSeconds;
        return true;
    }

    public static void Release(int itemObjectId)
    {
        if (itemObjectId == 0)
            return;
        PendingUntil.Remove(itemObjectId);
    }

    public static void ReleaseAll() => PendingUntil.Clear();

    /// <summary>Pet item refusals arrive as normal system chat lines; unlock after one is shown.</summary>
    public static void OnSystemMessageDisplayed()
    {
        if (PendingUntil.Count > 0)
            ReleaseAll();
    }

    public static void Tick(float nowUnscaled)
    {
        if (PendingUntil.Count == 0)
            return;
        Expire(nowUnscaled);
    }

    static void Expire(float nowUnscaled)
    {
        if (PendingUntil.Count == 0)
            return;
        var expired = new List<int>();
        foreach (var pair in PendingUntil)
        {
            if (pair.Value <= nowUnscaled)
                expired.Add(pair.Key);
        }

        for (int i = 0; i < expired.Count; i++)
            PendingUntil.Remove(expired[i]);
    }
}