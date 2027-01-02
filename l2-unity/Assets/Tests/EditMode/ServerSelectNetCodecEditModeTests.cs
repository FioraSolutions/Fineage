using Fineage.Net.Contract;
using NUnit.Framework;

public sealed class ServerSelectNetCodecEditModeTests
{
    [Test]
    public void ServerList_round_trips_entries_without_dial_targets_in_assertions()
    {
        var message = new ServerListMsg
        {
            LastServerId = 2,
            Servers = new[]
            {
                new GameServerEntryNet
                {
                    ServerId = 1,
                    Name = "Stub Realm A",
                    Host = "",
                    Port = 0,
                    Status = "online",
                    Traffic = "good",
                    Type = "normal",
                },
                new GameServerEntryNet
                {
                    ServerId = 2,
                    Name = "Stub Realm B",
                    Host = "",
                    Port = 0,
                    Status = "offline",
                    Traffic = "full",
                    Type = "normal",
                },
            },
        };

        byte[] wire = NetCodec.EncodeServerList(message);
        ServerListMsg decoded = NetCodec.DecodeServerList(wire);

        Assert.AreEqual(2, decoded.LastServerId);
        Assert.AreEqual(2, decoded.Servers.Length);
        Assert.AreEqual("Stub Realm A", decoded.Servers[0].Name);
        Assert.AreEqual("offline", decoded.Servers[1].Status);
        Assert.AreEqual("full", decoded.Servers[1].Traffic);
    }

    [Test]
    public void SelectServer_round_trip()
    {
        var msg = new SelectServerMsg { ServerId = 7 };
        SelectServerMsg back = NetCodec.DecodeSelectServer(NetCodec.EncodeSelectServer(msg));
        Assert.AreEqual(7, back.ServerId);
    }

    [Test]
    public void Presentation_formats_traffic_and_ping_labels_for_contract_tokens()
    {
        Assert.AreEqual("Good", ServerSelectPresentation.FormatTrafficLabel("good"));
        Assert.AreEqual("85 ms", ServerSelectPresentation.FormatPingLabel(85, true));
        Assert.AreEqual(
            ServerSelectPresentation.PingUnavailableLabel,
            ServerSelectPresentation.FormatPingLabel(85, false));
        Assert.AreEqual("light", ServerSelectPresentation.ToneForPingMs(85, true));
        Assert.AreEqual("down", ServerSelectPresentation.ToneForPingMs(85, false));
    }

    [Test]
    public void Missing_or_zero_ping_formats_as_dash_never_zero_ms()
    {
        const string dash = ServerSelectPresentation.PingUnavailableLabel;
        Assert.AreEqual("1 ms", ServerSelectPresentation.FormatPingLabel(1, true));
        Assert.AreEqual(dash, ServerSelectPresentation.FormatPingLabel(null, true));
        Assert.AreEqual(dash, ServerSelectPresentation.FormatPingLabel(0, true));
        Assert.AreNotEqual("0 ms", ServerSelectPresentation.FormatPingLabel(0, true));
        Assert.AreEqual(dash, ServerSelectPresentation.FormatPingLabel(-1, true));
        Assert.AreEqual("unknown", ServerSelectPresentation.ToneForPingMs(0, true));
        Assert.AreEqual("unknown", ServerSelectPresentation.ToneForPingMs(null, true));
    }

    [Test]
    public void Unknown_status_rows_stay_selectable_and_pingable()
    {
        Assert.IsTrue(ServerSelectPresentation.IsSelectableStatus("unknown"));
        Assert.IsTrue(ServerSelectPresentation.IsPingableStatus("unknown"));
        Assert.IsFalse(ServerSelectPresentation.IsSelectableStatus("offline"));
        Assert.AreEqual(
            ServerSelectPresentation.PingUnavailableLabel,
            ServerSelectPresentation.FormatTrafficColumnForStatus("unknown", "good"));
    }
}