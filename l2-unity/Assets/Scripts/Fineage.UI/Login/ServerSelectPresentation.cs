using System;
using System.Collections.Generic;

/// <summary>View data for native Server Select rows (#3037 PR2 — no dial targets in UI).</summary>
public sealed class ServerSelectRowPresentation
{
    public int ServerId { get; set; }
    public string Name { get; set; } = "";
    public string TrafficLabel { get; set; } = "";
    public string PingLabel { get; set; } = "";
    public string TypeLabel { get; set; } = "";
    public string TrafficToneClass { get; set; } = "unknown";
    public string PingToneClass { get; set; } = "unknown";
    public bool Selectable { get; set; }
    public bool OddStriped { get; set; }
}

public sealed class ServerSelectListPresentation
{
    public int LastServerId { get; set; }
    public List<ServerSelectRowPresentation> Rows { get; } = new();
}

public static class ServerSelectPresentation
{
    public const string PingUnavailableLabel = "--";

    public static ServerSelectListPresentation FromLegacyRows(
        IReadOnlyList<(int serverId, string name, string traffic, string type, bool online)> rows,
        int lastServerId)
    {
        var model = new ServerSelectListPresentation { LastServerId = lastServerId };
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            model.Rows.Add(new ServerSelectRowPresentation
            {
                ServerId = row.serverId,
                Name = row.name,
                TrafficLabel = row.traffic,
                PingLabel = PingUnavailableLabel,
                TypeLabel = row.type,
                TrafficToneClass = ToneForTrafficText(row.traffic),
                PingToneClass = "unknown",
                Selectable = row.online,
                OddStriped = i % 2 == 1,
            });
        }

        return model;
    }

    public static string FormatTrafficLabel(string trafficToken)
    {
        if (string.IsNullOrEmpty(trafficToken))
            return "Unknown";
        return trafficToken switch
        {
            "good" => "Good",
            "normal" => "Normal",
            "busy" => "Busy",
            "full" => "Full",
            "unknown" => "Unknown",
            _ => CapitalizeToken(trafficToken),
        };
    }

    public static string FormatTypeLabel(string typeToken)
    {
        if (string.IsNullOrEmpty(typeToken))
            return "Unknown";
        return typeToken switch
        {
            "normal" => "Normal",
            "unknown" => "Unknown",
            _ => CapitalizeToken(typeToken),
        };
    }

    public static string FormatPingLabel(int? pingMs, bool serverPingable)
    {
        if (!serverPingable)
            return PingUnavailableLabel;
        if (pingMs == null || pingMs <= 0)
            return PingUnavailableLabel;
        return pingMs.Value + " ms";
    }

    public static string ToneForPingMs(int? pingMs, bool serverPingable)
    {
        if (!serverPingable)
            return "down";
        if (pingMs == null || pingMs <= 0)
            return "unknown";
        if (pingMs < 100)
            return "light";
        if (pingMs < 300)
            return "normal";
        return "heavy";
    }

    public static string ToneForTrafficText(string trafficLabel)
    {
        string key = (trafficLabel ?? "").Trim().ToLowerInvariant();
        return key switch
        {
            "good" or "light" => "light",
            "normal" => "normal",
            "busy" or "heavy" => "heavy",
            "full" or "down" or "gm only" => "full",
            _ => "unknown",
        };
    }

    public static bool IsOfflineStatus(string statusToken)
    {
        return string.Equals(statusToken, "offline", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSelectableStatus(string statusToken)
    {
        if (string.IsNullOrEmpty(statusToken))
            return false;
        if (IsOfflineStatus(statusToken))
            return false;
        return string.Equals(statusToken, "online", StringComparison.OrdinalIgnoreCase)
            || string.Equals(statusToken, "traffic", StringComparison.OrdinalIgnoreCase)
            || string.Equals(statusToken, "unknown", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsPingableStatus(string statusToken) => IsSelectableStatus(statusToken);

    /// <summary>Traffic column for unknown-status rows stays neutral until login reports traffic.</summary>
    public static string FormatTrafficColumnForStatus(string statusToken, string trafficToken)
    {
        if (string.Equals(statusToken, "unknown", StringComparison.OrdinalIgnoreCase))
            return PingUnavailableLabel;
        return FormatTrafficLabel(trafficToken);
    }

    public static string ToneForTrafficStatus(string statusToken, string trafficToken)
    {
        if (string.Equals(statusToken, "unknown", StringComparison.OrdinalIgnoreCase))
            return "unknown";
        return ToneForTrafficText(trafficToken);
    }

    [System.Obsolete("Use IsSelectableStatus")]
    public static bool IsOnlineStatus(string statusToken) =>
        IsSelectableStatus(statusToken) && !string.Equals(statusToken, "unknown", StringComparison.OrdinalIgnoreCase);

    static string CapitalizeToken(string token)
    {
        if (token.Length == 0)
            return token;
        if (token.Length == 1)
            return token.ToUpperInvariant();
        return char.ToUpperInvariant(token[0]) + token.Substring(1);
    }
}