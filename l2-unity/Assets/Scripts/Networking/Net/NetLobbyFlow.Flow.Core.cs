using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetLobbyFlow
{
    void OnLobbyPacket(PacketEnvelope envelope)
    {
        if (envelope.Opcode == NetOpcode.HelloAck)
        {
            _helloLobby = true;
            HelloAckMsg ack = NetCodec.DecodeHelloAck(envelope.Payload);
            _lobbyHelloFeatures = ack.FeatureFlags;
        }

        _post(() => HandleLobby(envelope));
    }

    internal void DispatchLobbyEnvelope(PacketEnvelope envelope)
    {
        if (envelope == null)
            return;
        HandleLobby(envelope);
    }
}
