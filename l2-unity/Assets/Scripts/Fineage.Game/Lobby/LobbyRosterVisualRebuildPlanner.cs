using System;
using System.Collections.Generic;

/// <summary>
/// Decides which lobby slots need a new 3D pawn and schedules one slot per frame after the preferred row.
/// </summary>
public static class LobbyRosterVisualRebuildPlanner
{
    public const int MaxLobbyPawnSlots = 7;

    public static void Plan(
        int rosterCount,
        IReadOnlyList<ulong> previousFingerprints,
        IReadOnlyList<LobbyCharacter> roster,
        IReadOnlyList<UnityEngine.GameObject> existingPawns,
        bool[] needsRebuildOut,
        List<int> buildOrderOut,
        int preferredIndex)
    {
        if (needsRebuildOut == null || buildOrderOut == null)
            throw new ArgumentNullException();

        int slotCount = Math.Min(rosterCount, MaxLobbyPawnSlots);
        if (slotCount > needsRebuildOut.Length)
            throw new ArgumentException("needsRebuild buffer too small");

        buildOrderOut.Clear();
        if (slotCount <= 0)
            return;

        for (int i = 0; i < slotCount; i++)
        {
            LobbyCharacter row = roster[i];
            ulong fingerprint = LobbyRosterAppearanceFingerprint.Compute(row);
            bool hasPawn = existingPawns != null
                && i < existingPawns.Count
                && existingPawns[i] != null;
            ulong previous = previousFingerprints != null && i < previousFingerprints.Count
                ? previousFingerprints[i]
                : 0;
            needsRebuildOut[i] = !hasPawn || previous != fingerprint;
        }

        if (preferredIndex < 0 || preferredIndex >= slotCount)
            preferredIndex = 0;

        if (needsRebuildOut[preferredIndex])
            buildOrderOut.Add(preferredIndex);

        for (int i = 0; i < slotCount; i++)
        {
            if (i == preferredIndex || !needsRebuildOut[i])
                continue;
            buildOrderOut.Add(i);
        }
    }
}