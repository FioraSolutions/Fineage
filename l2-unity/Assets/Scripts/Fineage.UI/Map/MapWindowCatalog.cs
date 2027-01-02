/// <summary>Sysstring / UI keys for <see cref="MapWindow"/> (Interlude MinimapWnd).</summary>
public static class MapWindowCatalog
{
    public const string LayoutName = "MinimapWnd";

    public const int SysstringTitle = 447;
    public const int SysstringTargetLoc = 886;
    public const int SysstringCurrentLoc = 887;
    public const int SysstringPartyMember = 1063;
    public const int SysstringEnlargeMap = 1474;

    public const string UiKeyWindowTitle = "ui.window.map";

    public static readonly (string ControlName, int SysstringId)[] LocButtonLabels =
    {
        ("MyLocButton", SysstringCurrentLoc),
        ("PartyLocButton", SysstringPartyMember),
        ("TargetButton", SysstringTargetLoc),
        ("ExpandButton", SysstringEnlargeMap),
    };
}