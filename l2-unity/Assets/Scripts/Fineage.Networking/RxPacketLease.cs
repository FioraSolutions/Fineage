using System;
using System.Buffers;
using System.Buffers.Binary;
using Fineage.Net.Contract;

/// <summary>
/// Client-only pooled RX frame ownership (mirrors <see cref="NetFraming"/> header rules; do not edit Contract/).
/// </summary>
public sealed class RxPacketLease
{
    byte[] _rentedFrameBody;
    int _frameLength;
    int _payloadOffset;
    int _payloadLength;
    bool _released;

    RxPacketLease(byte[] rentedFrameBody, int frameLength, int payloadOffset, int payloadLength, PacketEnvelope envelope)
    {
        _rentedFrameBody = rentedFrameBody;
        _frameLength = frameLength;
        _payloadOffset = payloadOffset;
        _payloadLength = payloadLength;
        Envelope = envelope;
    }

    public PacketEnvelope Envelope { get; }

    public bool IsActive => !_released && _rentedFrameBody != null;

    public ReadOnlySpan<byte> PayloadSpan =>
        IsActive && _payloadLength > 0
            ? _rentedFrameBody.AsSpan(_payloadOffset, _payloadLength)
            : ReadOnlySpan<byte>.Empty;

    /// <summary>Returns the rented frame body to <see cref="ArrayPool{T}.Shared"/> at most once.</summary>
    public void Release()
    {
        if (_released)
            return;

        _released = true;
        if (_rentedFrameBody != null)
        {
            ArrayPool<byte>.Shared.Return(_rentedFrameBody);
            _rentedFrameBody = null;
        }

        _frameLength = 0;
        _payloadOffset = 0;
        _payloadLength = 0;
        Envelope.Payload = Array.Empty<byte>();
    }

    public static bool TryCreate(
        byte[] rentedFrameBody,
        int frameLength,
        out RxPacketLease? lease,
        out string? error)
    {
        lease = null;
        if (rentedFrameBody == null)
        {
            error = "null_frame";
            return false;
        }

        ReadOnlySpan<byte> frameBody = rentedFrameBody.AsSpan(0, frameLength);
        ReadOnlySpan<byte> header = frameBody.Length >= PacketEnvelope.HeaderSize
            ? frameBody.Slice(0, PacketEnvelope.HeaderSize)
            : frameBody;
        if (!TryReadHeader(
                header,
                frameBody.Length,
                out byte major,
                out byte minor,
                out ushort opcode,
                out ushort flags,
                out uint sequence,
                out int payloadLength,
                out error))
        {
            return false;
        }

        var envelope = new PacketEnvelope
        {
            Major = major,
            Minor = minor,
            Opcode = opcode,
            Flags = flags,
            RequestSequence = sequence,
            Payload = Array.Empty<byte>(),
        };

        lease = payloadLength == 0
            ? new RxPacketLease(rentedFrameBody, frameLength, PacketEnvelope.HeaderSize, 0, envelope)
            : new RxPacketLease(
                rentedFrameBody,
                frameLength,
                PacketEnvelope.HeaderSize,
                payloadLength,
                envelope);
        return true;
    }

    static bool TryReadHeader(
        ReadOnlySpan<byte> header,
        long bodyLength,
        out byte major,
        out byte minor,
        out ushort opcode,
        out ushort flags,
        out uint sequence,
        out int payloadLength,
        out string? error)
    {
        major = 0;
        minor = 0;
        opcode = 0;
        flags = 0;
        sequence = 0;
        payloadLength = 0;
        error = null;
        if (header.Length < PacketEnvelope.HeaderSize || bodyLength < PacketEnvelope.HeaderSize)
        {
            error = "short_header";
            return false;
        }

        major = header[0];
        minor = header[1];
        opcode = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(2));
        flags = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(4));
        sequence = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(6));
        uint payloadLen = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(10));
        if (payloadLen > PacketEnvelope.MaxPayloadBytes)
        {
            error = "oversized";
            return false;
        }

        if (bodyLength != PacketEnvelope.HeaderSize + payloadLen)
        {
            error = "length_mismatch";
            return false;
        }

        payloadLength = (int)payloadLen;
        return true;
    }
}