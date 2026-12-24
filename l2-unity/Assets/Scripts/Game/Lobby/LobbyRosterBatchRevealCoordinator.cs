using System;
using System.Collections.Generic;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Tracks hidden lobby roster slot builds and reveals all ready pawns together when the pass completes.
/// </summary>
public sealed class LobbyRosterBatchRevealCoordinator
{
    public const float DefaultSpawnFrameBudgetMs = 14f;
    public const float DefaultRevealTimeoutSeconds = 30f;

    readonly int _buildGeneration;
    readonly Func<bool> _stillCurrent;
    readonly List<SlotEntry> _slots = new List<SlotEntry>();

    struct SlotEntry
    {
        public int SlotIndex;
        public LobbyRosterHiddenPawnMarker Marker;
        public bool Finished;
        public bool Failed;
    }

    public LobbyRosterBatchRevealCoordinator(int buildGeneration, Func<bool> stillCurrent)
    {
        _buildGeneration = buildGeneration;
        _stillCurrent = stillCurrent;
    }

    public int BuildGeneration => _buildGeneration;

    public bool IsCurrent(int generation) =>
        generation == _buildGeneration && (_stillCurrent == null || _stillCurrent());

    public void RegisterHiddenSlot(int slotIndex, LobbyRosterHiddenPawnMarker marker)
    {
        _slots.Add(new SlotEntry
        {
            SlotIndex = slotIndex,
            Marker = marker,
            Finished = false,
            Failed = false,
        });
    }

    public void MarkSlotFinished(int slotIndex, LobbyRosterHiddenPawnMarker marker)
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].SlotIndex != slotIndex)
                continue;
            SlotEntry entry = _slots[i];
            entry.Marker = marker ?? entry.Marker;
            entry.Finished = true;
            entry.Failed = marker == null;
            _slots[i] = entry;
            return;
        }

        _slots.Add(new SlotEntry
        {
            SlotIndex = slotIndex,
            Marker = marker,
            Finished = true,
            Failed = marker == null,
        });
    }

    public void MarkSlotFailed(int slotIndex, Exception error)
    {
        if (error != null)
            Debug.LogError("[LobbyRosterTiming] slot=" + slotIndex + " build failed: " + error.Message);
        MarkSlotFinished(slotIndex, null);
    }

    public bool AllSlotsFinished()
    {
        if (_slots.Count == 0)
            return true;
        for (int i = 0; i < _slots.Count; i++)
        {
            if (!_slots[i].Finished)
                return false;
        }

        return true;
    }

    public int RevealAllReady(int generation)
    {
        if (!IsCurrent(generation))
            return 0;

        int revealed = 0;
        for (int i = 0; i < _slots.Count; i++)
        {
            SlotEntry entry = _slots[i];
            if (entry.Failed || entry.Marker == null)
                continue;
            try
            {
                entry.Marker.Reveal();
                revealed++;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        return revealed;
    }

    public void DiscardHiddenSlots(Action<int> onDiscardSlot)
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            SlotEntry entry = _slots[i];
            LobbyRosterHiddenPawnMarker marker = entry.Marker;
            if (marker != null)
            {
                GameObject pawn = marker.gameObject;
                if (pawn != null)
                {
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(pawn);
                    else
                        UnityEngine.Object.DestroyImmediate(pawn);
                }
            }

            onDiscardSlot?.Invoke(entry.SlotIndex);
        }

        _slots.Clear();
    }
}