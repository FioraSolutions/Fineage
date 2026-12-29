public static partial class GamePacketServices
{
    /// <summary>
    /// Clears scene-owned bindings (#2825). Preserves DDOL <see cref="EventBus"/> and app <see cref="GameManager"/> hosts.
    /// </summary>
    public static void UnbindGameScope()
    {
        _gameWorld = null;
        _animations = null;
    }
}