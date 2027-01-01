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

/// <summary>
/// Refs #1873: AppearingCommand must map to Net opcode 0x0030 (empty body) on the Fineage zone transport.
/// </summary>
public sealed class AppearingCommandWire1873EditModeTests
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
    public void EncodeAppearing_is_empty_and_DecodeAppearing_rejects_non_empty()
    {
        byte[] payload = NetCodec.EncodeAppearing();
        Assert.AreEqual(0, payload.Length);
        NetCodec.DecodeAppearing(ReadOnlySpan<byte>.Empty);
        Assert.Throws<FormatException>(() => NetCodec.DecodeAppearing(new byte[] { 0x01 }));
    }

    [Test]
    public void TrySendGameCommand_AppearingCommand_emits_opcode_0x0030()
    {
        var transport = new FineageZoneTransport();
        Assert.IsTrue(transport.TrySendGameCommand(new AppearingCommand()), "AppearingCommand must be handled on the zone transport");

        System.Threading.Thread.Sleep(200);

        ushort opcode = ReadNextOutboundOpcode();
        Assert.AreEqual(NetOpcode.Appearing, opcode);
        Assert.AreEqual(0x0030, opcode);

        byte[] payload = ReadPayloadForOpcode(NetOpcode.Appearing);
        Assert.AreEqual(0, payload.Length);
        NetCodec.DecodeAppearing(payload);

        LogAssert.NoUnexpectedReceived();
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