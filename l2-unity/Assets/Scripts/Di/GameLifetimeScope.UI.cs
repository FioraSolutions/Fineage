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
                World world = container.Resolve<World>();
                var bindContext = new GameScopeBindContext
                {
                    Scope = this,
                    Container = container,
                    BindingScopeId = bindingScopeId,
                    Runtime = runtime,
                    World = world,
                    WorldApply = worldApply,
                    MessageApply = messageApply,
                    Domain = domain,
                };
                GameScopePacketServicesRegistry.BindGameScope(bindContext);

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
