using System;
using System.Threading;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetLobbyFlow
{
    void OnLobbyPacket(PacketEnvelope envelope)
    {
        bool handedOff = false;
        try
        {
            if (envelope.Opcode == NetOpcode.HelloAck)
            {
                HelloAckMsg ack = NetCodec.DecodeHelloAck(NetRxPayloadAccess.GetPayloadSpan(envelope));
                _lobbyHelloFeatures = ack.FeatureFlags;
                Thread.MemoryBarrier();
                _helloLobby = true;
            }

            _post(() =>
            {
                try
                {
                    HandleLobby(envelope);
                }
                finally
                {
                    NetRxPayloadAccess.ReleasePayload(envelope);
                }
            });
            handedOff = true;
        }
        finally
        {
            if (!handedOff)
                NetRxPayloadAccess.ReleasePayload(envelope);
        }
    }

    internal void DispatchLobbyEnvelope(PacketEnvelope envelope)
    {
        if (envelope == null)
            return;
        try
        {
            HandleLobby(envelope);
        }
        finally
        {
            NetRxPayloadAccess.ReleasePayload(envelope);
        }
    }
}
