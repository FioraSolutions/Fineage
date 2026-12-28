using System;
using VContainer;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controller-layer access to game services with [Inject] wiring and live/peer fallback (#142).
/// </summary>
public static class ControllerPacketServices
{
    private static World _gameWorld;
    private static PlayerController _player;
    private static TargetManager _targets;
    private static InputManager _input;
    private static ClickManager _clicks;
    private static IAnimationManager _animations;
    private static IMoveAllCharacters _moves;
    private static EffectManager _effects;
    private static BufferPanel _buffer;
    private static DeadWindow _dead;
    private static EventBus _bus;
    private static PositionValidationController _positionValidation;

    public static void Bind(
        World gameWorld = null,
        PlayerController player = null,
        TargetManager targets = null,
        InputManager input = null,
        ClickManager clicks = null,
        IAnimationManager animations = null,
        IMoveAllCharacters moves = null,
        EffectManager effects = null,
        BufferPanel buffer = null,
        DeadWindow dead = null,
        EventBus bus = null,
        PositionValidationController positionValidation = null)
    {
        if (gameWorld != null)
            _gameWorld = gameWorld;
        if (player != null)
            _player = player;
        if (targets != null)
            _targets = targets;
        if (input != null)
            _input = input;
        if (clicks != null)
            _clicks = clicks;
        if (animations != null)
            _animations = animations;
        if (moves != null)
            _moves = moves;
        if (effects != null)
            _effects = effects;
        if (buffer != null)
            _buffer = buffer;
        if (dead != null)
            _dead = dead;
        if (bus != null)
            _bus = bus;
        if (positionValidation != null)
            _positionValidation = positionValidation;
    }

#if UNITY_EDITOR
    /// <summary>EditMode: clear a test <see cref="GameWorld"/> override (<see cref="Bind"/> ignores null).</summary>
    public static void EditorClearGameWorldBinding() => _gameWorld = null;

    /// <summary>EditMode: clear bound moves so <see cref="Moves"/> does not reuse a prior test roster.</summary>
    public static void EditorClearMovesBinding() => _moves = null;
#endif

    public static World GameWorld
    {
        get
        {
            World cached = UnityStaticRef.Alive(_gameWorld);
            if (cached != null)
                return cached;
            return NetworkingPacketServices.GameWorld;
        }
    }

    public static PlayerController Player
    {
        get
        {
            PlayerController cached = UnityStaticRef.Alive(_player);
            if (cached != null)
                return cached;
            return NetworkingPacketServices.Player;
        }
    }

    public static TargetManager Targets
    {
        get
        {
            TargetManager cached = UnityStaticRef.Alive(_targets);
            if (cached != null)
                return cached;
            return UnityStaticRef.Alive(PacketServicesGameResolve.ResolveIfRegistered<TargetManager>())
                   ?? TargetPacketServices.Targets;
        }
    }

    public static InputManager Input
    {
        get
        {
            InputManager cached = UnityStaticRef.Alive(_input);
            if (cached != null)
                return cached;
            return UnityStaticRef.Alive(PacketServicesGameResolve.ResolveIfRegistered<InputManager>())
                   ?? LegacyInputManagerInstance();
        }
    }

    /// <summary>The manager <see cref="Bind"/> stored. No container or <c>Instance</c> fallback.</summary>
    public static IClickMasks BoundClicks => _clicks;

    public static ClickManager Clicks
    {
        get
        {
            ClickManager cached = UnityStaticRef.Alive(_clicks);
            if (cached != null)
                return cached;
            return UnityStaticRef.Alive(PacketServicesGameResolve.ResolveIfRegistered<ClickManager>())
                   ?? LegacyClickManagerInstance();
        }
    }

    public static IAnimationManager Animations
    {
        get
        {
            IAnimationManager cached = UnityStaticRef.Alive(_animations);
            if (cached != null)
                return cached;
            return GamePacketServices.Animations;
        }
    }

    public static IMoveAllCharacters Moves
    {
        get
        {
            IMoveAllCharacters cached = UnityStaticRef.Alive(_moves);
            if (cached != null)
                return cached;
            return UnityStaticRef.Alive(PacketServicesGameResolve.ResolveIfRegistered<IMoveAllCharacters>())
                   ?? LegacyMoveAllCharactersInstance();
        }
    }

    public static EffectManager Effects
    {
        get
        {
            EffectManager cached = UnityStaticRef.Alive(_effects);
            if (cached != null)
                return cached;
            return GlobalEffectsPacketServices.Effects;
        }
    }

    public static BufferPanel Buffer
    {
        get
        {
            BufferPanel cached = UnityStaticRef.Alive(_buffer);
            if (cached != null)
                return cached;
            return UnityStaticRef.Alive(PacketServicesGameResolve.ResolveIfRegistered<BufferPanel>())
                   ?? LegacyBufferPanelInstance();
        }
    }

    public static DeadWindow Dead
    {
        get
        {
            DeadWindow cached = UnityStaticRef.Alive(_dead);
            if (cached != null)
                return cached;
            return UnityStaticRef.Alive(PacketServicesGameResolve.ResolveIfRegistered<DeadWindow>())
                   ?? GameWindowPacketServices.Dead;
        }
    }

    public static EventBus Bus
    {
        get
        {
            EventBus cached = UnityStaticRef.Alive(_bus);
            if (cached != null)
                return cached;
            return GamePacketServices.Bus;
        }
    }

    public static PositionValidationController PositionValidation
    {
        get
        {
            PositionValidationController cached = UnityStaticRef.Alive(_positionValidation);
            if (cached != null)
                return cached;
            return UnityStaticRef.Alive(PacketServicesGameResolve.ResolveIfRegistered<PositionValidationController>())
                   ?? LegacyPositionValidationInstance();
        }
    }

    public static void Queue(Action action) => NetworkingPacketServices.Queue(action);

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
    static InputManager LegacyInputManagerInstance() => InputManager.Instance;

    static ClickManager LegacyClickManagerInstance() => ClickManager.Instance;

    static BufferPanel LegacyBufferPanelInstance() => BufferPanel.Instance;

    static PositionValidationController LegacyPositionValidationInstance() =>
        PositionValidationController.Instance;

    static IMoveAllCharacters LegacyMoveAllCharactersInstance() => MoveAllCharacters.Instance;
#pragma warning restore CS0618
}

/// <summary>
/// Wires <see cref="ControllerPacketServices"/> from VContainer on the player controller.
/// </summary>
public sealed partial class PlayerController
{
    [Inject] World _packetWorld;
    [Inject] TargetManager _packetTargets;
    [Inject] InputManager _packetInput;
    [Inject] IAnimationManager _packetAnimations;
    [Inject] MoveAllCharacters _packetMoves;
    [Inject] EffectManager _packetEffects;
    [Inject] BufferPanel _packetBuffer;
    [Inject] DeadWindow _packetDead;
    [Inject] EventBus _packetBus;
    [Inject] PlayerPositionSender _injectedPositionSender;
    [Inject] ClickManager _packetClicks;
    [Inject] L2PawnYaw _pawnYaw;
    [Inject] IPlayerIntention _intention;
    [Inject] IWorldPlacement _placement;
    [Inject] ISpawnedEntities _spawned;

    IPlayerIntention PawnIntention
    {
        get
        {
            if (_intention == null)
            {
                throw new InvalidOperationException(
                    "[PlayerController] IPlayerIntention missing — GameLifetimeScope did not register PlayerIntentionSlot, so the pawn intention was not applied.");
            }

            return _intention;
        }
    }

    IWorldPlacement Placement
    {
        get
        {
            if (_placement == null)
            {
                throw new InvalidOperationException(
                    "[PlayerController] IWorldPlacement missing — GameLifetimeScope did not register WorldPlacementAdapter, so the pawn was not placed.");
            }

            return _placement;
        }
    }

    ISpawnedEntities Spawned
    {
        get
        {
            if (_spawned == null)
            {
                throw new InvalidOperationException(
                    "[PlayerController] ISpawnedEntities missing — GameLifetimeScope did not register SpawnedEntityCatalog, so the pawn target was not found.");
            }

            return _spawned;
        }
    }

    void WireControllerPacketServices()
    {
        PlayerEntity localEntity = GetComponent<PlayerEntity>();
        if (localEntity != null)
            DomainPacketServices.Bind(localPlayer: localEntity);

        ControllerPacketServices.Bind(
            gameWorld: _packetWorld,
            player: this,
            targets: _packetTargets,
            input: _packetInput,
            clicks: _packetClicks,
            animations: _packetAnimations,
            moves: _packetMoves,
            effects: _packetEffects,
            buffer: _packetBuffer,
            dead: _packetDead,
            bus: _packetBus);
    }
}
