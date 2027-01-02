using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Private-store TX command → zone opcode dispatch (Refs #3007, #3008 PR 1).</summary>
public sealed class NetPrivateStoreWireEditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    readonly List<GameObject> _objects = new();
    TcpListener _listener;
    TcpClient _client;
    TcpClient _server;
    NetworkStream _serverStream;
    NetTransport _netTransport;
    NetSession _session;
    NetSession _previousSession;

    [SetUp]
    public void SetUp()
    {
        _previousSession = NetworkingPacketServices.BoundSession;

        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        _client = new TcpClient();
        _client.Connect((IPEndPoint)_listener.LocalEndpoint);
        _server = _listener.AcceptTcpClient();
        _serverStream = _server.GetStream();
        _serverStream.ReadTimeout = 5000;

        _netTransport = new NetTransport(_ => { });
        SetField(_netTransport, "_client", _client);
        SetField(_netTransport, "_stream", _client.GetStream());
        ((NetOutboundSendPump)typeof(NetTransport).GetField("_outbound", Priv).GetValue(_netTransport))
            .Attach(_client.GetStream());

        _session = NetSession.CreateForCompositionRoot(NoOpZoneSessionClipAudio.Instance);
        _objects.Add(_session.gameObject);
        typeof(NetSession).GetMethod("Awake", Priv)?.Invoke(_session, null);
        SetField(_session, "_zone", _netTransport);
        NetworkingPacketServices.Bind(session: _session);
    }

    [TearDown]
    public void TearDown()
    {
        NetworkingPacketServices.Bind(session: _previousSession);
        _netTransport?.Dispose();
        _server?.Close();
        _listener?.Stop();

        foreach (GameObject go in _objects)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _objects.Clear();
    }

    [Test]
    public void SetPrivateStoreSell_command_emits_opcode_0x038D_with_payload()
    {
        var transport = new FineageZoneTransport();
        var row = new PrivateStoreSellRowNet { InventoryObjectId = 1, ItemId = 57, Count = 1, Price = 9 };
        Assert.IsTrue(transport.TrySendGameCommand(new RequestSetPrivateStoreSellCommand("Hi", 0, new[] { row })));

        System.Threading.Thread.Sleep(200);

        Assert.AreEqual(NetOpcode.SetPrivateStoreSell, ReadNextOutboundOpcode());
        byte[] payload = ReadPayloadForOpcode(NetOpcode.SetPrivateStoreSell);
        var decoded = NetCodec.DecodeSetPrivateStoreSell(payload);
        Assert.AreEqual("Hi", decoded.Message);
        Assert.AreEqual(1, decoded.Items.Length);
        Assert.AreEqual(57, decoded.Items[0].ItemId);
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void PrivateStoreBuy_command_emits_opcode_0x0390()
    {
        var transport = new FineageZoneTransport();
        Assert.IsTrue(transport.TrySendGameCommand(new RequestPrivateStoreBuyCommand(
            400,
            new[] { new PrivateStoreSellRowNet { InventoryObjectId = 2, Count = 1, Price = 3 } })));

        System.Threading.Thread.Sleep(200);
        Assert.AreEqual(NetOpcode.PrivateStoreBuy, ReadNextOutboundOpcode());
        byte[] payload = ReadPayloadForOpcode(NetOpcode.PrivateStoreBuy);
        Assert.AreEqual(400, NetCodec.DecodePrivateStoreBuy(payload).StoreObjectId);
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Dispatch_applies_PrivateStoreListSell_to_session()
    {
        NetPrivateStoreSession.Reset();
        var dispatch = (NetZoneDispatch)typeof(NetSession).GetField("_zoneDispatch", Priv).GetValue(_session);
        dispatch.Handle(new ZoneApplyPacket
        {
            Opcode = NetOpcode.PrivateStoreListSell,
            Body = new PrivateStoreListSellNetMsg
            {
                StoreObjectId = 501,
                BuyerAdena = 11,
                Items = System.Array.Empty<PrivateStoreSellRowNet>()
            }
        });

        Assert.IsTrue(NetPrivateStoreSession.HasSellList);
        Assert.AreEqual(501, NetPrivateStoreSession.SellList.StoreObjectId);
        Assert.AreEqual(11, NetPrivateStoreSession.SellList.BuyerAdena);
    }

    ushort ReadNextOutboundOpcode()
    {
        int total = BitConverter.ToInt32(ReadExactly(4), 0);
        byte[] body = ReadExactly(total);
        return BitConverter.ToUInt16(body, 2);
    }

    byte[] ReadPayloadForOpcode(ushort opcode)
    {
        for (int i = 0; i < 16; i++)
        {
            int total = BitConverter.ToInt32(ReadExactly(4), 0);
            byte[] body = ReadExactly(total);
            ushort op = BitConverter.ToUInt16(body, 2);
            int payloadLength = BitConverter.ToInt32(body, 10);
            if (op != opcode)
                continue;
            var payload = new byte[payloadLength];
            Array.Copy(body, PacketEnvelope.HeaderSize, payload, 0, payloadLength);
            return payload;
        }

        Assert.Fail("no frame with opcode 0x" + opcode.ToString("X4"));
        return null;
    }

    byte[] ReadExactly(int count)
    {
        var buf = new byte[count];
        int read = 0;
        while (read < count)
        {
            int n = _serverStream.Read(buf, read, count - read);
            Assert.Greater(n, 0, "zone socket closed while reading a frame");
            read += n;
        }
        return buf;
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, Priv);
        Assert.IsNotNull(field, target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }
}