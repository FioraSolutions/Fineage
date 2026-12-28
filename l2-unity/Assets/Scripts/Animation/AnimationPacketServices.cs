using System;
using VContainer;

public static partial class AnimationPacketServices
{
    private static IAnimationManager _animations;
    private static IMoveAllCharacters _moves;
    private static PacketApplyQueue _applyQueue;
    private static PlayerAnimationController _playerAnimation;
    private static StriderRideService _striderRide;


    public static void UnbindGameScope()
    {
        _animations = null;
        _moves = null;
        _applyQueue = null;
        _playerAnimation = null;
        _striderRide = null;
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

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
#pragma warning restore CS0618

    public static IMoveAllCharacters Moves
    {
        get
        {
            IMoveAllCharacters cached = UnityStaticRef.Alive(_moves);
            if (cached != null)
                return cached;
            return MoveAllCharactersPacketServices.Moves;
        }
    }

    public static PlayerAnimationController PlayerAnimation =>
        _playerAnimation != null
            ? _playerAnimation
            : PacketServicesGameResolve.ResolveIfRegistered<PlayerAnimationController>()
              ?? LegacyPlayerAnimationInstance();

    public static StriderRideService StriderRide =>
        _striderRide != null
            ? _striderRide
            : PacketServicesGameResolve.ResolveIfRegistered<StriderRideService>()
              ?? LegacyStriderRideInstance();

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]

#pragma warning restore CS0618

}
