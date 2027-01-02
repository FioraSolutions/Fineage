using System;
using Fineage.Net.Contract;

/// <summary>Maps Fineage.Net.Contract server list payloads into native Server Select UI models (#3037).</summary>
public static class ServerSelectNetBinding
{
    /// <param name="pingMsByServerId">Client-side ping samples keyed by <see cref="GameServerEntryNet.ServerId"/>; PR2 uses stub values only.</param>
    public static ServerSelectListPresentation FromServerList(
        ServerListMsg message,
        System.Collections.Generic.IReadOnlyDictionary<int, int> pingMsByServerId)
    {
        if (message == null)
            throw new ArgumentNullException(nameof(message));

        var model = new ServerSelectListPresentation { LastServerId = message.LastServerId };
        GameServerEntryNet[] servers = message.Servers ?? Array.Empty<GameServerEntryNet>();
        for (int i = 0; i < servers.Length; i++)
        {
            GameServerEntryNet entry = servers[i];
            bool pingable = ServerSelectPresentation.IsPingableStatus(entry.Status);
            bool selectable = ServerSelectPresentation.IsSelectableStatus(entry.Status);
            int? pingSample = null;
            if (pingMsByServerId != null
                && pingMsByServerId.TryGetValue(entry.ServerId, out int pingMs)
                && pingMs > 0)
                pingSample = pingMs;

            model.Rows.Add(new ServerSelectRowPresentation
            {
                ServerId = entry.ServerId,
                Name = string.IsNullOrEmpty(entry.Name) ? "?" : entry.Name,
                TrafficLabel = ServerSelectPresentation.FormatTrafficColumnForStatus(entry.Status, entry.Traffic),
                TypeLabel = ServerSelectPresentation.FormatTypeLabel(entry.Type),
                PingLabel = ServerSelectPresentation.FormatPingLabel(pingSample, pingable),
                TrafficToneClass = ServerSelectPresentation.ToneForTrafficStatus(entry.Status, entry.Traffic),
                PingToneClass = ServerSelectPresentation.ToneForPingMs(pingSample, pingable),
                Selectable = selectable,
                OddStriped = i % 2 == 1,
            });
        }

        return model;
    }
}