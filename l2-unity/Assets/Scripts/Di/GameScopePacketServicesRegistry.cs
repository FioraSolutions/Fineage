using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

/// <summary>
/// Explicit (Bind, Unbind) registry for game-scope static bridges (#2825).
/// <see cref="GameLifetimeScope"/> build callbacks must call <see cref="BindGameScope"/> only through this table.
/// </summary>
public static class GameScopePacketServicesRegistry
{
    /// <summary>Assembly-CSharp-Editor fault injection for teardown isolation tests.</summary>
    internal static int FaultInjectionUnbindStepIndex = -1;

    static readonly (string Name, Action<GameScopeBindContext> Bind, Action Unbind)[] Steps =
    {
        (
            "GameScopeApplyGeneration+EventProcessor.WorldApply",
            null,
            InvalidateGameScopedQueuedApplies),
        (
            "GameRuntimeBindApplyIncomingPacketServices",
            BindGameRuntimeIncoming,
            LocatorApplyIncomingPacketServices.UnbindGameScope),
        ("NetworkingPacketServices", BindNetworking, NetworkingPacketServices.UnbindGameScope),
        ("WorldApplyPacketServices", BindWorldApply, WorldApplyPacketServices.UnbindGameScope),
        ("ItemPacketServices", BindItem, ItemPacketServices.UnbindGameScope),
        ("AnimationPacketServices", BindAnimation, AnimationPacketServices.UnbindGameScope),
        ("ActionAvailabilityPacketServices", BindActionAvailability, ActionAvailabilityPacketServices.UnbindGameScope),
        ("StatsConverterPacketServices", BindStatsConverter, StatsConverterPacketServices.UnbindGameScope),
        ("CombatPacketServices", BindCombat, CombatPacketServices.UnbindGameScope),
        ("ServicePacketServices", BindService, ServicePacketServices.UnbindGameScope),
        ("MoveCostLog", ctx => MoveCostLog.Wire(ctx.World), null),
        ("NetSession.Inject", BindNetSessionInject, null),
        ("ApplyServices", BindApplyServices, ApplyServices.Reset),
        ("WireAppScopeEventProcessor+LobbyFlow", WireAppScopeEventProcessor, null),
        ("SharedMoveRoster.ClearSceneBinding", null, ClearSharedMoveScene),
    };

    public static IReadOnlyList<(string Name, Action Unbind)> RegisteredUnbindSteps => BuildUnbindList();

    public static void BindGameScope(GameScopeBindContext context)
    {
        if (context == null)
            throw new ArgumentNullException(nameof(context));

        for (int i = 0; i < Steps.Length; i++)
        {
            Action<GameScopeBindContext> bind = Steps[i].Bind;
            if (bind == null)
                continue;
            bind(context);
        }
    }

    public static void TeardownIfOwner(GameLifetimeScope scope)
    {
        if (!GameScopeBindingOwner.ShouldTeardown(scope))
            return;

        if (scope.GameScopeTeardownRan)
            return;

        scope.MarkGameScopeTeardownRan();

        var failures = new List<Exception>();
        for (int i = 0; i < Steps.Length; i++)
        {
            (string name, _, Action unbind) = Steps[i];
            if (unbind == null)
                continue;

            try
            {
                if (i == FaultInjectionUnbindStepIndex)
                    throw new InvalidOperationException(
                        "[GameScopePacketServicesRegistry] FaultInjectionUnbindStepIndex=" + i);

                unbind();
            }
            catch (Exception ex)
            {
                failures.Add(ex);
                Debug.LogException(ex);
            }
        }

        if (failures.Count > 0)
        {
            Debug.LogError(
                "[GameScopePacketServicesRegistry] Teardown completed with "
                + failures.Count
                + " failing step(s). See logged exceptions above.");
        }
    }

    static List<(string Name, Action Unbind)> BuildUnbindList()
    {
        var list = new List<(string, Action)>();
        for (int i = 0; i < Steps.Length; i++)
        {
            Action unbind = Steps[i].Unbind;
            if (unbind != null)
                list.Add((Steps[i].Name, unbind));
        }

        return list;
    }

    static void BindGameRuntimeIncoming(GameScopeBindContext ctx)
    {
        ctx.Runtime.BindApply(ctx.WorldApply, ctx.MessageApply);
        GameRuntimeBindApplyIncomingPacketServices.BindIncoming(
            runtime: ctx.Runtime,
            worldApply: ctx.WorldApply,
            messageApply: ctx.MessageApply,
            domain: ctx.Domain);
    }

    static void BindNetworking(GameScopeBindContext ctx)
    {
        NetworkingPacketServices.Bind(
            world: ctx.World,
            worldApply: ctx.WorldApply,
            domain: ctx.Domain,
            manager: ctx.Runtime.Manager,
            player: ctx.Runtime.Player,
            events: ctx.Runtime.Events);
    }

    static void BindWorldApply(GameScopeBindContext ctx)
    {
        WorldApplyPacketServices.Bind(
            player: ctx.Runtime.Player,
            bus: ctx.Runtime.Bus,
            gameWorld: ctx.World,
            manager: ctx.Runtime.Manager,
            domain: ctx.Domain,
            worldApply: ctx.WorldApply);
    }

    static void BindItem(GameScopeBindContext ctx)
    {
        ItemPacketServices.Bind(
            gameWorld: ctx.World,
            animations: ctx.Runtime.Animations,
            effects: ctx.Runtime.Effects);
    }

    static void BindAnimation(GameScopeBindContext ctx)
    {
        AnimationPacketServices.Bind(
            animations: ctx.Runtime.Animations,
            applyQueue: ctx.Container.Resolve<PacketApplyQueue>(),
            striderRide: ctx.Container.Resolve<StriderRideService>());
    }

    static void BindActionAvailability(GameScopeBindContext ctx)
    {
        ActionAvailabilityPacketServices.Bind(
            availability: ctx.Container.Resolve<InterludeActionAvailabilityService>());
    }

    static void BindStatsConverter(GameScopeBindContext ctx)
    {
        StatsConverter converter = ctx.Container.Resolve<StatsConverter>();
        StatsConverterPacketServices.Bind(converter: converter);
        ctx.StatsConverter = converter;
    }

    static void BindCombat(GameScopeBindContext ctx) =>
        CombatPacketServices.Bind(statsConverter: ctx.StatsConverter);

    static void BindService(GameScopeBindContext ctx) =>
        ServicePacketServices.Bind(statsConverter: ctx.StatsConverter);

    static void BindNetSessionInject(GameScopeBindContext ctx)
    {
        NetSession netSession = NetworkingPacketServices.Session;
        if (netSession == null)
        {
            throw new InvalidOperationException(
                "[GameLifetimeScope] NetSession not bound — AppLifetimeScope must create the DDOL session host before the game scope builds.");
        }

        NetworkingPacketServices.Bind(session: netSession);
        ctx.Container.InjectGameObject(netSession.gameObject);
    }

    static void BindApplyServices(GameScopeBindContext ctx)
    {
        ApplyServices.Bind(
            inventory: ctx.Container.Resolve<InventoryApplyService>(),
            status: ctx.Container.Resolve<StatusApplyService>());
    }

    static void WireAppScopeEventProcessor(GameScopeBindContext ctx)
    {
        if (App.Container == null)
            return;

        try
        {
            EventProcessor events = App.Container.Resolve<EventProcessor>();
            events.WireGameApply(ctx.WorldApply);
        }
        catch (VContainerException ex)
        {
            Debug.LogError(
                "[GameLifetimeScope] EventProcessor missing from App scope — WireGameApply did not run. " + ex.Message);
            throw;
        }

        try
        {
            LobbyFlowController lobby = App.Container.Resolve<LobbyFlowController>();
            lobby.WireGame(
                ctx.Container.Resolve<World>(),
                ctx.Domain,
                ctx.WorldApply,
                ctx.Container.Resolve<PacketApplyQueue>(),
                ctx.Runtime.Ui);
            GameManager manager = App.Container.Resolve<GameManager>();
            if (ctx.Runtime.Ui != null)
                manager.WireGameUi(ctx.Runtime.Ui);
            else
                Debug.LogError(
                    "[GameLifetimeScope] L2GameUI missing — GameRuntime.Ui was not registered, so GameManager has no game loading UI.");
        }
        catch (VContainerException ex)
        {
            Debug.LogError(
                "[GameLifetimeScope] App-scope lobby/game wiring failed — LobbyFlowController or GameManager was not resolved. "
                + ex.Message);
            throw;
        }
    }

    static void InvalidateGameScopedQueuedApplies()
    {
        GameScopeApplyGeneration.BumpForGameScopeTeardown();
        EventProcessor.ClearGameScopeWorldApplyWire();
    }

    static void ClearSharedMoveScene()
    {
        if (!App.HasContainer)
            return;

        IMoveRoster roster = App.Resolve<IMoveRoster>();
        if (roster is SharedMoveRoster shared)
            shared.ClearSceneBinding();
    }
}