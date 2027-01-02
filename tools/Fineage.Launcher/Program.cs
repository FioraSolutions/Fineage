using System.Text.Json;
using Fineage.Launcher.Config;
using Fineage.Launcher.Http;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Patching;
using Fineage.Launcher.Updates;

namespace Fineage.Launcher;

internal static class Program
{
    public static Task<int> Main(string[] args) => RunAsync(args);

    internal static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        var (globals, commandArgs) = ParseGlobalArgs(args);
        if (commandArgs.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        var config = await LauncherConfigLoader.LoadAsync(globals.ConfigPath, CancellationToken.None);
        LauncherConfigLoader.ApplyCliOverrides(config, globals.Overrides);

        var command = commandArgs[0];
        var rest = commandArgs.Skip(1).ToArray();

        if (command is "generate-manifest" or "manifest-gen")
        {
            return await RunGenerateManifestAsync(rest);
        }

        if (command is "update")
        {
            return await RunUpdateAsync(config, rest);
        }

        if (command is "check")
        {
            return await RunCheckAsync(config, rest);
        }

        if (command is "self-update")
        {
            return await RunSelfUpdateAsync(config, rest);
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
        string? publishDir = null;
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
                case "--publish-dir":
                    publishDir = RequireValue(args, ref i, "--publish-dir");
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

        if (!string.IsNullOrWhiteSpace(publishDir))
        {
            var publishRoot = Path.GetFullPath(publishDir);
            output = Path.Combine(publishRoot, "manifest.json");
        }

        try
        {
            var builder = new ManifestBuilder();
            var manifest = await builder.BuildFromDirectoryAsync(dir, version, platform, generatedAt, CancellationToken.None);
            await builder.WriteManifestAsync(manifest, output, signKey, CancellationToken.None);
            Console.WriteLine($"Wrote {output}");

            if (!string.IsNullOrWhiteSpace(publishDir))
            {
                var exporter = new ReleaseArtifactExporter();
                await exporter.ExportAsync(dir, manifest, publishDir!, CancellationToken.None);
                Console.WriteLine($"Published artifacts to {Path.GetFullPath(publishDir!)}");
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static async Task<int> RunUpdateAsync(LauncherConfig config, string[] args)
    {
        var parsed = ParseClientCommandArgs(config, args);
        if (parsed.ErrorMessage is not null)
        {
            Console.Error.WriteLine(parsed.ErrorMessage);
            return 1;
        }

        if (parsed.DryRun)
        {
            return await RunCheckAsync(config, args);
        }

        byte[]? keyBytes = null;
        if (!string.IsNullOrWhiteSpace(parsed.PublicKey))
        {
            keyBytes = ManifestSignature.LoadPublicKeyFromConfig(parsed.PublicKey);
        }

        try
        {
            using var fetcher = new HttpFileFetcher();
            var patcher = new DeltaPatcher();
            await patcher.ApplyUpdateAsync(
                new Uri(parsed.ManifestUrl!),
                parsed.InstallDir!,
                fetcher,
                keyBytes,
                report =>
                {
                    Console.WriteLine(
                        $"files={report.FilesChecked} download={report.BytesDownloaded}/{report.BytesToDownload} installBytes={report.TotalInstallBytes}");
                },
                CancellationToken.None);

            if (!string.IsNullOrWhiteSpace(parsed.LaunchExecutable))
            {
                var exePath = RelativePathSafety.CombineWithInstallRoot(parsed.InstallDir!, parsed.LaunchExecutable);
                if (!File.Exists(exePath))
                {
                    Console.Error.WriteLine($"Launch binary not found: {parsed.LaunchExecutable}");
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

    private static async Task<int> RunCheckAsync(LauncherConfig config, string[] args)
    {
        var parsed = ParseClientCommandArgs(config, args);
        if (parsed.ErrorMessage is not null)
        {
            Console.Error.WriteLine(parsed.ErrorMessage);
            return 1;
        }

        byte[]? keyBytes = null;
        if (!string.IsNullOrWhiteSpace(parsed.PublicKey))
        {
            keyBytes = ManifestSignature.LoadPublicKeyFromConfig(parsed.PublicKey);
        }

        try
        {
            using var fetcher = new HttpFileFetcher();
            var checker = new UpdateCheckService();
            var summary = await checker.CheckAsync(
                new Uri(parsed.ManifestUrl!),
                parsed.InstallDir!,
                parsed.Channel,
                keyBytes,
                fetcher,
                CancellationToken.None);

            if (parsed.Json)
            {
                var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(json);
            }
            else
            {
                Console.WriteLine($"Current version: {summary.CurrentVersion ?? "(not installed)"}");
                Console.WriteLine($"Target version:  {summary.TargetVersion}");
                Console.WriteLine($"Update available: {summary.UpdateAvailable}");
                Console.WriteLine(
                    $"Files changed: {summary.FilesChanged}, unchanged: {summary.FilesUnchanged}, obsolete: {summary.FilesObsolete}");
                Console.WriteLine(
                    $"Download: {summary.BytesToDownload} bytes (full install {summary.FullInstallBytes} bytes, savings {summary.DeltaSavingsPercent}%)");
                Console.WriteLine("Dry run only; no files were modified.");
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static async Task<int> RunSelfUpdateAsync(LauncherConfig config, string[] args)
    {
        var dryRun = false;
        var json = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--json":
                    json = true;
                    break;
                default:
                    Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    return 1;
            }
        }

        if (string.IsNullOrWhiteSpace(config.LauncherManifestUrl))
        {
            Console.Error.WriteLine("self-update requires launcherManifestUrl in config or --launcher-manifest-url");
            return 1;
        }

        var executablePath = Environment.ProcessPath ?? AppContext.BaseDirectory;
        byte[]? keyBytes = null;
        if (!string.IsNullOrWhiteSpace(config.PublicKeyBase64))
        {
            keyBytes = ManifestSignature.LoadPublicKeyFromConfig(config.PublicKeyBase64);
        }

        try
        {
            using var fetcher = new HttpFileFetcher();
            var updater = new SelfUpdater();
            if (dryRun)
            {
                var result = await updater.CheckAsync(
                    new Uri(config.LauncherManifestUrl),
                    executablePath,
                    keyBytes,
                    fetcher,
                    CancellationToken.None);
                if (json)
                {
                    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
                }
                else
                {
                    Console.WriteLine($"Launcher {result.CurrentVersion} -> {result.TargetVersion} (update={result.UpdateAvailable})");
                }

                return 0;
            }

            await updater.ApplyAsync(
                new Uri(config.LauncherManifestUrl),
                executablePath,
                keyBytes,
                fetcher,
                dryRun: false,
                CancellationToken.None);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static ClientCommandArgs ParseClientCommandArgs(LauncherConfig config, string[] args)
    {
        var result = new ClientCommandArgs
        {
            ManifestUrl = config.ManifestUrl,
            InstallDir = config.InstallDir,
            LaunchExecutable = config.LaunchExecutable,
            PublicKey = config.PublicKeyBase64,
            Channel = config.Channel,
        };

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--manifest-url":
                    result.ManifestUrl = RequireValue(args, ref i, "--manifest-url");
                    break;
                case "--install-dir":
                    result.InstallDir = RequireValue(args, ref i, "--install-dir");
                    break;
                case "--launch":
                    result.LaunchExecutable = RequireValue(args, ref i, "--launch");
                    break;
                case "--manifest-public-key":
                    result.PublicKey = RequireValue(args, ref i, "--manifest-public-key");
                    break;
                case "--channel":
                    result.Channel = RequireValue(args, ref i, "--channel");
                    break;
                case "--launcher-manifest-url":
                    result.LauncherManifestUrl = RequireValue(args, ref i, "--launcher-manifest-url");
                    break;
                case "--dry-run":
                    result.DryRun = true;
                    break;
                case "--json":
                    result.Json = true;
                    break;
                default:
                    result.ErrorMessage = $"Unknown argument: {args[i]}";
                    return result;
            }
        }

        if (string.IsNullOrWhiteSpace(result.ManifestUrl) || string.IsNullOrWhiteSpace(result.InstallDir))
        {
            result.ErrorMessage = "check/update require manifestUrl and installDir (config or CLI)";
        }

        if (!string.IsNullOrWhiteSpace(result.LauncherManifestUrl))
        {
            config.LauncherManifestUrl = result.LauncherManifestUrl;
        }

        return result;
    }

    private static (GlobalArgs Globals, string[] CommandArgs) ParseGlobalArgs(string[] args)
    {
        var overrides = new LauncherCliOverrides();
        string? configPath = null;
        var i = 0;
        for (; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--config":
                    configPath = RequireValueAt(args, i + 1, "--config");
                    i++;
                    break;
                case "--manifest-url":
                    overrides.ManifestUrl = RequireValueAt(args, i + 1, "--manifest-url");
                    i++;
                    break;
                case "--install-dir":
                    overrides.InstallDir = RequireValueAt(args, i + 1, "--install-dir");
                    i++;
                    break;
                case "--launch":
                    overrides.LaunchExecutable = RequireValueAt(args, i + 1, "--launch");
                    i++;
                    break;
                case "--manifest-public-key":
                    overrides.PublicKeyBase64 = RequireValueAt(args, i + 1, "--manifest-public-key");
                    i++;
                    break;
                case "--channel":
                    overrides.Channel = RequireValueAt(args, i + 1, "--channel");
                    i++;
                    break;
                case "--launcher-manifest-url":
                    overrides.LauncherManifestUrl = RequireValueAt(args, i + 1, "--launcher-manifest-url");
                    i++;
                    break;
                default:
                    return (new GlobalArgs(configPath, overrides), args[i..]);
            }
        }

        return (new GlobalArgs(configPath, overrides), []);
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

    private static string RequireValueAt(string[] args, int index, string name)
    {
        if (index >= args.Length)
        {
            throw new ArgumentException($"Missing value for {name}");
        }

        return args[index];
    }

    private static void PrintUsage()
    {
        Console.WriteLine("fineage-updater [--config launcher.json] <command> ...");
        Console.WriteLine("fineage-updater generate-manifest --dir <buildDir> --version <ver> --platform <plat> --out <manifest.json> [--publish-dir <dir>] [--sign-key <path>]");
        Console.WriteLine("fineage-updater check [--dry-run] [--json] [--manifest-url <url>] [--install-dir <dir>]");
        Console.WriteLine("fineage-updater update [--dry-run] [--manifest-url <url>] [--install-dir <dir>] [--launch <relativeExe>] [--manifest-public-key <base64>]");
        Console.WriteLine("fineage-updater self-update [--dry-run] [--json]");
        Console.WriteLine("Platform values: win-x64, osx-arm64, osx-x64");
        Console.WriteLine("Example manifest URL: https://example.invalid/client/win-x64/manifest.json");
    }

    private sealed record GlobalArgs(string? ConfigPath, LauncherCliOverrides Overrides);

    private sealed class ClientCommandArgs
    {
        public string? ManifestUrl { get; set; }

        public string? InstallDir { get; set; }

        public string? LaunchExecutable { get; set; }

        public string? PublicKey { get; set; }

        public string? Channel { get; set; }

        public string? LauncherManifestUrl { get; set; }

        public bool DryRun { get; set; }

        public bool Json { get; set; }

        public string? ErrorMessage { get; set; }
    }
}