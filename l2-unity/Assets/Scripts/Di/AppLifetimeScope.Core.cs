using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public sealed partial class AppLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        Install(builder);
        RegisterBootstrapZoneSessionClipAudio(builder);
    }

    /// <summary>
    /// Registrations <see cref="Configure"/> uses. EditMode builds from here
    /// so a deferred <see cref="LifetimeScope.Awake"/> is not the only path.
    /// </summary>
    public void Install(IContainerBuilder builder)
    {
        RegisterAppEventProcessor(builder);
        RegisterGameManager(builder);
        RegisterSceneLoader(builder);
        AppScopeCycleSafeRegistration.Register(this, builder);

        builder.Register<TableInitializer>(Lifetime.Singleton).AsSelf().As<ITableInitializer>();
        builder.Register<IconManager>(Lifetime.Singleton);
        builder.Register<LobbyFlowController>(Lifetime.Singleton).AsSelf().As<ILobbySession>();

        builder.Register<EventProcessorApplyPump>(Lifetime.Singleton).As<IMainThreadApplyPump>();
        builder.Register<FineageZoneTransport>(Lifetime.Singleton).As<IZoneTransport>();
        MotionPipelineRegistration.Register(builder);
        RegisterDatTables(builder);

        builder.RegisterBuildCallback(container =>
        {
            AnimationManager animations = RequireAnimationRoster(container);
            RequireAnimationManager(container);
            RequireSharedMoveRoster(container);
            RequireEventQueue(container);
            RequireGameManager(container);
            // Instantiates DDOL Sound prefab → AudioService.Awake → AudioPacketServices.Service.
            // Must run before container.Resolve<IZoneSessionClipAudio>() in this callback.
            AudioSessionBootstrap.EnsureSession();
            App.Container = container;
            AnimationManager.Bind(animations);
            LogongrpTable.Bind(container.Resolve<LogongrpTable>());
            ItemNameTable.Bind(container.Resolve<ItemNameTable>());
            SkillgrpTable.Bind(container.Resolve<SkillgrpTable>());
            ArmorgrpTable.Bind(container.Resolve<ArmorgrpTable>());
            EtcItemgrpTable.Bind(container.Resolve<EtcItemgrpTable>());
            WeapongrpTable.Bind(container.Resolve<WeapongrpTable>());
            NpcgrpTable.Bind(container.Resolve<NpcgrpTable>());
            NpcNameTable.Bind(container.Resolve<NpcNameTable>());
            ActionNameTable.Bind(container.Resolve<ActionNameTable>());
            SkillNameTable.Bind(container.Resolve<SkillNameTable>());
            IZoneTransport transport = container.Resolve<IZoneTransport>();
            ZoneCommands.Bind(transport);
            // Single NetSession host owned by composition root (GPT A02) — not FineageZoneTransport.Ensure.
            NetSession netSession = NetSession.CreateForCompositionRoot(container.Resolve<IZoneSessionClipAudio>());
            NetworkingPacketServices.Bind(session: netSession);
            IGameManager manager = container.Resolve<IGameManager>();
            GameManager gameManager = container.Resolve<GameManager>();
            LobbyRosterLoginStartupBridge.AttachTo(gameManager.gameObject);
            LoginClient login = container.Resolve<LoginClient>();
            EventProcessor events = container.Resolve<EventProcessor>();
            _boundTransport = transport;
            _boundManager = manager;
            _boundGameManager = gameManager;
            _boundLogin = login;
            _boundEvents = events;
            _boundSession = netSession;
            NetGameHost.Bind(manager);
            _onDisconnected = HandleTransportDisconnected;
            transport.OnDisconnected += _onDisconnected;
            AppLoginSessionApplyIncomingPacketServices.BindApp(
                container.Resolve<GameClient>(),
                login,
                gameManager,
                container.Resolve<PacketApplyQueue>(),
                events);
            // NetworkingPacketServices.Bind(manager) already done in BindApp above; session bound above.
            LobbyFlowLog.Wire(() => manager == null || manager.GameState < GameState.IN_GAME);
        });
    }

    /// <summary>
    /// Resolved in the app build callback after <see cref="AudioSessionBootstrap.EnsureSession"/>.
    /// Production: called from <see cref="Configure"/> after <see cref="Install"/>.
    /// EditMode graph tests call <see cref="Install"/> only and register <see cref="IZoneSessionClipAudio"/> themselves.
    /// </summary>
    sealed class LivePacketZoneClipAudio : IZoneSessionClipAudio
    {
        internal static readonly LivePacketZoneClipAudio Instance = new LivePacketZoneClipAudio();

        public void EndZoneSession() => AudioPacketServices.Service?.EndZoneSession();
    }

    internal static void RegisterBootstrapZoneSessionClipAudio(IContainerBuilder builder)
    {
        builder.Register<IZoneSessionClipAudio>(resolver =>
        {
            if (AudioPacketServices.Service == null)
            {
                throw new InvalidOperationException(
                    "[AppLifetimeScope] AudioPacketServices.Service is null when resolving IZoneSessionClipAudio. " +
                    "AudioSessionBootstrap.EnsureSession must run in the app build callback before NetSession is created.");
            }

            return LivePacketZoneClipAudio.Instance;
        }, Lifetime.Singleton);
    }

    static AnimationManager RequireAnimationRoster(IObjectResolver container)
    {
        IAnimationRoster roster;
        try
        {
            roster = container.Resolve<IAnimationRoster>();
        }
        catch (VContainerException ex)
        {
            if (ex.InvalidType == typeof(IAnimationRoster))
            {
                throw new InvalidOperationException(
                    "[AppLifetimeScope] IAnimationRoster missing — AnimationManager was not registered as IAnimationRoster.",
                    ex);
            }

            throw;
        }

        AnimationManager animations = roster as AnimationManager;
        if (animations == null)
        {
            throw new InvalidOperationException(
                "[AppLifetimeScope] IAnimationRoster is not an AnimationManager — AnimationManager was not registered as IAnimationRoster.");
        }

        return animations;
    }

    static void RequireAnimationManager(IObjectResolver container)
    {
        IAnimationManager manager;
        try
        {
            manager = container.Resolve<IAnimationManager>();
        }
        catch (VContainerException ex)
        {
            if (ex.InvalidType == typeof(IAnimationManager))
            {
                throw new InvalidOperationException(
                    "[AppLifetimeScope] IAnimationManager missing — AnimationManager was not registered as IAnimationManager.",
                    ex);
            }

            throw;
        }

        if (manager is AnimationManager)
            return;

        throw new InvalidOperationException(
            "[AppLifetimeScope] IAnimationManager is not an AnimationManager — AnimationManager was not registered as IAnimationManager.");
    }

    static void RequireSharedMoveRoster(IObjectResolver container)
    {
        IMoveRoster roster;
        try
        {
            roster = container.Resolve<IMoveRoster>();
        }
        catch (VContainerException ex)
        {
            if (ex.InvalidType == typeof(IMoveRoster))
            {
                throw new InvalidOperationException(
                    "[AppLifetimeScope] IMoveRoster missing — SharedMoveRoster was not registered as IMoveRoster.",
                    ex);
            }

            throw;
        }

        if (roster is SharedMoveRoster)
            return;

        throw new InvalidOperationException(
            "[AppLifetimeScope] IMoveRoster is not a SharedMoveRoster — SharedMoveRoster was not registered as IMoveRoster.");
    }

    static void RequireEventQueue(IObjectResolver container)
    {
        IEventQueue queue;
        try
        {
            queue = container.Resolve<IEventQueue>();
        }
        catch (VContainerException ex)
        {
            if (ex.InvalidType == typeof(IEventQueue))
            {
                throw new InvalidOperationException(
                    "[AppLifetimeScope] IEventQueue missing — EventProcessor was not registered as IEventQueue.",
                    ex);
            }

            throw;
        }

        if (queue is EventProcessor)
            return;

        throw new InvalidOperationException(
            "[AppLifetimeScope] IEventQueue is not an EventProcessor — EventProcessor was not registered as IEventQueue.");
    }

    static void RequireGameManager(IObjectResolver container)
    {
        IGameManager manager;
        try
        {
            manager = container.Resolve<IGameManager>();
        }
        catch (VContainerException ex)
        {
            if (ex.InvalidType == typeof(IGameManager))
            {
                throw new InvalidOperationException(
                    "[AppLifetimeScope] IGameManager missing — GameManager was not registered as IGameManager.",
                    ex);
            }

            throw;
        }

        if (manager is GameManager)
            return;

        throw new InvalidOperationException(
            "[AppLifetimeScope] IGameManager is not a GameManager — GameManager was not registered as IGameManager.");
    }
}
