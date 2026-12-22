using System;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// Required set of acceptable server SPKI SHA-256 pins (primary + backup).
/// Mirrors Fineage-Backend <c>NetTlsSpkiPins</c>.
/// </summary>
public sealed class NetTlsSpkiPins
{
    public const string EnvVariable = "FINEAGE_NET_TLS_SPKI_PINS";
    public const string HandshakeDeadlineEnvVariable = "FINEAGE_NET_TLS_HANDSHAKE_DEADLINE_MS";
    public const int DefaultHandshakeTimeoutMs = 10000;
    public const int MinHandshakeTimeoutMs = 1;
    public const int MaxHandshakeTimeoutMs = 30000;
    const int Sha256DigestBytes = 32;

    readonly HashSet<string> _pins;

    NetTlsSpkiPins(IEnumerable<string> pins)
    {
        _pins = new HashSet<string>(pins, StringComparer.Ordinal);
    }

    public int Count => _pins.Count;

    public bool Matches(X509Certificate leaf)
    {
        if (leaf == null)
            return false;
        return _pins.Contains(NetTlsSpki.ComputeSha256Pin(leaf));
    }

    public bool MatchesPin(string base64Sha256Pin)
    {
        if (string.IsNullOrEmpty(base64Sha256Pin))
            return false;
        return _pins.Contains(base64Sha256Pin);
    }

    public static NetTlsSpkiPins Parse(string commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated))
        {
            throw new InvalidOperationException(
                "At least one SPKI SHA-256 pin is required (set " + EnvVariable + " or netTlsSpkiPins).");
        }

        return Parse(commaSeparated.Split(','));
    }

    public static NetTlsSpkiPins Parse(IEnumerable<string> pins)
    {
        if (pins == null)
            throw new ArgumentNullException(nameof(pins));

        var list = new List<string>();
        foreach (string part in pins)
        {
            if (string.IsNullOrWhiteSpace(part))
                continue;

            string pin = part.Trim();
            ValidatePinFormat(pin);
            list.Add(pin);
        }

        if (list.Count == 0)
        {
            throw new InvalidOperationException(
                "At least one SPKI SHA-256 pin is required (set " + EnvVariable + " or netTlsSpkiPins).");
        }

        return new NetTlsSpkiPins(list);
    }

    public static NetTlsSpkiPins ResolveConfigured(string configuredPins = null)
    {
        string envPins = Environment.GetEnvironmentVariable(EnvVariable);
        if (!string.IsNullOrWhiteSpace(envPins))
            return Parse(envPins);

        if (!string.IsNullOrWhiteSpace(configuredPins))
            return Parse(configuredPins);

        if (!string.IsNullOrWhiteSpace(FineageWireConfig.NetTlsSpkiPins))
            return Parse(FineageWireConfig.NetTlsSpkiPins);

        PlaytestEndpoint ep = PlaytestEndpointRuntime.Current;
        if (ep != null && !string.IsNullOrWhiteSpace(ep.NetTlsSpkiPins))
            return Parse(ep.NetTlsSpkiPins);

        throw new InvalidOperationException(
            EnvVariable + " is not set and no netTlsSpkiPins are configured; " +
            "Net TCP TLS requires at least one SHA-256 SPKI pin (plaintext is disabled).");
    }

    public static int ResolveHandshakeTimeoutMs(int? overrideMs = null)
    {
        if (overrideMs.HasValue)
        {
            ValidateTimeoutRange(overrideMs.Value, nameof(overrideMs));
            return overrideMs.Value;
        }

        string raw = Environment.GetEnvironmentVariable(HandshakeDeadlineEnvVariable);
        if (string.IsNullOrWhiteSpace(raw))
            return DefaultHandshakeTimeoutMs;

        int parsed;
        if (!int.TryParse(raw.Trim(), out parsed) || parsed < MinHandshakeTimeoutMs || parsed > MaxHandshakeTimeoutMs)
        {
            throw new InvalidOperationException(
                HandshakeDeadlineEnvVariable + " must be an integer in [" +
                MinHandshakeTimeoutMs + ".." + MaxHandshakeTimeoutMs + "] ms, got '" + raw + "'.");
        }

        return parsed;
    }

    static void ValidateTimeoutRange(int timeoutMs, string paramName)
    {
        if (timeoutMs < MinHandshakeTimeoutMs || timeoutMs > MaxHandshakeTimeoutMs)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                timeoutMs,
                "TLS handshake timeout must be in [" + MinHandshakeTimeoutMs + ".." + MaxHandshakeTimeoutMs + "] ms.");
        }
    }

    static void ValidatePinFormat(string pin)
    {
        if (pin.Length < 40)
        {
            throw new InvalidOperationException(
                "Invalid SPKI pin '" + pin + "' (expected Base64 SHA-256 of SubjectPublicKeyInfo).");
        }

        for (int i = 0; i < pin.Length; i++)
        {
            char c = pin[i];
            bool validChar =
                (c >= 'A' && c <= 'Z') ||
                (c >= 'a' && c <= 'z') ||
                (c >= '0' && c <= '9') ||
                c == '+' || c == '/' || c == '=';
            if (!validChar)
            {
                throw new InvalidOperationException(
                    "Invalid SPKI pin '" + pin + "' (expected Base64 SHA-256 of SubjectPublicKeyInfo).");
            }
        }

        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(pin);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException(
                "Invalid SPKI pin '" + pin + "' (not valid Base64).", ex);
        }

        if (decoded.Length != Sha256DigestBytes)
        {
            throw new InvalidOperationException(
                "Invalid SPKI pin '" + pin + "' (expected 32-byte SHA-256 digest, got " + decoded.Length + " bytes).");
        }
    }
}
