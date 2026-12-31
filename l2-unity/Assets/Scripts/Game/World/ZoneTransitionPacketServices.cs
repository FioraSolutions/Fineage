/// <summary>DI/static access for <see cref="ZoneTransitionService"/> and banner overlay.</summary>
public static class ZoneTransitionPacketServices
{
    static ZoneTransitionService _service;
    static IZoneTitleBanner _banner;

    public static void Bind(ZoneTransitionService service = null, IZoneTitleBanner banner = null)
    {
        if (service != null)
            _service = service;
        if (banner != null)
            _banner = banner;
    }

    public static ZoneTransitionService Service => _service;
    public static IZoneTitleBanner Banner => _banner;

    /// <summary>Clears game-scene zone runner and title banner (#2825).</summary>
    public static void UnbindGameScope()
    {
        _service = null;
        _banner = null;
    }
}