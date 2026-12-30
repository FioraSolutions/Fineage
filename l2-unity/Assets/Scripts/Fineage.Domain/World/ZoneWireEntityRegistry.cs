using System.Collections.Generic;

/// <summary>
/// Per-world-session map from object id to the server's current wire generation and the latest local pool bind.
/// Cleared on world teardown so generations after reconnect are accepted. Packet apply gates land in CL-4b.
/// </summary>
public static class ZoneWireEntityRegistry
{
    struct Slot
    {
        public uint WireGeneration;
        public ushort LocalInstance;
        public bool Occupied;
    }

    static readonly Dictionary<int, Slot> Slots = new Dictionary<int, Slot>();

    /// <summary>Records or refreshes the zone's generation for <paramref name="objectId"/> (spawn, enter view, sheet refresh).</summary>
    public static void NoteWirePresence(int objectId, uint wireGeneration)
    {
        if (objectId <= 0)
            return;

        if (Slots.TryGetValue(objectId, out Slot slot))
        {
            if (slot.WireGeneration != wireGeneration)
            {
                slot.WireGeneration = wireGeneration;
                slot.LocalInstance = 0;
            }

            slot.Occupied = true;
            Slots[objectId] = slot;
            return;
        }

        Slots[objectId] = new Slot { WireGeneration = wireGeneration, LocalInstance = 0, Occupied = true };
    }

    /// <summary>
    /// AOI delete / despawn: ends occupancy but keeps wire generation and bind ordinal so re-enter with the same
    /// generation gets a new <see cref="WireEntityHandle.LocalInstance"/>. Corpses stay occupied through die until this runs.
    /// </summary>
    public static void NoteWireDespawn(int objectId, uint wireGeneration)
    {
        if (objectId <= 0)
            return;

        if (!Slots.TryGetValue(objectId, out Slot slot))
            return;

        if (slot.WireGeneration != wireGeneration)
            return;

        slot.Occupied = false;
        Slots[objectId] = slot;
    }

    /// <summary>Called when a pawn is registered in <see cref="World"/> (after spawn flush). Bumps <see cref="WireEntityHandle.LocalInstance"/>.</summary>
    public static void NoteLocalInstanceBound(int objectId)
    {
        if (objectId <= 0)
            return;

        if (!Slots.TryGetValue(objectId, out Slot slot))
            return;

        if (!slot.Occupied)
            return;

        if (slot.LocalInstance < ushort.MaxValue)
            slot.LocalInstance++;

        Slots[objectId] = slot;
    }

    public static void Clear()
    {
        Slots.Clear();
    }

    /// <summary>Returns the current wire handle when the entity is occupied (in world or corpse awaiting despawn).</summary>
    public static bool TryGetCurrentHandle(int objectId, out WireEntityHandle handle)
    {
        if (objectId > 0 && Slots.TryGetValue(objectId, out Slot slot) && slot.Occupied)
        {
            handle = new WireEntityHandle(objectId, slot.WireGeneration, slot.LocalInstance);
            return true;
        }

        handle = default;
        return false;
    }

    /// <summary>
    /// True when <paramref name="handle"/> matches the occupied registry entry (same wire generation and local bind).
    /// </summary>
    public static bool IsCurrent(in WireEntityHandle handle)
    {
        if (handle.ObjectId <= 0)
            return false;

        if (!Slots.TryGetValue(handle.ObjectId, out Slot slot) || !slot.Occupied)
            return false;

        return slot.WireGeneration == handle.WireGeneration && slot.LocalInstance == handle.LocalInstance;
    }

    /// <summary>Zero-allocation wire-generation check for CL-4b movement/combat apply.</summary>
    public static bool IsCurrentWireGeneration(int objectId, uint wireGeneration)
    {
        if (objectId <= 0)
            return false;

        return Slots.TryGetValue(objectId, out Slot slot)
               && slot.Occupied
               && slot.WireGeneration == wireGeneration;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal static bool TryPeekForTests(int objectId, out uint wireGeneration, out ushort localInstance, out bool occupied)
    {
        if (objectId > 0 && Slots.TryGetValue(objectId, out Slot slot))
        {
            wireGeneration = slot.WireGeneration;
            localInstance = slot.LocalInstance;
            occupied = slot.Occupied;
            return true;
        }

        wireGeneration = 0;
        localInstance = 0;
        occupied = false;
        return false;
    }
#endif
}