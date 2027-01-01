using System;
using System.Buffers;

namespace Fineage.Net.Contract
{
    /// <summary>Wire header for Fineage Net (MyL2 PacketEnvelope). Payload is NetCodec bytes.</summary>
    public sealed class PacketEnvelope
    {
        public const byte ProtocolMajor = 1;
        public const byte ProtocolMinor = 0;
        public const int HeaderSize = 14; // major+minor+opcode+flags+seq+payloadLen
        public const int MaxPayloadBytes = 60_000;
        public const int MaxFrameBytes = HeaderSize + MaxPayloadBytes;

        public byte Major { get; set; } = ProtocolMajor;
        public byte Minor { get; set; } = ProtocolMinor;
        public ushort Opcode { get; set; }
        public ushort Flags { get; set; }
        public uint RequestSequence { get; set; }

        byte[] _payload = Array.Empty<byte>();
        byte[]? _payloadLeaseBuffer;
        int _payloadLeaseOffset;
        int _payloadLeaseLength;
        bool _payloadLeaseReleased;

        /// <summary>
        /// NetCodec bytes. For RX leases, prefer <see cref="GetPayloadSpan"/>; this array may be empty while leased.
        /// </summary>
        public byte[] Payload
        {
            get => _payload;
            set
            {
                ReleasePayload();
                _payload = value ?? Array.Empty<byte>();
            }
        }

        /// <summary>True when an <see cref="ArrayPool{T}"/> frame body is still owned by this envelope.</summary>
        public bool HasActivePayloadLease =>
            _payloadLeaseBuffer != null && !_payloadLeaseReleased;

        /// <summary>Stopwatch timestamp when a command-batch frame was handed to this connection. 0 otherwise.</summary>
        public long MailboxQueuedAtTimestamp { get; set; }

        /// <summary>Stopwatch timestamp when the world fan-out batch carrying this frame was handed to the dispatcher. 0 otherwise.</summary>
        public long FanoutEnqueuedAtTimestamp { get; set; }

        public ReadOnlySpan<byte> GetPayloadSpan() =>
            HasActivePayloadLease
                ? _payloadLeaseBuffer.AsSpan(_payloadLeaseOffset, _payloadLeaseLength)
                : _payload.AsSpan();

        internal void AttachLeasedFrameBody(byte[] rentedFrameBody, int frameLength, int payloadLength)
        {
            if (rentedFrameBody == null)
                throw new ArgumentNullException(nameof(rentedFrameBody));
            if (frameLength < HeaderSize || payloadLength < 0)
                throw new ArgumentOutOfRangeException(nameof(frameLength));
            if (HeaderSize + payloadLength != frameLength)
                throw new ArgumentException("payloadLength does not match frameLength", nameof(payloadLength));

            ReleasePayload();
            _payloadLeaseBuffer = rentedFrameBody;
            _payloadLeaseOffset = HeaderSize;
            _payloadLeaseLength = payloadLength;
            _payloadLeaseReleased = false;
            _payload = Array.Empty<byte>();
        }

        /// <summary>Returns a rented RX buffer to <see cref="ArrayPool{T}.Shared"/> at most once.</summary>
        public void ReleasePayload()
        {
            if (_payloadLeaseReleased)
                return;

            if (_payloadLeaseBuffer != null)
            {
                _payloadLeaseReleased = true;
                ArrayPool<byte>.Shared.Return(_payloadLeaseBuffer);
                _payloadLeaseBuffer = null;
                _payloadLeaseOffset = 0;
                _payloadLeaseLength = 0;
            }

            _payload = Array.Empty<byte>();
        }
    }

    [System.Flags]
    public enum PacketFlags : ushort
    {
        None = 0,
        Reliable = 1 << 0,
        Compressed = 1 << 1,
    }
}