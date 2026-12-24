using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Stopwatch = System.Diagnostics.Stopwatch;

public partial class CharacterSelector
{
    /// <summary>Stops an in-flight roster pawn build (disconnect, newer roster, world leave).</summary>
    public void CancelLobbyRosterBuild()
    {
        _pendingLobbyRosterBuild = false;
        _lobbyRosterBatchReveal?.DiscardHiddenSlots();
        _lobbyRosterBatchReveal = null;
        _lobbyRosterBuild.Cancel();
        if (_lobbyRosterBuildCoroutine != null)
        {
            StopCoroutine(_lobbyRosterBuildCoroutine);
            _lobbyRosterBuildCoroutine = null;
        }
    }

    IEnumerator RunLobbyRosterBuildCoroutine(int buildGeneration, int preselectId)
    {
        try
        {
            if (!_lobbyRosterBuild.IsCurrent(buildGeneration) || _lobbyCharacters == null)
                yield break;

            _pawnData = LogonGrps;
            if (_pawnData == null || _pawnData.Count < 8)
            {
                Debug.LogError("[Lobby] character slot layout is missing.");
                yield break;
            }

            int preferredIndex = LobbyCharacterMap.PreferredIndex(_lobbyCharacters, preselectId);
            LobbyRosterVisualRebuildPlanner.Plan(
                _lobbyCharacters.Count,
                _lobbySlotFingerprints,
                _lobbyCharacters,
                _characterGameObjects,
                _lobbyRebuildScratch,
                _lobbyBuildOrderScratch,
                preferredIndex);

            ModelTable models = TablePacketServices.Models;
            long preloadMs = 0;
            if (models != null)
            {
                LobbyRosterAssetPlan assetPlan = LobbyRosterEquipmentCollector.Collect(_lobbyCharacters);
                Stopwatch preloadWatch = Stopwatch.StartNew();
                yield return models.PreloadLobbyRosterAssetsAsync(
                    assetPlan,
                    _lobbyRosterBuild.Token,
                    () => _lobbyRosterBuild.IsCurrent(buildGeneration));
                preloadMs = preloadWatch.ElapsedMilliseconds;
                if (!_lobbyRosterBuild.IsCurrent(buildGeneration))
                    yield break;
            }

            var batchReveal = new LobbyRosterBatchRevealCoordinator(
                buildGeneration,
                () => _lobbyRosterBuild.IsCurrent(buildGeneration));
            _lobbyRosterBatchReveal = batchReveal;

            Stopwatch rosterSlotsWatch = Stopwatch.StartNew();
            Stopwatch spawnFrameBudget = Stopwatch.StartNew();
            float spawnDeadline = Time.realtimeSinceStartup
                + LobbyRosterBatchRevealCoordinator.DefaultRevealTimeoutSeconds;
            int slotsBuilt = 0;
            for (int i = 0; i < _lobbyBuildOrderScratch.Count; i++)
            {
                if (!batchReveal.IsCurrent(buildGeneration))
                    yield break;
                if (Time.realtimeSinceStartup >= spawnDeadline)
                {
                    Debug.LogError(
                        "[LobbyRosterTiming] roster spawn timed out after "
                        + LobbyRosterBatchRevealCoordinator.DefaultRevealTimeoutSeconds
                        + "s; revealing ready slots.");
                    break;
                }

                int slotIndex = _lobbyBuildOrderScratch[i];
                SpawnLobbyCharacterSlotAt(slotIndex, batchReveal);
                slotsBuilt++;

                if (spawnFrameBudget.ElapsedMilliseconds
                    >= LobbyRosterBatchRevealCoordinator.DefaultSpawnFrameBudgetMs)
                {
                    yield return null;
                    spawnFrameBudget.Restart();
                }
            }

            long spawnWallMs = rosterSlotsWatch.ElapsedMilliseconds;
            Stopwatch revealWatch = Stopwatch.StartNew();
            int revealed = 0;
            if (batchReveal.IsCurrent(buildGeneration))
                revealed = batchReveal.RevealAllReady(buildGeneration);
            long revealMs = revealWatch.ElapsedMilliseconds;
            _lobbyRosterBatchReveal = null;

            if (batchReveal.IsCurrent(buildGeneration) && revealed > 0)
            {
                for (int i = 0; i < _lobbyBuildOrderScratch.Count; i++)
                {
                    int slotIndex = _lobbyBuildOrderScratch[i];
                    if (slotIndex == preferredIndex)
                        TrySelectPreferredLobbyPawn(preferredIndex);
                }
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log(
                "[LobbyRosterTiming] summary slots=" + slotsBuilt
                + " revealed=" + revealed
                + " preloadMs=" + preloadMs
                + " spawnWallMs=" + spawnWallMs
                + " revealMs=" + revealMs
                + " rosterCount=" + (_lobbyCharacters != null ? _lobbyCharacters.Count : 0));
#endif

            if (_selectedLobbyIndex < 0 && preferredIndex >= 0 && batchReveal.IsCurrent(buildGeneration))
                SelectLobbyCharacter(preferredIndex);
        }
        finally
        {
            if (_lobbyRosterBuildCoroutine != null && _lobbyRosterBuild.IsCurrent(buildGeneration))
                _lobbyRosterBuildCoroutine = null;
        }
    }

    void TrySelectPreferredLobbyPawn(int preferredIndex)
    {
        if (_selectedLobbyIndex >= 0)
            return;
        if (preferredIndex < 0 || _lobbyCharacters == null || preferredIndex >= _lobbyCharacters.Count)
            return;
        if (_characterGameObjects == null
            || preferredIndex >= _characterGameObjects.Count
            || _characterGameObjects[preferredIndex] == null)
        {
            return;
        }

        SelectLobbyCharacter(preferredIndex);
    }

    void PrepareLobbyRosterSlotList(int rosterCount)
    {
        _characterGameObjects = LobbyRosterPawnListPrep.EnsurePawnList(_characterGameObjects);
        EnsureCharacterContainer();
        while (_characterGameObjects.Count < rosterCount)
            _characterGameObjects.Add(null);
        while (_lobbySlotFingerprints.Count < rosterCount)
            _lobbySlotFingerprints.Add(0);

        int maxPawns = Mathf.Min(rosterCount, LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots);
        for (int i = maxPawns; i < _characterGameObjects.Count; i++)
        {
            if (_characterGameObjects[i] != null)
            {
                UnityEngine.Object.Destroy(_characterGameObjects[i]);
                _characterGameObjects[i] = null;
                if (i < _lobbySlotFingerprints.Count)
                    _lobbySlotFingerprints[i] = 0;
            }
        }

        if (_characterGameObjects.Count > maxPawns)
        {
            for (int i = _characterGameObjects.Count - 1; i >= maxPawns; i--)
            {
                if (_characterGameObjects[i] != null)
                    UnityEngine.Object.Destroy(_characterGameObjects[i]);
                _characterGameObjects.RemoveAt(i);
                if (i < _lobbySlotFingerprints.Count)
                    _lobbySlotFingerprints.RemoveAt(i);
            }
        }

        LobbyRosterVisualRebuildPlanner.Plan(
            rosterCount,
            _lobbySlotFingerprints,
            _lobbyCharacters,
            _characterGameObjects,
            _lobbyRebuildScratch,
            _lobbyBuildOrderScratch,
            preferredIndex: 0);

        int slotCount = Mathf.Min(rosterCount, LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots);
        for (int i = 0; i < slotCount; i++)
        {
            if (!_lobbyRebuildScratch[i] || _characterGameObjects[i] == null)
                continue;
            UnityEngine.Object.Destroy(_characterGameObjects[i]);
            _characterGameObjects[i] = null;
            _lobbySlotFingerprints[i] = 0;
        }
    }
}