using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// Prior shipped playtest hostnames (evpoint.by) and migration helpers so persisted user
/// overrides that only mirrored old defaults pick up the new fineage.world defaults.
/// </summary>
public sealed partial class PlaytestEndpoint
{
    public const string PriorDefaultPublicHost = "fineage.evpoint.by";
    public const string PriorDefaultLoginHost = "login.fineage.evpoint.by";
    public const string PriorDefaultGameHost = "game.fineage.evpoint.by";

    /// <summary>Zone TCP names we still accept during the public-domain cutover.</summary>
    public static readonly string[] LegacyRemoteZoneHosts =
    {
        PriorDefaultGameHost,
    };

    /// <summary>
    /// Strips fields in <paramref name="json"/> that exactly match a prior shipped default.
    /// Custom overrides are kept. Returns whether the document changed.
    /// </summary>
    public static bool TryMigrateLegacyShippedEndpointJson(string json, out string migrated)
    {
        migrated = json;
        if (string.IsNullOrWhiteSpace(json))
            return false;

        if (!TryParseJson(json, out PlaytestEndpointFields fields))
            return false;

        bool changed = false;
        if (fields.HostSet && HostEquals(fields.Host, PriorDefaultPublicHost))
        {
            fields.HostSet = false;
            fields.Host = null;
            changed = true;
        }

        if (fields.LoginHostSet && HostEquals(fields.LoginHost, PriorDefaultLoginHost))
        {
            fields.LoginHostSet = false;
            fields.LoginHost = null;
            changed = true;
        }

        if (fields.GameHostSet && HostEquals(fields.GameHost, PriorDefaultGameHost))
        {
            fields.GameHostSet = false;
            fields.GameHost = null;
            changed = true;
        }

        if (fields.LoginPortSet
            && fields.LoginPort == DefaultLoginPort
            && !fields.LoginHostSet)
        {
            fields.LoginPortSet = false;
            fields.LoginPort = 0;
            changed = true;
        }

        if (fields.GamePortSet
            && fields.GamePort == DefaultGamePort
            && !fields.GameHostSet)
        {
            fields.GamePortSet = false;
            fields.GamePort = 0;
            changed = true;
        }

        if (fields.AllowedZoneHostsSet)
        {
            string zoneHosts = MigrateAllowedZoneHostsList(fields.AllowedZoneHosts);
            if (!string.Equals(zoneHosts, fields.AllowedZoneHosts, StringComparison.Ordinal))
            {
                fields.AllowedZoneHosts = zoneHosts;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(fields.AllowedZoneHosts))
            {
                fields.AllowedZoneHostsSet = false;
                fields.AllowedZoneHosts = null;
                changed = true;
            }
        }

        if (!changed)
            return false;

        migrated = SerializePersistentEndpoint(fields);
        return true;
    }

    public static string MigrateAllowedZoneHostsList(string commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated))
            return commaSeparated;

        string[] parts = commaSeparated.Split(',');
        var rewritten = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string token = parts[i].Trim();
            if (string.IsNullOrEmpty(token))
                continue;
            if (TryMapLegacyHost(token, out string mapped))
                token = mapped;
            rewritten.Add(token);
        }

        return string.Join(",", rewritten);
    }

    public static bool TryMapLegacyHost(string host, out string mapped)
    {
        mapped = host;
        if (string.IsNullOrWhiteSpace(host))
            return false;

        string trimmed = host.Trim();
        if (HostEquals(trimmed, PriorDefaultPublicHost))
        {
            mapped = DefaultPublicHost;
            return true;
        }

        if (HostEquals(trimmed, PriorDefaultLoginHost))
        {
            mapped = DefaultLoginHost;
            return true;
        }

        if (HostEquals(trimmed, PriorDefaultGameHost))
        {
            mapped = DefaultGameHost;
            return true;
        }

        return false;
    }

    static string SerializePersistentEndpoint(PlaytestEndpointFields fields)
    {
        var builder = new StringBuilder();
        builder.Append('{');
        bool first = true;
        first = AppendJsonStringField(builder, first, "host", fields.HostSet, fields.Host);
        first = AppendJsonStringField(builder, first, "loginHost", fields.LoginHostSet, fields.LoginHost);
        first = AppendJsonStringField(builder, first, "gameHost", fields.GameHostSet, fields.GameHost);
        first = AppendJsonIntField(builder, first, "loginPort", fields.LoginPortSet, fields.LoginPort);
        first = AppendJsonIntField(builder, first, "gamePort", fields.GamePortSet, fields.GamePort);
        first = AppendJsonStringField(builder, first, "fineageNetTlsSpkiPins", fields.NetTlsSpkiPinsSet, fields.NetTlsSpkiPins);
        AppendJsonStringField(builder, first, "allowedZoneHosts", fields.AllowedZoneHostsSet, fields.AllowedZoneHosts);
        builder.Append('}');
        return builder.ToString();
    }

    static bool AppendJsonStringField(StringBuilder builder, bool first, string key, bool set, string value)
    {
        if (!set || string.IsNullOrWhiteSpace(value))
            return first;
        if (!first)
            builder.Append(',');
        builder.Append('"').Append(key).Append("\":\"").Append(EscapeJsonString(value.Trim())).Append('"');
        return false;
    }

    static bool AppendJsonIntField(StringBuilder builder, bool first, string key, bool set, int value)
    {
        if (!set || value <= 0)
            return first;
        if (!first)
            builder.Append(',');
        builder.Append('"').Append(key).Append("\":")
            .Append(value.ToString(CultureInfo.InvariantCulture));
        return false;
    }

    static string EscapeJsonString(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
    }

    static bool HostEquals(string a, string b)
    {
        return string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);
    }
}