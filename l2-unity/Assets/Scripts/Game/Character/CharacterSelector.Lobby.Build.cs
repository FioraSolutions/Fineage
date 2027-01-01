using System;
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
        ReleaseLobbyRosterBatchReveal(_lobbyRosterBatchReveal);
        _lobbyRosterBuild.Cancel();
        if (_lobbyRosterBuildHandle.IsValid)
            LobbyRosterWorkHost.Stop(_lobbyRosterBuildHandle);
        _lobbyRosterBuildActive = false;
        _lobbyRosterBuildHandle = default;
    }

    void ReleaseLobbyRosterBatchReveal(LobbyRosterBatchRevealCoordinator coordinator)
    {
        if (coordinator == null)
            return;
        coordinator.DiscardHiddenSlots(ClearLobbyRosterSlotAfterHiddenDiscard);
        if (ReferenceEquals(_lobbyRosterBatchReveal, coordinator))
            _lobbyRosterBatchReveal = null;
    }

    void ClearLobbyRosterSlotAfterHiddenDiscard(int slotIndex, GameObject pawn)
    {
        if (_characterGameObjects == null
            || slotIndex < 0
            || slotIndex >= _characterGameObjects.Count)
        {
            return;
        }

        if (pawn != null && _characterGameObjects[slotIndex] != pawn)
            return;

        _characterGameObjects[slotIndex] = null;
        if (_lobbySlotFingerprints != null
            && slotIndex < _lobbySlotFingerprints.Count)
        {
            _lobbySlotFingerprints[slotIndex] = 0;
        }
    }

    bool IsLobbySpawnContainerReady()
    {
        EnsureCharacterContainer();
        return _container != null && _container.activeInHierarchy;
    }

    IEnumerator RunLobbyRosterBuildCoroutine(int buildGeneration, int preselectId)
    {
        LobbyRosterBatchRevealCoordinator batchReveal = null;
        long preloadMs = 0;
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
            if (models != null)
            {
                LobbyRosterAssetPlan assetPlan = LobbyRosterEquipmentCollector.Collect(_lobbyCharacters);
                Stopwatch preloadWatch = Stopwatch.StartNew();
                yield return LobbyRosterPreloadSession.PreloadForRosterBuildAsync(
                    models,
                    assetPlan,
                    _lobbyRosterBuild.Token,
                    () => _lobbyRosterBuild.IsCurrent(buildGeneration));
                preloadMs = preloadWatch.ElapsedMilliseconds;
                if (!_lobbyRosterBuild.IsCurrent(buildGeneration))
                    yield break;
            }

            float containerWaitStart = Time.realtimeSinceStartup;
            while (!IsLobbySpawnContainerReady())
            {
                if (!_lobbyRosterBuild.IsCurrent(buildGeneration))
                    yield break;
                if (Time.realtimeSinceStartup - containerWaitStart > 0.5f)
                    LobbyCharSelectEntryPresentation.TryEarlyHallSwitchForContainerWait(
                        LobbyCharSelectEntryPresentation.ActiveEntryGeneration);
                yield return null;
            }

            yield return null;

            IEnumerator spawn = RunLobbyRosterSpawnAndRevealCoroutine(
                buildGeneration,
                preselectId,
                preferredIndex,
                preloadMs,
                batchRevealOut: reveal => batchReveal = reveal);
            while (true)
            {
                try
                {
                    if (!spawn.MoveNext())
                        break;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    yield break;
                }

                yield return spawn.Current;
            }
        }
        finally
        {
            if (batchReveal != null && ReferenceEquals(_lobbyRosterBatchReveal, batchReveal))
                ReleaseLobbyRosterBatchReveal(batchReveal);
            else if (batchReveal != null && !_lobbyRosterBuild.IsCurrent(buildGeneration))
                ReleaseLobbyRosterBatchReveal(batchReveal);

            if (_lobbyRosterBuild.IsCurrent(buildGeneration))
            {
                _lobbyRosterBuildActive = false;
                _lobbyRosterBuildHandle = default;
                LobbyCharSelectHallPresentation.NotifyRosterBuildFinished(buildGeneration, generationStillCurrent: true);
            }
        }
    }

    IEnumerator RunLobbyRosterSpawnAndRevealCoroutine(
        int buildGeneration,
        int preselectId,
        int preferredIndex,
        long preloadMs,
        Action<LobbyRosterBatchRevealCoordinator> batchRevealOut)
    {
        LobbyRosterBatchRevealCoordinator batchReveal = new LobbyRosterBatchRevealCoordinator(
            buildGeneration,
            () => _lobbyRosterBuild.IsCurrent(buildGeneration));
        _lobbyRosterBatchReveal = batchReveal;
        batchRevealOut?.Invoke(batchReveal);

        Stopwatch rosterSlotsWatch = Stopwatch.StartNew();
        Stopwatch spawnFrameBudget = Stopwatch.StartNew();
        float spawnDeadline = Time.realtimeSinceStartup
            + LobbyRosterBatchRevealCoordinator.DefaultRevealTimeoutSeconds;
        bool spawnTimedOut = false;
        int slotsBuilt = 0;
        for (int i = 0; i < _lobbyBuildOrderScratch.Count; i++)
        {
            if (!batchReveal.IsCurrent(buildGeneration))
                yield break;
            if (!spawnTimedOut && Time.realtimeSinceStartup >= spawnDeadline)
            {
                spawnTimedOut = true;
                Debug.LogError(
                    "[LobbyRosterTiming] roster spawn timed out after "
                    + LobbyRosterBatchRevealCoordinator.DefaultRevealTimeoutSeconds
                    + "s; revealing ready slots and finishing remaining builds visibly.");
                batchReveal.RevealAllReady(buildGeneration);
            }

            if (!IsLobbySpawnContainerReady())
            {
                Debug.LogError(
                    "[LobbyRosterTiming] spawn aborted — character container became inactive mid-pass.");
                yield break;
            }

            int slotIndex = _lobbyBuildOrderScratch[i];
            SpawnLobbyCharacterSlotAt(slotIndex, spawnTimedOut ? null : batchReveal);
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
        {
            revealed = batchReveal.RevealAllReady(buildGeneration);
            TrySelectPreferredLobbyPawn(preferredIndex);
        }

        long revealMs = revealWatch.ElapsedMilliseconds;
        if (ReferenceEquals(_lobbyRosterBatchReveal, batchReveal))
            _lobbyRosterBatchReveal = null;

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