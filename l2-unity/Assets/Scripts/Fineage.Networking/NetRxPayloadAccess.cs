using System;
using System.Runtime.CompilerServices;
using Fineage.Net.Contract;

/// <summary>Client-side lookup for pooled RX payload bytes keyed by <see cref="PacketEnvelope"/>.</summary>
public static class NetRxPayloadAccess
{
    static readonly ConditionalWeakTable<PacketEnvelope, RxPacketLease> Leases = new();

    internal static void Register(RxPacketLease lease)
    {
        if (lease?.Envelope == null)
            throw new ArgumentNullException(nameof(lease));
        Leases.Add(lease.Envelope, lease);
    }

    public static ReadOnlySpan<byte> GetPayloadSpan(PacketEnvelope envelope) =>
        envelope == null
            ? ReadOnlySpan<byte>.Empty
            : Leases.TryGetValue(envelope, out RxPacketLease lease) && lease.IsActive
                ? lease.PayloadSpan
                : envelope.Payload;

    public static bool HasActiveLease(PacketEnvelope envelope) =>
        envelope != null
        && Leases.TryGetValue(envelope, out RxPacketLease lease)
        && lease.IsActive;

    public static void ReleasePayload(PacketEnvelope envelope)
    {
        if (envelope == null)
            return;
        if (Leases.TryGetValue(envelope, out RxPacketLease lease))
            lease.Release();
    }
}