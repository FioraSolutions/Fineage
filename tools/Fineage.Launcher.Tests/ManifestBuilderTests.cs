using Xunit;
using Fineage.Launcher.Manifest;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace Fineage.Launcher.Tests;

public sealed class ManifestBuilderTests
{
    [Fact]
    public async Task Manifest_paths_are_sorted_and_chunked_for_large_assets()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        try
        {
            var (_, manifest, _) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));

            var paths = manifest.Files.Select(f => f.RelativePath).ToList();
            Assert.Equal(paths.OrderBy(p => p, StringComparer.Ordinal).ToList(), paths);

            var assets = manifest.Files.Single(f => f.RelativePath.EndsWith("sharedassets0.assets"));
            Assert.NotNull(assets.Chunks);
            Assert.True(assets.Chunks!.Count >= 2);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Deserialize_rejects_path_traversal()
    {
        var json = """
                   {
                     "version": "1",
                     "platform": "win-x64",
                     "generatedAtUtc": "2026-01-02T00:00:00Z",
                     "files": [
                       { "relativePath": "../evil.exe", "size": 1, "sha256": "abc" }
                     ]
                   }
                   """;
        Assert.Throws<InvalidOperationException>(() => ManifestJson.Deserialize(System.Text.Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public async Task Ed25519_sign_and_verify_roundtrip_with_base64_seed()
    {
        var manifestBytes = System.Text.Encoding.UTF8.GetBytes("{\"version\":\"1\"}");
        var privateSeed = new byte[32];
        for (var i = 0; i < privateSeed.Length; i++)
        {
            privateSeed[i] = (byte)(i + 1);
        }

        var publicKey = new Ed25519PrivateKeyParameters(privateSeed, 0).GeneratePublicKey().GetEncoded();
        var seedFile = Path.GetTempFileName();
        var sigFile = seedFile + ".sig";
        try
        {
            var seedB64 = Convert.ToBase64String(privateSeed);
            await File.WriteAllTextAsync(seedFile, seedB64);
            await ManifestSignature.WriteSignatureFileAsync(manifestBytes, sigFile, seedFile, CancellationToken.None);
            var sig = Convert.FromBase64String((await File.ReadAllTextAsync(sigFile)).Trim());
            Assert.Equal(64, sig.Length);

            var verifier = new Ed25519Signer();
            verifier.Init(false, new Ed25519PublicKeyParameters(publicKey, 0));
            verifier.BlockUpdate(manifestBytes, 0, manifestBytes.Length);
            Assert.True(verifier.VerifySignature(sig));
        }
        finally
        {
            File.Delete(seedFile);
            if (File.Exists(sigFile))
            {
                File.Delete(sigFile);
            }
        }
    }
}