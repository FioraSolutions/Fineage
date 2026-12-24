using UnityEngine;

/// <summary>
/// Static world-hour key for login-forest env/actor LUT globals (server clock
/// independent). Matches pre–#2779 lobby presentation sampling at noon.
/// </summary>
[CreateAssetMenu(fileName = "LoginForestLightingProfile", menuName = "Fineage/Lobby/Login Forest Lighting Profile")]
public sealed class LoginForestLightingProfile : ScriptableObject
{
    public const string DefaultResourcePath = "Settings/LoginForestLightingProfile";

    [TextArea(2, 4)]
    public string sourceNotes =
        "Forest login trees/terrain read L2EnvWorldLut and L2ActorLightLut globals. "
        + "Sample L2DayNightLut at envWorldHours (default noon) independent of WorldClock.";

    [Tooltip("World hours for L2EnvWorldLut / L2ActorLightLut on forest login.")]
    public float envWorldHours = 12f;
}