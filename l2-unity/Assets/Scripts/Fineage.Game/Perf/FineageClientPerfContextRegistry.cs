using System;

/// <summary>Gameplay context providers (world entities, tile, ping) without scanning the scene graph.</summary>
public static class FineageClientPerfContextRegistry
{
    static Func<int> _spawnedEntityCount;
    static Func<int> _visiblePawnCount;
    static Func<FineagePerfWorldContext> _custom;

    public static void Bind(
        Func<int> spawnedEntityCount = null,
        Func<int> visiblePawnCount = null,
        Func<FineagePerfWorldContext> custom = null)
    {
        if (spawnedEntityCount != null)
            _spawnedEntityCount = spawnedEntityCount;
        if (visiblePawnCount != null)
            _visiblePawnCount = visiblePawnCount;
        if (custom != null)
            _custom = custom;
    }

    public static void Clear()
    {
        _spawnedEntityCount = null;
        _visiblePawnCount = null;
        _custom = null;
    }

    public static FineagePerfWorldContext Resolve()
    {
        if (_custom != null)
            return _custom();

        return new FineagePerfWorldContext(
            false,
            0,
            0,
            0,
            string.Empty,
            string.Empty,
            _spawnedEntityCount != null ? _spawnedEntityCount() : 0,
            _visiblePawnCount != null ? _visiblePawnCount() : 0,
            FineageZoneRttRegistry.Read());
    }
}