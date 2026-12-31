using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

/// <summary>
/// Explicit (Bind, Unbind) registry for game-scope static bridges (#2825).
/// <see cref="GameLifetimeScope"/> build callbacks must call <see cref="BindGameScope"/> only through this table.
/// </summary>
public static class GameScopePacketServicesRegistry
{
    internal delegate void UnbindStepRunner(int stepIndex, string stepName, Action unbind);

    static readonly (string Name, Action<GameScopeBindContext> Bind, Action Unbind)[] Steps =
    {
        ("GameScopeApplyGeneration.Bump", null, BumpGameScopedGeneration),
        (
            "GameRuntimeBindApplyIncomingPacketServices",
            BindGameRuntimeIncoming,
            LocatorApplyIncomingPacketServices.UnbindGameScope),
        ("NetworkingPacketServices", BindNetworking, NetworkingPacketServices.UnbindGameScope),
        ("ControllerPacketServices", BindController, ControllerPacketServices.UnbindGameScope),
        ("GamePacketServices", BindGamePacketServices, GamePacketServices.UnbindGameScope),
        ("DomainPacketServices", BindDomainPacketServices, DomainPacketServices.UnbindGameScope),
        ("WorldApplyPacketServices", BindWorldApply, WorldApplyPacketServices.UnbindGameScope),
        ("ItemPacketServices", BindItem, ItemPacketServices.UnbindGameScope),
        ("AnimationPacketServices", BindAnimation, AnimationPacketServices.UnbindGameScope),
        ("ActionAvailabilityPacketServices", BindActionAvailability, ActionAvailabilityPacketServices.UnbindGameScope),
        ("StatsConverterPacketServices", BindStatsConverter, StatsConverterPacketServices.UnbindGameScope),
        ("CombatPacketServices", BindCombat, CombatPacketServices.UnbindGameScope),
        ("ServicePacketServices", BindService, ServicePacketServices.UnbindGameScope),
        ("SkillCastPipelinePacketServices", null, SkillCastPipelinePacketServices.UnbindGameScope),
        ("VisibilityPacketServices", null, VisibilityPacketServices.UnbindGameScope),
        ("ZoneTransitionPacketServices", null, ZoneTransitionPacketServices.UnbindGameScope),
        ("MoveCostLog", ctx => MoveCostLog.Wire(ctx.World), MoveCostLog.Unwire),
        ("NetSession.Inject", BindNetSessionInject, null),
        ("ApplyServices", BindApplyServices, ApplyServices.Reset),
        ("EventProcessor.WireGameApply", BindAppEventProcessorWire, EventProcessor.ClearGameScopeWorldApplyWire),
        ("LobbyFlowController.WireGame", BindLobbyFlowWire, UnwireLobbyFlow),
        ("GameManager.WireGameUi", BindGameManagerGameUiWire, UnwireGameManagerGameUi),
        ("SharedMoveRoster.ClearSceneBinding", null, ClearSharedMoveScene),
    };

    public static void BindGameScope(GameScopeBindContext context)
    {
        if (context == null)
            throw new ArgumentNullException(nameof(context));

        for (int i = 0; i < Steps.Length; i++)
        {
            Action<GameScopeBindContext> bind = Steps[i].Bind;
            if (bind != null)
                bind(context);
        }
    }

    public static void TeardownIfOwner(GameLifetimeScope scope) =>
        TeardownIfOwner(scope, stepRunner: null);

    internal static void TeardownIfOwner(GameLifetimeScope scope, UnbindStepRunner stepRunner)
    {
        if (!GameScopeBindingOwner.ShouldTeardown(scope))
            return;

        if (scope.GameScopeTeardownRan)
            return;

        scope.MarkGameScopeTeardownRan();
        RunUnbindSteps(stepRunner);
    }

    static void RunUnbindSteps(UnbindStepRunner stepRunner)
    {
        var failures = new List<Exception>();
        for (int i = 0; i < Steps.Length; i++)
        {
            (string name, _, Action unbind) = Steps[i];
            if (unbind == null)
                continue;

            try
            {
                if (stepRunner != null)
                    stepRunner(i, name, unbind);
                else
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

    static void BindController(GameScopeBindContext ctx)
    {
        GameRuntime runtime = ctx.Runtime;
        ControllerPacketServices.Bind(
            gameWorld: ctx.World,
            player: runtime.Player,
            targets: runtime.Targets,
            input: runtime.Input,
            clicks: runtime.Clicks,
            animations: runtime.Animations,
            moves: runtime.Moves,
            effects: runtime.Effects,
            buffer: runtime.Buffer,
            dead: runtime.Dead,
            bus: runtime.Bus,
            positionValidation: runtime.PositionValidation);
    }

    static void BindGamePacketServices(GameScopeBindContext ctx)
    {
        GameRuntime runtime = ctx.Runtime;
        GamePacketServices.Bind(
            gameWorld: ctx.World,
            bus: runtime.Bus,
            manager: runtime.Manager,
            animations: runtime.Animations);
    }

    static void BindDomainPacketServices(GameScopeBindContext ctx) { }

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

    static void BindAppEventProcessorWire(GameScopeBindContext ctx)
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
    }

    static void BindLobbyFlowWire(GameScopeBindContext ctx)
    {
        if (App.Container == null)
            return;

        try
        {
            LobbyFlowController lobby = App.Container.Resolve<LobbyFlowController>();
            lobby.WireGame(
                ctx.World,
                ctx.Domain,
                ctx.WorldApply,
                ctx.Container.Resolve<PacketApplyQueue>(),
                ctx.Runtime.Ui);
        }
        catch (VContainerException ex)
        {
            Debug.LogError(
                "[GameLifetimeScope] LobbyFlowController missing from App scope — WireGame did not run. " + ex.Message);
            throw;
        }
    }

    static void BindGameManagerGameUiWire(GameScopeBindContext ctx)
    {
        if (App.Container == null)
            return;

        try
        {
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
                "[GameLifetimeScope] GameManager missing from App scope — WireGameUi did not run. " + ex.Message);
            throw;
        }
    }

    static void UnwireLobbyFlow()
    {
        if (App.Container == null)
            return;

        try
        {
            LobbyFlowController lobby = App.Container.Resolve<LobbyFlowController>();
            lobby.UnwireGame();
        }
        catch (VContainerException ex)
        {
            Debug.LogError(
                "[GameScopePacketServicesRegistry] LobbyFlowController missing during UnwireGame. " + ex.Message);
        }
    }

    static void UnwireGameManagerGameUi()
    {
        if (App.Container == null)
            return;

        try
        {
            GameManager manager = App.Container.Resolve<GameManager>();
            manager.UnwireGameUi();
        }
        catch (VContainerException ex)
        {
            Debug.LogError(
                "[GameScopePacketServicesRegistry] GameManager missing during UnwireGameUi. " + ex.Message);
        }
    }

    static void BumpGameScopedGeneration() =>
        GameScopeApplyGeneration.BumpForGameScopeTeardown();

    static void ClearSharedMoveScene()
    {
        if (!App.HasContainer)
            return;

        IMoveRoster roster = App.Resolve<IMoveRoster>();
        if (roster is SharedMoveRoster shared)
            shared.ClearSceneBinding();
    }
}