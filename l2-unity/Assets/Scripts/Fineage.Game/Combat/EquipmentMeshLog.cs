using System.Collections.Generic;
using UnityEngine;

/// <summary>One warning per item id when a worn piece has no mesh. Inventory icons stay as they are.</summary>
public static class EquipmentMeshLog
{
    static readonly HashSet<string> Seen = new HashSet<string>();

    public static void Once(string kind, int itemId)
    {
        if (itemId == 0 || string.IsNullOrEmpty(kind))
            return;

        string key = kind + ":" + itemId;
        lock (Seen)
        {
            if (!Seen.Add(key))
                return;
        }

        Debug.LogWarning("[Equip] missing " + kind + " mesh for item " + itemId + "; inventory icon stays.");
    }

    public static void OnceAccessoryMissing(
        int itemId,
        ItemSlot slot,
        CharacterRaceAnimation race,
        string model,
        string texture,
        string reason)
    {
        if (itemId == 0)
            return;

        string key = "accessory:" + itemId + ":" + (int)race;
        lock (Seen)
        {
            if (!Seen.Add(key))
                return;
        }

        Debug.LogError(
            "[Equip] missing accessory visual: itemId=" + itemId
            + " slot=" + slot
            + " race=" + race
            + " model=" + (string.IsNullOrEmpty(model) ? "<none>" : model)
            + " texture=" + (string.IsNullOrEmpty(texture) ? "<none>" : texture)
            + " reason=" + (string.IsNullOrEmpty(reason) ? "unknown" : reason));
    }
}
