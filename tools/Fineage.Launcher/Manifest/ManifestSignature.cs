using System.Security.Cryptography;
using System.Text;
using Fineage.Launcher.Http;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace Fineage.Launcher.Manifest;

internal static class ManifestSignature
{
    public static byte[] LoadPublicKeyFromConfig(string publicKeyMaterial)
    {
        var trimmed = publicKeyMaterial.Trim();
        if (trimmed.StartsWith("base64:", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed["base64:".Length..];
        }

        var bytes = Convert.FromBase64String(trimmed);
        if (bytes.Length != 32)
        {
            throw new InvalidOperationException("Ed25519 public key must be 32 bytes (base64-encoded).");
        }

        return bytes;
    }

    public static async Task VerifyOptionalSignatureAsync(
        byte[] manifestBytes,
        Uri manifestUri,
        byte[]? configuredPublicKey,
        IHttpFileFetcher fetcher,
        CancellationToken cancellationToken)
    {
        if (configuredPublicKey is null)
        {
            return;
        }

        var sigUri = new Uri(manifestUri, "manifest.json.sig");
        byte[] sigBytes;
        try
        {
            sigBytes = await fetcher.FetchAsync(sigUri, cancellationToken);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"manifest signature fetch failed: {sigUri}", ex);
        }

        if (!Verify(manifestBytes, sigBytes, configuredPublicKey))
        {
            throw new InvalidOperationException("manifest.json Ed25519 signature verification failed");
        }
    }

    public static bool Verify(byte[] manifestBytes, byte[] signatureBytes, byte[] publicKey32)
    {
        if (signatureBytes.Length != 64)
        {
            return false;
        }

        if (publicKey32.Length != 32)
        {
            return false;
        }

        var key = new Ed25519PublicKeyParameters(publicKey32, 0);
        var verifier = new Ed25519Signer();
        verifier.Init(false, key);
        verifier.BlockUpdate(manifestBytes, 0, manifestBytes.Length);
        return verifier.VerifySignature(signatureBytes);
    }

    public static byte[] Sign(byte[] manifestBytes, byte[] privateSeed32)
    {
        if (privateSeed32.Length == 64)
        {
            privateSeed32 = privateSeed32.AsSpan(0, 32).ToArray();
        }

        if (privateSeed32.Length != 32)
        {
            throw new InvalidOperationException("Ed25519 private seed must be 32 bytes");
        }

        var privateKey = new Ed25519PrivateKeyParameters(privateSeed32, 0);
        var signer = new Ed25519Signer();
        signer.Init(true, privateKey);
        signer.BlockUpdate(manifestBytes, 0, manifestBytes.Length);
        return signer.GenerateSignature();
    }

    public static async Task WriteSignatureFileAsync(
        byte[] manifestBytes,
        string signatureOutputPath,
        string privateKeyPath,
        CancellationToken cancellationToken)
    {
        var privateKey = await LoadPrivateKeyAsync(privateKeyPath, cancellationToken);
        var signature = Sign(manifestBytes, privateKey);
        var payload = Convert.ToBase64String(signature) + "\n";
        await File.WriteAllTextAsync(signatureOutputPath, payload, Encoding.UTF8, cancellationToken);
    }

    private static async Task<byte[]> LoadPrivateKeyAsync(string privateKeyPath, CancellationToken cancellationToken)
    {
        var text = await File.ReadAllTextAsync(privateKeyPath, cancellationToken);
        text = text.Trim();
        if (text.StartsWith("base64:", StringComparison.OrdinalIgnoreCase))
        {
            text = text["base64:".Length..];
        }

        var raw = Convert.FromBase64String(text);
        if (raw.Length == 64)
        {
            return raw.AsSpan(0, 32).ToArray();
        }

        if (raw.Length == 32)
        {
            return raw;
        }

        throw new InvalidOperationException(
            $"Unrecognized Ed25519 private key format in {privateKeyPath} (expected 32- or 64-byte base64 seed)");
    }

    public static (byte[] PrivateSeed, byte[] PublicKey) GenerateKeyPair()
    {
        var seed = new byte[32];
        RandomNumberGenerator.Fill(seed);
        var privateKey = new Ed25519PrivateKeyParameters(seed, 0);
        var publicKey = privateKey.GeneratePublicKey();
        return (seed, publicKey.GetEncoded());
    }
}