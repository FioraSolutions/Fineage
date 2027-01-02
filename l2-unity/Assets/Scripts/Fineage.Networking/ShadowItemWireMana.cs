/// <summary>
/// aCis Interlude shadow weapon mana on the Fineage Net wire (minutes) and client <see cref="ItemInstance.RemainingTime"/>.
/// Server simulation uses seconds; wire uses ceiling minutes (<see cref="ToWireMana"/>).
/// </summary>
public static class ShadowItemWireMana
{
    public const int LifeNotApplicable = -1;

    /// <summary>Interlude client shadow durability is shown in mana minutes (1 point = 1 minute equipped).</summary>
    public static int ToWireMana(int shadowManaSeconds) =>
        shadowManaSeconds < 0 ? LifeNotApplicable : ClientManaMinutes(shadowManaSeconds);

    public static int ClientManaMinutes(int shadowManaSeconds) =>
        shadowManaSeconds < 0 ? LifeNotApplicable : (shadowManaSeconds + 60 - 1) / 60;

    public static long RemainingTimeFromWireMana(int wireManaMinutes) =>
        wireManaMinutes < 0 ? -1L : wireManaMinutes;

    public static bool TryGetShadowManaMinutes(long remainingTime, out int minutes)
    {
        if (remainingTime < 0)
        {
            minutes = 0;
            return false;
        }

        minutes = (int)remainingTime;
        return true;
    }

    public static string FormatTooltipManaLine(int minutes) => "Mana: " + minutes;
}