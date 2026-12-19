using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class NetTlsClientEditModeTests
{
    // Golden vector generated with the exact openssl pipeline in Backend scripts/ensure-dev-net-tls.sh
    // (equivalent to Fineage-Backend NetTlsSpki.ComputeSha256Pin).
    const string GoldenSpkiPin = "rCAoscn82cgTtNQIlNBdXBbON/ijW5hNeJ2yBuhffV4=";
    const string GoldenCertDerBase64 =
        "MIIC/DCCAeSgAwIBAgIUA35iifJwUm063jNGw026kqOP+yYwDQYJKoZIhvcNAQELBQAwHjEcMBoGA1UEAwwTZmluZWFnZS1nb2xkZW4tdGVzdDAeFw0yNjEyMTkwNTUyMzBaFw0zNjEyMTYwNTUyMzBaMB4xHDAaBgNVBAMME2ZpbmVhZ2UtZ29sZGVuLXRlc3QwggEiMA0GCSqGSIb3DQEBAQUAA4IBDwAwggEKAoIBAQDdmDLF+YBoaOLrt59y+rsYmCluKxne86hFaG/qMTAlEG/HRdrtD+3XKU2s8lV/IkssvGGyb0ZfrldQiOxAB30EdovCmkBF42hBMoKLDX4i2lMngESYsdjjSLAb5DWPtjhvBarD83bVu1vtHwbGu5BfaF+nKWmXEplgXybeF5wIlosHWfQA9gWrpzLJUkVXo3iFLv/HoNYmQ/4fgA9zfpm3RfbvZB7UoQmlKQbUUgVfChBFDzaiJHYRFH3FMIJ1S/4z5ZVm0xsG7vsqLSug6xIPHOLKSDws1jX/epJdZVjuANo3PhtXSqE5jWNzc8r2ycqgpjK4jWg4gtcAdD7DSU0vAgMBAAGjMjAwMB0GA1UdDgQWBBQ13x4cfgK2yBhgih3sFEj3ka6HPDAPBgNVHRMBAf8EBTADAQH/MA0GCSqGSIb3DQEBCwUAA4IBAQBPtW8uMU9L3B7+iSWUCWMJ3GfqNE9ixom0xKpsCYg8Sf7o63mORDFln3iZy2ou6ESVmaaYdcXZvuCu0QyBEHTbp2j+Pwk241SpKLp1agpA/eWODhI8ph8KFO3zdE1SDKCHYIO/I/YtmzeVGTTCiB2pYghwmrj+mKyR1t54rdC7NmHB0P0Be6y8zWMzc2T5LlBH+TndwvD8uur+d+b4FNHZ5ceZz2gsZnDZsS0m8LylXNnSD5VgtjYQUUtk+oJcp8+wNnWoPAex4YjyKUDuSuwiScQMQnwUmYVPGDQ2AzQ5AVKZHKqShvunzzF4XvDiKFaICyTt8o0/vL3meRWqkR1q";

    [Test]
    public void ComputeSha256Pin_matches_backend_openssl_golden_vector()
    {
        byte[] certDer = Convert.FromBase64String(GoldenCertDerBase64);
        string fromDer = NetTlsSpki.ComputeSha256PinFromCertificateDer(certDer);
        Assert.AreEqual(GoldenSpkiPin, fromDer);

        using (var cert = new X509Certificate2(certDer))
        {
            string fromCert = NetTlsSpki.ComputeSha256Pin(cert);
            Assert.AreEqual(GoldenSpkiPin, fromCert);
        }
    }

    [Test]
    public void Primary_spki_pin_succeeds_and_exchanges_net_frames()
    {
        using (RSA key = RSA.Create(2048))
        using (X509Certificate2 cert = TestX509Builder.CreateSelfSigned("fineage-primary-test", key))
        {
            string primaryPin = NetTlsSpki.ComputeSha256Pin(cert);
            NetTlsSpkiPins pins = NetTlsSpkiPins.Parse(primaryPin);

            using (var server = StartTlsEchoServer(cert))
            {
                var received = new TaskCompletionSource<PacketEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
                using (var transport = new NetTransport(env => received.TrySetResult(env)))
                {
                    transport.ConnectAsync("127.0.0.1", server.Port, pins, 5000).GetAwaiter().GetResult();
                    Assert.IsTrue(transport.Connected);

                    byte[] payload = Encoding.UTF8.GetBytes("hello-tls-primary");
                    transport.SendAsync(NetOpcode.Hello, payload, sequence: 7).GetAwaiter().GetResult();

                    Assert.IsTrue(received.Task.Wait(TimeSpan.FromSeconds(5)), "Expected echoed Net frame over TLS.");
                    Assert.AreEqual(NetOpcode.Hello, received.Task.Result.Opcode);
                    Assert.AreEqual(7u, received.Task.Result.RequestSequence);
                    CollectionAssert.AreEqual(payload, received.Task.Result.Payload);
                }
            }
        }
    }

    [Test]
    public void Backup_spki_pin_succeeds_and_exchanges_net_frames()
    {
        using (RSA otherKey = RSA.Create(2048))
        using (X509Certificate2 otherCert = TestX509Builder.CreateSelfSigned("fineage-old-primary", otherKey))
        using (RSA backupKey = RSA.Create(2048))
        using (X509Certificate2 backupCert = TestX509Builder.CreateSelfSigned("fineage-backup-test", backupKey))
        {
            string primaryPin = NetTlsSpki.ComputeSha256Pin(otherCert);
            string backupPin = NetTlsSpki.ComputeSha256Pin(backupCert);
            NetTlsSpkiPins pins = NetTlsSpkiPins.Parse(primaryPin + "," + backupPin);

            using (var server = StartTlsEchoServer(backupCert))
            {
                var received = new TaskCompletionSource<PacketEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
                using (var transport = new NetTransport(env => received.TrySetResult(env)))
                {
                    transport.ConnectAsync("127.0.0.1", server.Port, pins, 5000).GetAwaiter().GetResult();
                    byte[] payload = Encoding.UTF8.GetBytes("hello-tls-backup");
                    transport.SendAsync(NetOpcode.Hello, payload, sequence: 11).GetAwaiter().GetResult();

                    Assert.IsTrue(received.Task.Wait(TimeSpan.FromSeconds(5)), "Expected echoed Net frame over TLS with backup pin.");
                    CollectionAssert.AreEqual(payload, received.Task.Result.Payload);
                }
            }
        }
    }

    [Test]
    public void Foreign_spki_pin_on_ca_chained_leaf_is_rejected()
    {
        LogAssert.Expect(LogType.Error, new Regex(@"\[Net\]\[TLS\] Server TLS SPKI pin mismatch"));

        using (RSA caKey = RSA.Create(2048))
        using (X509Certificate2 caCert = TestX509Builder.CreateSelfSigned("fineage-test-ca", caKey, isCa: true))
        using (RSA leafKey = RSA.Create(2048))
        using (X509Certificate2 chainedLeaf = TestX509Builder.CreateSignedLeaf("fineage-chained-leaf", leafKey, "fineage-test-ca", caKey))
        using (RSA pinnedKey = RSA.Create(2048))
        using (X509Certificate2 pinnedCert = TestX509Builder.CreateSelfSigned("fineage-expected-pin", pinnedKey))
        {
            // Verify leaf is genuinely signed by the CA cert, yet rejected because its SPKI is not pinned.
            Assert.AreEqual(caCert.Subject, chainedLeaf.Issuer);
            NetTlsSpkiPins pins = NetTlsSpkiPins.Parse(NetTlsSpki.ComputeSha256Pin(pinnedCert));

            using (var server = StartTlsEchoServer(chainedLeaf))
            using (var transport = new NetTransport(_ => { }))
            {
                AuthenticationException ex = Assert.Throws<AuthenticationException>(() =>
                    transport.ConnectAsync("127.0.0.1", server.Port, pins, 5000).GetAwaiter().GetResult());
                StringAssert.Contains("SPKI pin mismatch", ex.Message);
                Assert.IsFalse(transport.Connected);
            }
        }
    }

    [Test]
    public void Plaintext_server_sending_raw_bytes_is_rejected_without_fallback()
    {
        LogAssert.Expect(LogType.Error, new Regex(@"\[Net\]\[TLS\] TLS handshake"));

        NetTlsSpkiPins pins = NetTlsSpkiPins.Parse(GoldenSpkiPin);
        using (var server = StartPlaintextBannerServer("PLAIN-FINEAGE-NOT-TLS\r\n"))
        using (var transport = new NetTransport(_ => { }))
        {
            AuthenticationException ex = Assert.Throws<AuthenticationException>(() =>
                transport.ConnectAsync("127.0.0.1", server.Port, pins, 5000).GetAwaiter().GetResult());
            StringAssert.Contains("plaintext", ex.Message.ToLowerInvariant());
            Assert.IsFalse(transport.Connected);
        }
    }

    [Test]
    public void Silent_plaintext_server_times_out_cleanly_without_fallback()
    {
        LogAssert.Expect(LogType.Error, new Regex(@"\[Net\]\[TLS\] TLS handshake .* timed out"));

        NetTlsSpkiPins pins = NetTlsSpkiPins.Parse(GoldenSpkiPin);
        using (var server = StartSilentTcpServer())
        using (var transport = new NetTransport(_ => { }))
        {
            TimeoutException ex = Assert.Throws<TimeoutException>(() =>
                transport.ConnectAsync("127.0.0.1", server.Port, pins, handshakeTimeoutMs: 350).GetAwaiter().GetResult());
            StringAssert.Contains("timed out", ex.Message);
            Assert.IsFalse(transport.Connected);
        }
    }

    [Test]
    public void Zone_host_allowlist_accepts_allowed_and_rejects_unlisted_hosts()
    {
        LogAssert.Expect(LogType.Error, new Regex(@"\[Net\]\[Zone\] Zone host 'evil\.example\.com'"));

        NetZoneHostAllowlist remote = NetZoneHostAllowlist.CreateRemoteAllowlist("zone-a.example.org", "zone-b.example.org");
        StringAssert.AreEqualIgnoringCase("zone-a.example.org", remote.ValidateOrThrow(" ZONE-A.EXAMPLE.ORG "));
        Assert.AreEqual("zone-b.example.org", remote.ValidateOrThrow("zone-b.example.org"));

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            remote.ValidateOrThrow("evil.example.com"));
        StringAssert.Contains("evil.example.com", ex.Message);

        NetZoneHostAllowlist local = NetZoneHostAllowlist.CreateLocalAllowlist();
        Assert.IsTrue(local.IsAllowed("127.0.0.1"));
        Assert.IsTrue(local.IsAllowed("localhost"));
        Assert.IsTrue(local.IsAllowed("::1"));
        Assert.IsFalse(local.IsAllowed("zone-a.example.org"));
    }

    [Test]
    public void Pin_parsing_rejects_empty_and_malformed_pins()
    {
        Assert.Throws<InvalidOperationException>(() => NetTlsSpkiPins.Parse((string)null));
        Assert.Throws<InvalidOperationException>(() => NetTlsSpkiPins.Parse("   "));
        Assert.Throws<InvalidOperationException>(() => NetTlsSpkiPins.Parse("not-a-valid-pin"));
        Assert.Throws<InvalidOperationException>(() => NetTlsSpkiPins.Parse("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetTlsSpkiPins.ResolveHandshakeTimeoutMs(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetTlsSpkiPins.ResolveHandshakeTimeoutMs(30001));
    }

    sealed class TestListenerHandle : IDisposable
    {
        readonly TcpListener _listener;
        readonly CancellationTokenSource _cts;
        public int Port { get; }

        public TestListenerHandle(TcpListener listener, CancellationTokenSource cts)
        {
            _listener = listener;
            _cts = cts;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public void Dispose()
        {
            try { _cts.Cancel(); } catch { /* ignore */ }
            try { _listener.Stop(); } catch { /* ignore */ }
            try { _cts.Dispose(); } catch { /* ignore */ }
        }
    }

    static TestListenerHandle StartTlsEchoServer(X509Certificate2 serverCert)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var cts = new CancellationTokenSource();
        Task.Run(async () =>
        {
            try
            {
                using (TcpClient accepted = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                using (var ssl = new SslStream(accepted.GetStream(), leaveInnerStreamOpen: false))
                {
                    await ssl.AuthenticateAsServerAsync(
                        serverCert,
                        clientCertificateRequired: false,
                        enabledSslProtocols: NetTlsClient.AllowedProtocols,
                        checkCertificateRevocation: false).ConfigureAwait(false);

                    byte[] scratch = new byte[4];
                    PacketEnvelope env = await NetFramingPooled.ReadAsync(ssl, scratch, cts.Token).ConfigureAwait(false);
                    if (env != null)
                    {
                        byte[] encoded = NetFraming.Encode(env);
                        await ssl.WriteAsync(encoded, 0, encoded.Length, cts.Token).ConfigureAwait(false);
                        await ssl.FlushAsync(cts.Token).ConfigureAwait(false);
                    }
                    await Task.Delay(500, cts.Token).ConfigureAwait(false);
                }
            }
            catch
            {
                // Expected on rejection or teardown.
            }
        });
        return new TestListenerHandle(listener, cts);
    }

    static TestListenerHandle StartPlaintextBannerServer(string banner)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var cts = new CancellationTokenSource();
        Task.Run(async () =>
        {
            try
            {
                using (TcpClient accepted = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                using (NetworkStream stream = accepted.GetStream())
                {
                    byte[] bytes = Encoding.ASCII.GetBytes(banner);
                    await stream.WriteAsync(bytes, 0, bytes.Length, cts.Token).ConfigureAwait(false);
                    await stream.FlushAsync(cts.Token).ConfigureAwait(false);
                    await Task.Delay(500, cts.Token).ConfigureAwait(false);
                }
            }
            catch
            {
                // Expected on teardown.
            }
        });
        return new TestListenerHandle(listener, cts);
    }

    static TestListenerHandle StartSilentTcpServer()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var cts = new CancellationTokenSource();
        Task.Run(async () =>
        {
            try
            {
                using (TcpClient accepted = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                {
                    await Task.Delay(5000, cts.Token).ConfigureAwait(false);
                }
            }
            catch
            {
                // Expected on teardown.
            }
        });
        return new TestListenerHandle(listener, cts);
    }

    /// <summary>
    /// Minimal pure-C# RFC 5280 DER X.509 v3 certificate builder for EditMode tests.
    /// Avoids Mono's missing runtime <c>CertificateRequest</c> while generating fresh RSA keys
    /// with zero embedded key material and zero external CLI dependencies.
    /// </summary>
    static class TestX509Builder
    {
        static readonly byte[] OidSha256WithRsa = { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x0B };
        static readonly byte[] OidRsaEncryption = { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01 };
        static readonly byte[] OidCommonName = { 0x06, 0x03, 0x55, 0x04, 0x03 };
        static readonly byte[] OidBasicConstraints = { 0x06, 0x03, 0x55, 0x1D, 0x13 };
        static readonly byte[] DerNull = { 0x05, 0x00 };

        public static X509Certificate2 CreateSelfSigned(string cn, RSA key, bool isCa = false)
        {
            return CreateCert(cn, key, cn, key, isCa);
        }

        public static X509Certificate2 CreateSignedLeaf(string leafCn, RSA leafKey, string issuerCn, RSA issuerKey)
        {
            return CreateCert(leafCn, leafKey, issuerCn, issuerKey, isCa: false);
        }

        static X509Certificate2 CreateCert(string subjectCn, RSA subjectKey, string issuerCn, RSA issuerKey, bool isCa)
        {
            byte[] algIdSha256Rsa = Sequence(Concat(OidSha256WithRsa, DerNull));
            byte[] version = Tag(0xA0, Integer(new byte[] { 0x02 })); // v3
            byte[] serialBytes = Guid.NewGuid().ToByteArray();
            serialBytes[0] &= 0x7F; // positive
            if (serialBytes[0] == 0) serialBytes[0] = 1;
            byte[] serial = Integer(serialBytes);
            byte[] issuer = BuildName(issuerCn);
            byte[] validity = Sequence(Concat(
                UtcTime(DateTime.UtcNow.AddDays(-1)),
                UtcTime(DateTime.UtcNow.AddYears(1))));
            byte[] subject = BuildName(subjectCn);
            byte[] spki = BuildRsaSpki(subjectKey.ExportParameters(false));

            var tbsParts = new List<byte[]>
            {
                version,
                serial,
                algIdSha256Rsa,
                issuer,
                validity,
                subject,
                spki,
            };

            if (isCa)
            {
                byte[] bcValue = Sequence(new byte[] { 0x01, 0x01, 0xFF }); // BOOLEAN TRUE
                byte[] ext = Sequence(Concat(OidBasicConstraints, new byte[] { 0x01, 0x01, 0xFF }, OctetString(bcValue)));
                tbsParts.Add(Tag(0xA3, Sequence(ext)));
            }

            byte[] tbs = Sequence(Concat(tbsParts.ToArray()));
            byte[] signature = issuerKey.SignData(tbs, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            byte[] certDer = Sequence(Concat(tbs, algIdSha256Rsa, BitString(signature)));

            using (var pubCert = new X509Certificate2(certDer))
            using (var withKey = RSACertificateExtensions.CopyWithPrivateKey(pubCert, subjectKey))
            {
                byte[] pfx = withKey.Export(X509ContentType.Pfx, "test");
                return new X509Certificate2(pfx, "test", X509KeyStorageFlags.Exportable);
            }
        }

        static byte[] BuildName(string cn)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(cn);
            byte[] atv = Sequence(Concat(OidCommonName, Tag(0x0C, utf8)));
            byte[] rdn = Tag(0x31, atv);
            return Sequence(rdn);
        }

        static byte[] BuildRsaSpki(RSAParameters pub)
        {
            byte[] algId = Sequence(Concat(OidRsaEncryption, DerNull));
            byte[] rsaPubKey = Sequence(Concat(UnsignedInteger(pub.Modulus), UnsignedInteger(pub.Exponent)));
            return Sequence(Concat(algId, BitString(rsaPubKey)));
        }

        static byte[] UtcTime(DateTime utc)
        {
            string s = utc.ToString("yyMMddHHmmss") + "Z";
            return Tag(0x17, Encoding.ASCII.GetBytes(s));
        }

        static byte[] UnsignedInteger(byte[] bigEndian)
        {
            int start = 0;
            while (start < bigEndian.Length - 1 && bigEndian[start] == 0)
                start++;
            bool needsZero = (bigEndian[start] & 0x80) != 0;
            int len = bigEndian.Length - start + (needsZero ? 1 : 0);
            byte[] buf = new byte[len];
            Buffer.BlockCopy(bigEndian, start, buf, needsZero ? 1 : 0, bigEndian.Length - start);
            return Tag(0x02, buf);
        }

        static byte[] Integer(byte[] bytes) => Tag(0x02, bytes);
        static byte[] OctetString(byte[] bytes) => Tag(0x04, bytes);
        static byte[] Sequence(byte[] content) => Tag(0x30, content);

        static byte[] BitString(byte[] bytes)
        {
            byte[] buf = new byte[bytes.Length + 1];
            buf[0] = 0; // unused bits
            Buffer.BlockCopy(bytes, 0, buf, 1, bytes.Length);
            return Tag(0x03, buf);
        }

        static byte[] Tag(byte tag, byte[] content)
        {
            byte[] lenBytes = EncodeLength(content.Length);
            byte[] result = new byte[1 + lenBytes.Length + content.Length];
            result[0] = tag;
            Buffer.BlockCopy(lenBytes, 0, result, 1, lenBytes.Length);
            Buffer.BlockCopy(content, 0, result, 1 + lenBytes.Length, content.Length);
            return result;
        }

        static byte[] EncodeLength(int length)
        {
            if (length < 0x80)
                return new[] { (byte)length };
            if (length <= 0xFF)
                return new[] { (byte)0x81, (byte)length };
            if (length <= 0xFFFF)
                return new[] { (byte)0x82, (byte)(length >> 8), (byte)(length & 0xFF) };
            return new[] { (byte)0x83, (byte)(length >> 16), (byte)((length >> 8) & 0xFF), (byte)(length & 0xFF) };
        }

        static byte[] Concat(params byte[][] arrays)
        {
            int total = 0;
            for (int i = 0; i < arrays.Length; i++)
                total += arrays[i].Length;
            byte[] result = new byte[total];
            int offset = 0;
            for (int i = 0; i < arrays.Length; i++)
            {
                Buffer.BlockCopy(arrays[i], 0, result, offset, arrays[i].Length);
                offset += arrays[i].Length;
            }
            return result;
        }
    }
}
