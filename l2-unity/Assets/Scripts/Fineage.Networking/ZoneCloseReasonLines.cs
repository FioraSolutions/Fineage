/// <summary>
/// Player-facing lines for unexpected zone TCP close reasons from <see cref="NetTransport"/>.
/// </summary>
public static class ZoneCloseReasonLines
{
    /// <summary>Must match <c>ConnectionHealth.DisconnectedText</c> (lives outside this assembly).</summary>
    public const string DefaultDisconnectedLine = "Disconnected from server";

    public static string ForPlayer(string transportReason)
    {
        if (string.IsNullOrWhiteSpace(transportReason))
            return DefaultDisconnectedLine;

        switch (transportReason)
        {
            case "eof":
            case "remote-closed":
                return "Connection to the game server was lost.";
            case "health-timeout":
                return "Connection timed out waiting for the server.";
            case "duplicate_login":
            case "account_in_use":
            case "another_login":
                return "Another user has logged in with this account.";
            case "disposed":
            case "canceled":
                return DefaultDisconnectedLine;
        }

        if (transportReason.StartsWith("io:", System.StringComparison.Ordinal)
            || transportReason.StartsWith("error:", System.StringComparison.Ordinal))
            return "Connection to the game server was lost.";

        if (transportReason.StartsWith("reject:", System.StringComparison.Ordinal))
        {
            string payload = transportReason.Substring("reject:".Length);
            int sep = payload.IndexOf(':');
            string code = sep >= 0 ? payload.Substring(0, sep) : payload;
            string message = sep >= 0 ? payload.Substring(sep + 1) : "";
            string resolved = NetRejectLines.Resolve(code, message);
            if (!string.IsNullOrWhiteSpace(resolved))
                return resolved;
        }

        return DefaultDisconnectedLine;
    }
}