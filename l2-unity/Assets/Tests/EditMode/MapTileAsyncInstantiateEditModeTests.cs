using NUnit.Framework;

public sealed class MapTileAsyncInstantiateEditModeTests
{
    [Test]
    public void StaticMeshes_uses_async_instantiate_policy()
    {
        Assert.IsTrue(MapTilePrefabInstantiatePolicy.PreferAsyncInstantiation("StaticMeshes"));
        Assert.IsFalse(MapTilePrefabInstantiatePolicy.PreferAsyncInstantiation("20_18_AmbientSounds"));
    }

    [Test]
    public void Prefab_tile_load_state_blocks_resnap_until_complete()
    {
        var state = new MapTilePrefabTileLoadState();
        Assert.IsFalse(state.AllowActorResnap);

        state.BeginInstantiate();
        Assert.IsFalse(state.AllowActorResnap);

        state.MarkComplete();
        Assert.IsTrue(state.AllowActorResnap);
    }

    [Test]
    public void Prefab_tile_load_cancel_blocks_resnap()
    {
        var state = new MapTilePrefabTileLoadState();
        state.BeginInstantiate();
        state.MarkCancelled();
        Assert.IsFalse(state.AllowActorResnap);
    }

    [Test]
    public void Tile_instantiate_session_cancel_invalidates_generation()
    {
        var session = new VersionedWorkSession();
        int generation = session.BeginNext();
        session.Cancel();
        Assert.IsFalse(session.IsCurrent(generation));
    }
}