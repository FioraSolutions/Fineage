/// <summary>
/// Maps Unity terrain / mesh collider tags to Interlude step-sound array prefixes.
/// Unity default <c>Untagged</c> is treated like authored dirt/default (no log spam).
/// </summary>
public static class AnimNotifySurfaceTagPolicy
{
    public static bool TryGetStepArrayPrefix(string surfaceTag, out string prefix, out bool logDefaultFallback)
    {
        prefix = null;
        logDefaultFallback = false;
        string tag = string.IsNullOrEmpty(surfaceTag) ? "" : surfaceTag.Trim().ToLowerInvariant();
        switch (tag)
        {
            case "grass":
                prefix = "Grass";
                return true;
            case "water":
            case "water_shallow":
            case "water_shalow":
            case "water_deep":
                prefix = "Water";
                return true;
            case "stone":
            case "stone_hard":
            case "defaultactor":
                prefix = "DefaultActor";
                return true;
            case "dirt":
            case "default":
            case "untagged":
            case "":
                prefix = "Default";
                return true;
            default:
                prefix = "Default";
                logDefaultFallback = true;
                return true;
        }
    }
}