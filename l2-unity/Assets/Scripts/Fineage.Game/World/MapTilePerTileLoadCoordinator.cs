using System;
using System.Collections.Generic;
using System.Threading;

/// <summary>
/// Per-tile instantiate generation, cancellation, and load phase — tile X never mutates tile Y.
/// </summary>
public sealed class MapTilePerTileLoadCoordinator
{
    readonly Dictionary<string, MapTilePrefabTileLoadState> _states = new Dictionary<string, MapTilePrefabTileLoadState>(StringComparer.Ordinal);
    readonly Dictionary<string, VersionedWorkSession> _sessions = new Dictionary<string, VersionedWorkSession>(StringComparer.Ordinal);
    readonly Dictionary<string, int> _activeGeneration = new Dictionary<string, int>(StringComparer.Ordinal);

    public MapTilePrefabTileLoadState GetState(string tile)
    {
        if (string.IsNullOrEmpty(tile))
            throw new ArgumentException("tile is required");
        if (!_states.TryGetValue(tile, out MapTilePrefabTileLoadState state))
        {
            state = new MapTilePrefabTileLoadState();
            _states[tile] = state;
        }

        return state;
    }

    public int BeginInstantiatePass(string tile, out CancellationToken ct)
    {
        CancelInstantiatePass(tile);
        VersionedWorkSession session = GetSession(tile);
        int generation = session.BeginNext();
        _activeGeneration[tile] = generation;
        ct = session.Token;
        GetState(tile).BeginInstantiate();
        return generation;
    }

    public void CancelInstantiatePass(string tile)
    {
        if (string.IsNullOrEmpty(tile))
            return;
        if (!_sessions.TryGetValue(tile, out VersionedWorkSession session))
            return;

        if (_activeGeneration.TryGetValue(tile, out int generation) && session.IsCurrent(generation))
        {
            MapTilePrefabTileLoadState state = GetState(tile);
            if (state.CurrentPhase == MapTilePrefabTileLoadState.Phase.Instantiating)
                state.MarkCancelled();
        }

        session.Cancel();
        _activeGeneration.Remove(tile);
    }

    public void CancelAll()
    {
        var tiles = new List<string>(_sessions.Keys);
        for (int i = 0; i < tiles.Count; i++)
            CancelInstantiatePass(tiles[i]);
    }

    public bool IsCurrentPass(string tile, int generation)
    {
        if (!_activeGeneration.TryGetValue(tile, out int active) || active != generation)
            return false;
        return GetSession(tile).IsCurrent(generation);
    }

    public bool TryCompletePass(string tile, int generation)
    {
        if (!IsCurrentPass(tile, generation))
            return false;
        GetState(tile).MarkComplete();
        _activeGeneration.Remove(tile);
        return true;
    }

    public bool TryFailPass(string tile, int generation)
    {
        if (!IsCurrentPass(tile, generation))
            return false;
        GetState(tile).MarkFailed();
        _activeGeneration.Remove(tile);
        return true;
    }

    public void ResetState(string tile)
    {
        if (string.IsNullOrEmpty(tile))
            return;
        _activeGeneration.Remove(tile);
        if (_states.TryGetValue(tile, out MapTilePrefabTileLoadState state))
            state.Reset();
    }

    public void ResetAllStates()
    {
        _activeGeneration.Clear();
        foreach (KeyValuePair<string, MapTilePrefabTileLoadState> pair in _states)
            pair.Value.Reset();
    }

    public void ResetAllFailed()
    {
        foreach (KeyValuePair<string, MapTilePrefabTileLoadState> pair in _states)
        {
            if (pair.Value.CurrentPhase == MapTilePrefabTileLoadState.Phase.Failed)
                pair.Value.Reset();
        }
    }

    public void ResetFailed(IEnumerable<string> tiles)
    {
        if (tiles == null)
            return;
        foreach (string tile in tiles)
        {
            if (string.IsNullOrEmpty(tile))
                continue;
            if (!_states.TryGetValue(tile, out MapTilePrefabTileLoadState state))
                continue;
            if (state.CurrentPhase == MapTilePrefabTileLoadState.Phase.Failed)
                state.Reset();
        }
    }

    public void ResetFailedOutsideWanted(IReadOnlyList<string> wanted)
    {
        if (wanted == null)
            return;
        var keys = new List<string>(_states.Keys);
        for (int i = 0; i < keys.Count; i++)
        {
            string tile = keys[i];
            if (ContainsTile(wanted, tile))
                continue;
            MapTilePrefabTileLoadState state = _states[tile];
            if (state.CurrentPhase == MapTilePrefabTileLoadState.Phase.Failed)
                state.Reset();
        }
    }

    static bool ContainsTile(IReadOnlyList<string> wanted, string tile)
    {
        for (int i = 0; i < wanted.Count; i++)
        {
            if (wanted[i] == tile)
                return true;
        }

        return false;
    }

    VersionedWorkSession GetSession(string tile)
    {
        if (!_sessions.TryGetValue(tile, out VersionedWorkSession session))
        {
            session = new VersionedWorkSession();
            _sessions[tile] = session;
        }

        return session;
    }
}