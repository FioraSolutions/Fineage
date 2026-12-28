/// <summary>
/// Game item-layer access with [Inject] wiring and Networking/peer fallback (#142).
/// </summary>
public static class ItemPacketServices
{
    private static World _gameWorld;
    private static IAnimationManager _animations;
    private static EffectManager _effects;

    public static void Bind(
        World gameWorld = null,
        IAnimationManager animations = null,
        EffectManager effects = null)
    {
        if (gameWorld != null)
            _gameWorld = gameWorld;
        if (animations != null)
            _animations = animations;
        if (effects != null)
            _effects = effects;
    }

    public static void UnbindGameScope()
    {
        _gameWorld = null;
        _animations = null;
        _effects = null;
    }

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

    public static EffectManager Effects
    {
        get
        {
            EffectManager cached = UnityStaticRef.Alive(_effects);
            if (cached != null)
                return cached;
            return ControllerPacketServices.Effects;
        }
    }

    /// <summary>Fineage Net grant (opcode 13); server replies with InventoryUpdate.</summary>
    public static void SendZoneGrantItem(int itemId, int count = 1)
    {
        IZoneTransport game = ZoneCommands.Transport;
        if (game == null)
            return;
        ZoneCommands.Send(new ZoneGrantItemCommand(itemId, count));
    }

    /// <summary>Fineage Net pickup (opcode 14); server replies with InventoryUpdate + DeleteObject fan-out.</summary>
    public static void SendZonePickup(int groundObjectId)
    {
        IZoneTransport game = ZoneCommands.Transport;
        if (game == null || groundObjectId <= 0)
            return;
        ZoneCommands.Send(new ZonePickupRequestCommand(groundObjectId));
    }
}
