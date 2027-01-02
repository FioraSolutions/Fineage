using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Allowlist of permitted Zone TCP hosts returned by Login handoff.
/// Prevents a compromised or misconfigured Login response from redirecting the Zone socket
/// to an arbitrary host.
/// </summary>
public sealed class NetZoneHostAllowlist
{
    public const string EnvVariable = "FINEAGE_ALLOWED_ZONE_HOSTS";

    readonly HashSet<string> _hosts;

    NetZoneHostAllowlist(IEnumerable<string> hosts)
    {
        _hosts = new HashSet<string>(hosts, StringComparer.OrdinalIgnoreCase);
    }

    public int Count => _hosts.Count;

    public bool IsAllowed(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return false;
        return _hosts.Contains(host.Trim());
    }

    public bool TryValidate(string host, out string normalized)
    {
        if (!IsAllowed(host))
        {
            normalized = null;
            return false;
        }

        normalized = host.Trim();
        return true;
    }

    public string ValidateOrThrow(string host)
    {
        if (!TryValidate(host, out string normalized))
        {
            string displayHost = string.IsNullOrWhiteSpace(host) ? "<empty>" : host.Trim();
            string message = "Zone host '" + displayHost + "' is not in the allowed host list [" +
                string.Join(", ", _hosts) + "].";
            Debug.LogError("[Net][Zone] " + message);
            throw new InvalidOperationException(message);
        }

        return normalized;
    }

    public static NetZoneHostAllowlist Parse(string commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated))
            throw new InvalidOperationException("Zone host allowlist must contain at least one host.");

        return FromHosts(commaSeparated.Split(','));
    }

    public static NetZoneHostAllowlist FromHosts(IEnumerable<string> hosts)
    {
        if (hosts == null)
            throw new ArgumentNullException(nameof(hosts));

        var list = new List<string>();
        foreach (string raw in hosts)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            list.Add(raw.Trim());
        }

        if (list.Count == 0)
            throw new InvalidOperationException("Zone host allowlist must contain at least one host.");

        return new NetZoneHostAllowlist(list);
    }

    public static NetZoneHostAllowlist CreateLocalAllowlist(string configuredZoneHost = null)
    {
        var hosts = new List<string> { "127.0.0.1", "localhost", "::1" };
        if (!string.IsNullOrWhiteSpace(configuredZoneHost))
            hosts.Add(configuredZoneHost.Trim());
        AddCommaSeparated(hosts, Environment.GetEnvironmentVariable(EnvVariable));
        return FromHosts(hosts);
    }

    public static NetZoneHostAllowlist CreateRemoteAllowlist(string configuredZoneHost, string extraAllowedHosts = null)
    {
        var hosts = new List<string>();
        if (!string.IsNullOrWhiteSpace(configuredZoneHost))
            hosts.Add(configuredZoneHost.Trim());
        string[] legacy = PlaytestEndpoint.LegacyRemoteZoneHosts;
        for (int i = 0; i < legacy.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(legacy[i]))
                hosts.Add(legacy[i].Trim());
        }
        AddCommaSeparated(hosts, extraAllowedHosts);
        AddCommaSeparated(hosts, Environment.GetEnvironmentVariable(EnvVariable));
        return FromHosts(hosts);
    }

    static void AddCommaSeparated(List<string> target, string commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated))
            return;
        string[] parts = commaSeparated.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(parts[i]))
                target.Add(parts[i].Trim());
        }
    }
}
