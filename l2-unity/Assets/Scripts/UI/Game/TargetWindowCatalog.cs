/// <summary>Interlude sysstring ids for <see cref="TargetWindow"/> pledge panel chrome.</summary>
public static class TargetWindowCatalog
{
    public const int SysstringClanCaption = 604;
    public const int SysstringAllyCaption = 605;
    public const int SysstringNoClan = 431;

    public const string UiKeyNoAlliance = "ui.target.no_alliance";

    public static readonly (string ControlName, int SysstringId)[] PledgeHeaderSysstrings =
    {
        ("txtPledge", SysstringClanCaption),
        ("txtAlliance", SysstringAllyCaption),
    };
}