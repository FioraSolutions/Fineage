using UnityEngine;

/// <summary>System Menu entries without a ported Interlude window log here.</summary>
public static class InterludeSystemMenuNotImplemented
{
    public const string LogTag = "[SystemMenu]";

    public const string MacroDetail =
        "MacroListWnd is not ported; zone macro packets are handled but there is no macro editor window yet.";
    public const string HelpDetail =
        "Help HTML (L2text/help.htm) is not bundled; HtmlWindow tutorial path exists but retail help content is missing.";
    public const string PetitionDetail =
        "UserPetitionWnd is not ported; RequestPetition opcodes exist on the wire only.";

    public static void Log(string controlName, string detail)
    {
        Debug.LogError(LogTag + " " + controlName + " is not implemented: " + detail);
    }
}