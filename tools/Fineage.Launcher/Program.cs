using Fineage.Launcher.Http;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Patching;

namespace Fineage.Launcher;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        var command = args[0];
        if (command is "generate-manifest" or "manifest-gen")
        {
            return await RunGenerateManifestAsync(args.Skip(1).ToArray());
        }

        if (command is "update")
        {
            return await RunUpdateAsync(args.Skip(1).ToArray());
        }

        Console.Error.WriteLine($"Unknown command: {command}");
        PrintUsage();
        return 1;
    }

    private static async Task<int> RunGenerateManifestAsync(string[] args)
    {
        string? dir = null;
        string? version = null;
        string? platform = null;
        string? output = null;
        string? signKey = null;
        DateTimeOffset? generatedAt = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--dir":
                    dir = RequireValue(args, ref i, "--dir");
                    break;
                case "--version":
                    version = RequireValue(args, ref i, "--version");
                    break;
                case "--platform":
                    platform = RequireValue(args, ref i, "--platform");
                    break;
                case "--out":
                    output = RequireValue(args, ref i, "--out");
                    break;
                case "--sign-key":
                    signKey = RequireValue(args, ref i, "--sign-key");
                    break;
                case "--generated-at-utc":
                    generatedAt = DateTimeOffset.Parse(RequireValue(args, ref i, "--generated-at-utc"));
                    break;
                default:
                    Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    return 1;
            }
        }

        if (dir is null || version is null || platform is null || output is null)
        {
            Console.Error.WriteLine("generate-manifest requires --dir, --version, --platform, and --out");
            return 1;
        }

        try
        {
            var builder = new ManifestBuilder();
            var manifest = await builder.BuildFromDirectoryAsync(dir, version, platform, generatedAt, CancellationToken.None);
            await builder.WriteManifestAsync(manifest, output, signKey, CancellationToken.None);
            Console.WriteLine($"Wrote {output}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static async Task<int> RunUpdateAsync(string[] args)
    {
        string? manifestUrl = null;
        string? installDir = null;
        string? launchRelative = null;
        string? publicKey = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--manifest-url":
                    manifestUrl = RequireValue(args, ref i, "--manifest-url");
                    break;
                case "--install-dir":
                    installDir = RequireValue(args, ref i, "--install-dir");
                    break;
                case "--launch":
                    launchRelative = RequireValue(args, ref i, "--launch");
                    break;
                case "--manifest-public-key":
                    publicKey = RequireValue(args, ref i, "--manifest-public-key");
                    break;
                default:
                    Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    return 1;
            }
        }

        if (manifestUrl is null || installDir is null)
        {
            Console.Error.WriteLine("update requires --manifest-url and --install-dir");
            return 1;
        }

        byte[]? keyBytes = null;
        if (!string.IsNullOrWhiteSpace(publicKey))
        {
            keyBytes = ManifestSignature.LoadPublicKeyFromConfig(publicKey);
        }

        try
        {
            using var fetcher = new HttpFileFetcher();
            var patcher = new DeltaPatcher();
            await patcher.ApplyUpdateAsync(
                new Uri(manifestUrl),
                installDir,
                fetcher,
                keyBytes,
                report =>
                {
                    Console.WriteLine(
                        $"files={report.FilesChecked} download={report.BytesDownloaded}/{report.BytesToDownload} installBytes={report.TotalInstallBytes}");
                },
                CancellationToken.None);

            if (!string.IsNullOrWhiteSpace(launchRelative))
            {
                var exePath = RelativePathSafety.CombineWithInstallRoot(installDir, launchRelative);
                if (!File.Exists(exePath))
                {
                    Console.Error.WriteLine($"Launch binary not found: {launchRelative}");
                    return 1;
                }

                Console.WriteLine($"Ready to launch: {exePath}");
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static string RequireValue(string[] args, ref int index, string name)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException($"Missing value for {name}");
        }

        index++;
        return args[index];
    }

    private static void PrintUsage()
    {
        Console.WriteLine("fineage-updater generate-manifest --dir <buildDir> --version <ver> --platform <plat> --out <manifest.json> [--sign-key <path>]");
        Console.WriteLine("fineage-updater update --manifest-url <url> --install-dir <dir> [--launch <relativeExe>] [--manifest-public-key <base64>]");
        Console.WriteLine("Platform values: win-x64, osx-arm64, osx-x64");
        Console.WriteLine("Example manifest URL: https://example.invalid/client/win-x64/manifest.json");
    }
}