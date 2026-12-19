using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Mandatory Net TCP client TLS using SPKI pin-only trust (aligned with Fineage-Backend SEC-7).
/// <para>
/// The server leaf certificate is accepted if and only if <c>base64(SHA-256(DER(SPKI)))</c>
/// matches one of the configured pins (primary + backup). Self-signed server certificates are
/// expected; system CA chain and hostname checks are intentionally not used as the trust anchor.
/// There is no plaintext mode or fallback.
/// </para>
/// </summary>
public static class NetTlsClient
{
    const SslProtocols Tls13Bit = (SslProtocols)0x3000;

    /// <summary>
    /// TLS 1.2 minimum, plus TLS 1.3 when the active Unity/.NET runtime defines it.
    /// </summary>
    public static SslProtocols AllowedProtocols =>
        Enum.IsDefined(typeof(SslProtocols), Tls13Bit)
            ? (SslProtocols.Tls12 | Tls13Bit)
            : SslProtocols.Tls12;

    public static async Task<SslStream> ConnectAsync(
        TcpClient tcp,
        string targetHost,
        NetTlsSpkiPins pins,
        int handshakeTimeoutMs = NetTlsSpkiPins.DefaultHandshakeTimeoutMs,
        CancellationToken ct = default)
    {
        if (tcp == null)
            throw new ArgumentNullException(nameof(tcp));
        if (string.IsNullOrWhiteSpace(targetHost))
            throw new ArgumentException("Target host is required.", nameof(targetHost));
        if (pins == null)
            throw new ArgumentNullException(nameof(pins));
        if (handshakeTimeoutMs < NetTlsSpkiPins.MinHandshakeTimeoutMs ||
            handshakeTimeoutMs > NetTlsSpkiPins.MaxHandshakeTimeoutMs)
        {
            throw new ArgumentOutOfRangeException(
                nameof(handshakeTimeoutMs),
                handshakeTimeoutMs,
                "TLS handshake timeout must be in [" + NetTlsSpkiPins.MinHandshakeTimeoutMs + ".." +
                NetTlsSpkiPins.MaxHandshakeTimeoutMs + "] ms.");
        }

        string rejectionReason = null;
        RemoteCertificateValidationCallback callback = (_, remote, _, _) =>
        {
            if (remote == null)
            {
                rejectionReason = "Server did not present a TLS certificate.";
                return false;
            }

            try
            {
                string presentedPin = NetTlsSpki.ComputeSha256Pin(remote);
                if (pins.MatchesPin(presentedPin))
                    return true;

                rejectionReason = "Server TLS SPKI pin mismatch (presented '" + presentedPin +
                    "' is not in the configured pin set).";
                return false;
            }
            catch (Exception ex)
            {
                rejectionReason = "Failed to inspect server TLS certificate SPKI: " + ex.Message;
                return false;
            }
        };

        var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false, userCertificateValidationCallback: callback);
        try
        {
            using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeoutCts.CancelAfter(handshakeTimeoutMs);
                using (timeoutCts.Token.Register(() =>
                {
                    try { ssl.Dispose(); } catch { /* ignore */ }
                    try { tcp.Close(); } catch { /* ignore */ }
                }))
                {
                    try
                    {
                        await ssl.AuthenticateAsClientAsync(
                            targetHost.Trim(),
                            clientCertificates: null,
                            enabledSslProtocols: AllowedProtocols,
                            checkCertificateRevocation: false).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        if (rejectionReason != null)
                        {
                            Debug.LogError("[Net][TLS] " + rejectionReason);
                            throw new AuthenticationException(rejectionReason, ex);
                        }

                        if (ct.IsCancellationRequested)
                            throw new OperationCanceledException("TLS handshake with '" + targetHost + "' was canceled.", ex, ct);

                        if (timeoutCts.IsCancellationRequested)
                        {
                            string timeoutMsg = "TLS handshake with '" + targetHost + "' timed out after " +
                                handshakeTimeoutMs + " ms (server may be plaintext or unresponsive).";
                            Debug.LogError("[Net][TLS] " + timeoutMsg);
                            throw new TimeoutException(timeoutMsg, ex);
                        }

                        string failMsg = "TLS handshake with '" + targetHost +
                            "' failed (server may be plaintext or incompatible TLS): " + ex.Message;
                        Debug.LogError("[Net][TLS] " + failMsg);
                        throw new AuthenticationException(failMsg, ex);
                    }
                }
            }

            if (ssl.SslProtocol != SslProtocols.Tls12 && ssl.SslProtocol != Tls13Bit)
            {
                string protoMsg = "TLS negotiated unsupported protocol '" + ssl.SslProtocol +
                    "' (TLS 1.2+ is required).";
                Debug.LogError("[Net][TLS] " + protoMsg);
                throw new AuthenticationException(protoMsg);
            }

            return ssl;
        }
        catch
        {
            try { ssl.Dispose(); } catch { /* ignore */ }
            throw;
        }
    }
}
