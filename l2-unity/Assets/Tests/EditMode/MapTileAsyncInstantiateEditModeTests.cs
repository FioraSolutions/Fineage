using NUnit.Framework;

public sealed class MapTileAsyncInstantiateEditModeTests
{
    [Test]
    public void StaticMeshes_uses_async_instantiate_policy_and_tile_prefixed_aliases()
    {
        Assert.IsTrue(MapTilePrefabInstantiatePolicy.PreferAsyncInstantiation("StaticMeshes"));
        Assert.IsTrue(MapTilePrefabInstantiatePolicy.MatchesPartName("21_19_StaticMeshes", "StaticMeshes"));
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
        Assert.AreEqual(MapTileActorResnapOutcome.Completed, MapTileActorResnapGate.Evaluate(state));
    }

    [Test]
    public void Idle_scene_loaded_tile_allows_resnap_when_caller_tile_present()
    {
        var state = new MapTilePrefabTileLoadState();
        var context = new MapTileActorResnapContext
        {
            CallerTilePresent = true,
            PrefabTileRootRegistered = false,
            LoadedAsUnitySceneTile = true
        };
        Assert.AreEqual(MapTileActorResnapOutcome.Completed, MapTileActorResnapGate.Evaluate(state, context));
    }

    [Test]
    public void Idle_cached_prefab_tile_allows_resnap_when_prefab_root_registered()
    {
        var state = new MapTilePrefabTileLoadState();
        state.MarkReadyWithoutInstantiatePass();
        var context = new MapTileActorResnapContext
        {
            CallerTilePresent = true,
            PrefabTileRootRegistered = true,
            LoadedAsUnitySceneTile = false
        };
        Assert.AreEqual(MapTileActorResnapOutcome.Completed, MapTileActorResnapGate.Evaluate(state, context));
    }

    [Test]
    public void Idle_without_prefab_or_scene_context_stays_blocked()
    {
        var state = new MapTilePrefabTileLoadState();
        var context = new MapTileActorResnapContext
        {
            CallerTilePresent = true,
            PrefabTileRootRegistered = false,
            LoadedAsUnitySceneTile = false
        };
        Assert.AreEqual(MapTileActorResnapOutcome.BlockedNotReady, MapTileActorResnapGate.Evaluate(state, context));
    }

    [Test]
    public void Prefab_tile_load_cancel_yields_resnap_cancelled_without_failure()
    {
        var state = new MapTilePrefabTileLoadState();
        state.BeginInstantiate();
        state.MarkCancelled();
        Assert.IsFalse(state.AllowActorResnap);
        Assert.AreEqual(MapTileActorResnapOutcome.Cancelled, MapTileActorResnapGate.Evaluate(state));
    }

    [Test]
    public void Prefab_tile_load_failed_yields_resnap_failed()
    {
        var state = new MapTilePrefabTileLoadState();
        state.BeginInstantiate();
        state.MarkFailed();
        Assert.AreEqual(MapTileActorResnapOutcome.Failed, MapTileActorResnapGate.Evaluate(state));
    }

    [Test]
    public void Per_tile_cancel_on_tile_a_does_not_reset_tile_b_state()
    {
        var coordinator = new MapTilePerTileLoadCoordinator();
        int genA = coordinator.BeginInstantiatePass("20_18", out _);
        coordinator.BeginInstantiatePass("21_19", out _);

        coordinator.CancelInstantiatePass("20_18");

        Assert.IsFalse(coordinator.IsCurrentPass("20_18", genA));
        Assert.AreEqual(
            MapTilePrefabTileLoadState.Phase.Cancelled,
            coordinator.GetState("20_18").CurrentPhase);
        Assert.AreEqual(
            MapTilePrefabTileLoadState.Phase.Instantiating,
            coordinator.GetState("21_19").CurrentPhase);
    }

    [Test]
    public void Stale_generation_cannot_complete_or_fail_current_pass()
    {
        var coordinator = new MapTilePerTileLoadCoordinator();
        int first = coordinator.BeginInstantiatePass("20_18", out _);
        coordinator.BeginInstantiatePass("20_18", out _);

        Assert.IsFalse(coordinator.TryCompletePass("20_18", first));
        Assert.IsFalse(coordinator.TryFailPass("20_18", first));
        Assert.AreEqual(
            MapTilePrefabTileLoadState.Phase.Instantiating,
            coordinator.GetState("20_18").CurrentPhase);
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