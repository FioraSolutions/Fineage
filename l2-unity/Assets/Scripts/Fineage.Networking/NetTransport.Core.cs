using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Fineage.Net.Contract;

public sealed partial class NetTransport : IDisposable
{
    public NetTransport(Action<PacketEnvelope> onPacket, Action<string> onClosed = null)
    {
        _onPacket = onPacket ?? throw new ArgumentNullException(nameof(onPacket));
        _onClosed = onClosed;
    }

    public Task ConnectAsync(string host, int port, CancellationToken ct = default)
    {
        NetTlsSpkiPins pins = NetTlsSpkiPins.ResolveConfigured(FineageWireConfig.NetTlsSpkiPins);
        int timeoutMs = NetTlsSpkiPins.ResolveHandshakeTimeoutMs();
        return ConnectAsync(host, port, pins, timeoutMs, ct);
    }

    public async Task ConnectAsync(
        string host,
        int port,
        NetTlsSpkiPins pins,
        int handshakeTimeoutMs = NetTlsSpkiPins.DefaultHandshakeTimeoutMs,
        CancellationToken ct = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NetTransport));
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Host is required.", nameof(host));
        if (pins == null)
            throw new ArgumentNullException(nameof(pins));

        try { _cts?.Cancel(); } catch { /* ignore */ }

        var client = new TcpClient();
        SslStream stream = null;
        try
        {
            await client.ConnectAsync(host, port).ConfigureAwait(false);
            stream = await NetTlsClient.ConnectAsync(client, host, pins, handshakeTimeoutMs, ct).ConfigureAwait(false);
        }
        catch
        {
            try { stream?.Dispose(); } catch { /* ignore */ }
            try { client.Dispose(); } catch { /* ignore */ }
            throw;
        }

        // Stop the writer against the old stream before disposing it.
        _outbound.Attach(stream);

        TcpClient oldClient = _client;
        Stream oldStream = _stream;
        _client = client;
        _stream = stream;
        try { oldStream?.Dispose(); } catch { /* ignore */ }
        try { oldClient?.Dispose(); } catch { /* ignore */ }

        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _readLoop = Task.Run(() => ReadLoopAsync(_cts.Token), _cts.Token);
    }
}
