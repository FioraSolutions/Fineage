using System;

/// <summary>
/// Interlude <c>MakeBuffTimeStr</c> / <c>NWndUtil::MakeTimeStr</c> parity for abnormal-status tooltips.
/// Uses sysstring 1110 (hours) and 1111 (minutes); sub-minute values use a locale-specific seconds suffix.
/// </summary>
public static class BuffRemainingTimeFormatter
{
    public const int SysStringHours = 1110;
    public const int SysStringMinutes = 1111;

    /// <summary>
    /// Sub-minute suffix when Interlude has no dedicated sysstring (EN retail appends <c>s</c>).
    /// Keeps abnormal tooltips aligned with active <see cref="PlayerLanguage"/> for hour/minute sysstrings.
    /// </summary>
    public static string ResolveSecondsSuffix()
    {
        return string.Equals(PlayerLanguage.Tag, "ru", StringComparison.Ordinal)
            ? " сек."
            : "s";
    }

    /// <param name="remainingSeconds">Retail <c>item.Reserved</c> (whole seconds).</param>
    /// <param name="resolveSysString">Returns Interlude sysstring text (e.g. TablePacketServices.SysStrings.Get).</param>
    /// <param name="secondsSuffix">Appended for {@code &lt; 60s} (English retail tests use <c>s</c>).</param>
    public static string Format(int remainingSeconds, Func<int, string> resolveSysString, string secondsSuffix = "s")
    {
        if (remainingSeconds <= 0)
            return string.Empty;

        int secondsInDay = remainingSeconds % 86400;
        int hours = secondsInDay / 3600;
        if (hours >= 1)
            return hours + resolveSysString(SysStringHours);

        int minutes = secondsInDay / 60;
        if (minutes >= 1)
            return minutes + resolveSysString(SysStringMinutes);

        return secondsInDay + (secondsSuffix ?? "s");
    }

    public static string FormatCeil(float remainingSeconds, Func<int, string> resolveSysString, string secondsSuffix = "s")
    {
        if (remainingSeconds <= 0f)
            return string.Empty;
        int whole = (int)Math.Floor(remainingSeconds + 1e-3f);
        if (whole < 1 && remainingSeconds > 0f)
            whole = 1;
        return Format(whole, resolveSysString, secondsSuffix);
    }
}