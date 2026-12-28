using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public sealed partial class GameLifetimeScope
{
    void RegisterUiServices(IContainerBuilder builder)
    {
        RegisterIfFound<L2GameUI>(builder);
        RegisterIfFound<L2SlotManager>(builder);
        RegisterIfFound<DragIcon>(builder);
        RegisterLiveMono<ChatWindow>(builder);
        RegisterLiveMono<HtmlWindow>(builder);
        RegisterIfFound<DealerWindow>(builder);
        RegisterIfFound<MultiSellWindow>(builder);
        RegisterLateBound<TradeWindow>(builder);
        RegisterLateBound<TradeRequestWindow>(builder);
        RegisterLateBound<PartyInvitationWindow>(builder);
        RegisterLateBound<DialogBoxWindow>(builder);
        RegisterIfFound<PartyMemberListWindow>(builder);
        RegisterIfFound<EnchantWindow>(builder);
        RegisterIfFound<RecipeBookWindow>(builder);
        RegisterIfFound<CraftingItemWindow>(builder);
        RegisterIfFound<RecipeShopBrowseWindow>(builder);
        RegisterIfFound<RecipeShopManageWindow>(builder);
        RegisterIfFound<SkillLearnWindow>(builder);
        RegisterIfFound<DescriptionSkillWindow>(builder);
        RegisterLateBound<SkillListWindow>(builder);
        RegisterIfFound<ClanWindow>(builder);
        RegisterIfFound<ShowListWindow>(builder);
        RegisterIfFound<SeedInfoWindow>(builder);
        RegisterIfFound<SellCropListWindow>(builder);
        RegisterLiveMono<SkillbarWindow>(builder);
        RegisterLiveMono<SystemMessageWindow>(builder);
        RegisterLateBound<BufferPanel>(builder);
        RegisterIfFound<InventoryWindow>(builder);
        RegisterIfFound<DeadWindow>(builder);
        RegisterIfFound<StatusWindow>(builder);
        RegisterCharacterInfo(builder);

        builder.Register<PlayerSpawner>(Lifetime.Singleton);
        builder.Register<UserSpawner>(Lifetime.Singleton);
        builder.Register<NpcDecoCatalog>(Lifetime.Singleton);
        builder.Register<NpcDecoService>(Lifetime.Singleton);
        builder.Register<NpcSpawner>(Lifetime.Singleton);
        builder.Register<MonsterSpawner>(Lifetime.Singleton);
        builder.Register<ItemSpawner>(Lifetime.Singleton);
        builder.Register<ItemDropClickAreaService>(Lifetime.Singleton);
        builder.Register<ItemDropPicker>(Lifetime.Singleton);
        builder.Register<ItemDropGrpCatalog>(Lifetime.Singleton);
        builder.Register<ItemDropPrefabLoader>(Lifetime.Singleton);
        builder.Register<ItemDropMaterialService>(Lifetime.Singleton);
        builder.Register<ItemDropWeaponAligner>(Lifetime.Singleton);
        builder.Register<ItemDropVisualService>(Lifetime.Singleton);
        builder.Register<ItemDropPresentationService>(Lifetime.Singleton);
        builder.Register<PlayerPositionSender>(Lifetime.Singleton);
        builder.Register<L2PawnRange>(Lifetime.Singleton);
        builder.RegisterEntryPoint<EntityActionMachine>().AsSelf().As<IEntityActionRoster>();
        builder.RegisterEntryPoint<StriderRideService>().AsSelf();
        builder.RegisterEntryPoint<UnityChainTicker>();
        builder.Register(_ => new PlayerWorldApply(), Lifetime.Singleton);
        builder.Register<NpcWorldApply>(Lifetime.Singleton);
        builder.Register<MonsterWorldApply>(Lifetime.Singleton);
        builder.Register<UserWorldApply>(Lifetime.Singleton);
        builder.Register<WorldPacketApply>(Lifetime.Singleton);
        builder.Register<WorldDomainSink>(Lifetime.Singleton).As<IWorldDomainSink>().AsSelf();
        builder.Register<MessagePacketApply>(Lifetime.Singleton);
        builder.Register<GameRuntime>(Lifetime.Singleton);

        // #142 slice 3 pilot: packet applies constructed by the container rather than reached
        // through the static *ApplyIncomingPacketServices relay.
        builder.Register<CombatAttackApplyService>(Lifetime.Singleton);
        builder.Register<CombatDieApplyService>(Lifetime.Singleton);
        builder.Register<CombatTargetApplyService>(Lifetime.Singleton);
        builder.Register<StatusUpdateApplyService>(Lifetime.Singleton);
        builder.Register<DeleteObjectGroundApplyService>(Lifetime.Singleton);
        builder.Register<StatusApplyService>(Lifetime.Singleton);
        builder.Register<SkillApplyService>(Lifetime.Singleton);
        builder.Register<PresenceApplyService>(Lifetime.Singleton);
        builder.Register<InventoryApplyService>(Lifetime.Singleton);
        builder.Register<PartyApplyService>(Lifetime.Singleton);
        builder.Register<TradeApplyService>(Lifetime.Singleton);
        builder.Register<TradeRequestApplyService>(Lifetime.Singleton);

        builder.RegisterBuildCallback(container =>
        {
            int bindingScopeId = GameScopeBindingOwner.BeginScope(this);
            RequireSpawnedEntities(container);
            RequireVisibilityRoster(container);
            RequireEntityActionRoster(container);
            RequireMoveRoster(container);
            RequireNameplateRoster(container);
            RequireClickMasks(container);
            RequireCameraCollision(container);
            RequireCharacterInfo(container);
            RequirePlayerRebirth(container);
            RequireLocalPlayer(container);
            RequirePlayerPawn(container);
            RequirePlayerIntention(container);
            RequireWorldPlacement(container);
            PublishGameContainer(this, container);
            try
            {
                GameRuntime runtime = container.Resolve<GameRuntime>();
                container.Resolve<TargetClearOnEntityDiedListener>();
                container.Resolve<PlayerAttackClearOnEntityDiedListener>();
                WorldPacketApply worldApply = container.Resolve<WorldPacketApply>();
                MessagePacketApply messageApply = container.Resolve<MessagePacketApply>();
                IWorldDomainSink domain = container.Resolve<IWorldDomainSink>();
                runtime.BindApply(worldApply, messageApply);
                GameRuntimeBindApplyIncomingPacketServices.BindIncoming(
                    runtime: runtime,
                    worldApply: worldApply,
                    messageApply: messageApply,
                    domain: domain);
                World world = container.Resolve<World>();
                NetworkingPacketServices.Bind(
                    world: world,
                    worldApply: worldApply,
                    domain: domain,
                    manager: runtime.Manager,
                    player: runtime.Player,
                    events: runtime.Events);
                WorldApplyPacketServices.Bind(
                    player: runtime.Player,
                    bus: runtime.Bus,
                    gameWorld: world,
                    manager: runtime.Manager,
                    domain: domain,
                    worldApply: worldApply);
                ItemPacketServices.Bind(
                    gameWorld: world,
                    animations: runtime.Animations,
                    effects: runtime.Effects);
                AnimationPacketServices.Bind(
                    animations: runtime.Animations,
                    applyQueue: container.Resolve<PacketApplyQueue>(),
                    striderRide: container.Resolve<StriderRideService>());
                ActionAvailabilityPacketServices.Bind(
                    availability: container.Resolve<InterludeActionAvailabilityService>());
                StatsConverter statsConverter = container.Resolve<StatsConverter>();
                StatsConverterPacketServices.Bind(converter: statsConverter);
                CombatPacketServices.Bind(statsConverter: statsConverter);
                ServicePacketServices.Bind(statsConverter: statsConverter);
                MoveCostLog.Wire(world);

                // #142 slice 3: hand NetSession the container-built applies via [Inject].
                // NetSession lives outside the scope, so it must be injected explicitly.
                NetSession netSession = NetworkingPacketServices.Session;
                if (netSession == null)
                {
                    throw new InvalidOperationException(
                        "[GameLifetimeScope] NetSession not bound — AppLifetimeScope must create the DDOL session host before the game scope builds.");
                }

                NetworkingPacketServices.Bind(session: netSession);
                container.InjectGameObject(netSession.gameObject);
                ApplyServices.Bind(
                    inventory: container.Resolve<InventoryApplyService>(),
                    status: container.Resolve<StatusApplyService>());
                if (App.Container != null)
                    WireAppScopeEventProcessor(worldApply);

                if (App.Container != null)
                    WireAppScopeLobbyFlow(container, domain, worldApply, runtime);

                GameScopeBindingOwner.MarkBuildCompleted(this, bindingScopeId);
            }
            catch (Exception ex)
            {
                Debug.LogError("GameLifetimeScope BindGame failed: " + ex);
                ClearPublishedGameContainer(this);
                GameLifetimeScope broken = UnityEngine.Object.FindFirstObjectByType<GameLifetimeScope>();
                if (broken != null)
                    UnityEngine.Object.DestroyImmediate(broken.gameObject);
            }
        });
    }

    /// <summary>
    /// Register the scene <see cref="CharacterInfoWindow"/> as <see cref="ICharacterInfoValues"/> (#131 S38p).
    /// </summary>
    void RegisterCharacterInfo(IContainerBuilder builder)
    {
        CharacterInfoWindow found = UnityEngine.Object.FindFirstObjectByType<CharacterInfoWindow>(FindObjectsInactive.Include);
        if (found == null)
        {
            throw new InvalidOperationException(
                "[GameLifetimeScope] ICharacterInfoValues missing — RegisterCharacterInfo found no CharacterInfoWindow in loaded scenes.");
        }

        builder.RegisterComponent(found).AsSelf().As<ICharacterInfoValues>();
    }

    static void WireAppScopeEventProcessor(WorldPacketApply worldApply)
    {
        try
        {
            EventProcessor events = App.Container.Resolve<EventProcessor>();
            events.WireGameApply(worldApply);
        }
        catch (VContainerException ex)
        {
            Debug.LogError(
                "[GameLifetimeScope] EventProcessor missing from App scope — WireGameApply did not run. " + ex.Message);
            throw;
        }
    }

    static void WireAppScopeLobbyFlow(
        IObjectResolver gameContainer,
        IWorldDomainSink domain,
        WorldPacketApply worldApply,
        GameRuntime runtime)
    {
        try
        {
            LobbyFlowController lobby = App.Container.Resolve<LobbyFlowController>();
            lobby.WireGame(
                gameContainer.Resolve<World>(),
                domain,
                worldApply,
                gameContainer.Resolve<PacketApplyQueue>(),
                runtime.Ui);
            GameManager manager = App.Container.Resolve<GameManager>();
            if (runtime.Ui != null)
                manager.WireGameUi(runtime.Ui);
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

    static void RequireCharacterInfo(IObjectResolver container)
    {
        ICharacterInfoValues values;
        try
        {
            values = container.Resolve<ICharacterInfoValues>();
        }
        catch (VContainerException ex)
        {
            if (ex.InvalidType == typeof(ICharacterInfoValues))
            {
                throw new InvalidOperationException(
                    "[GameLifetimeScope] ICharacterInfoValues missing — CharacterInfoWindow was not registered as ICharacterInfoValues.",
                    ex);
            }

            throw;
        }

        if (values is CharacterInfoWindow)
            return;

        throw new InvalidOperationException(
            "[GameLifetimeScope] ICharacterInfoValues is not a CharacterInfoWindow — CharacterInfoWindow was not registered as ICharacterInfoValues.");
    }
}
