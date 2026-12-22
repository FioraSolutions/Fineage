#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Writes <c>XX_YY_Deco.bytes</c> via the shared <c>tools/rebake-deco-archives</c> dotnet CLI.
/// </summary>
public static class L2DecoArchiveBake
{
    public const string FileSuffix = "_Deco.bytes";

    public static bool WriteForMap(string mapName)
    {
        if (string.IsNullOrEmpty(mapName))
        {
            Debug.LogError("[Interlude deco] missing tile id");
            return false;
        }

        string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string projectPath = Path.Combine(repoRoot, "tools", "rebake-deco-archives", "Fineage.RebakeDecoArchives.csproj");
        if (!File.Exists(projectPath))
        {
            Debug.LogError("[Interlude deco] rebake CLI project missing: " + projectPath);
            return false;
        }

        string arguments = "run --project \"" + projectPath + "\" -- --repo \"" + repoRoot + "\" " + mapName;
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = arguments,
            WorkingDirectory = repoRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        using var process = Process.Start(psi);
        if (process == null)
        {
            Debug.LogError("[Interlude deco] failed to start dotnet rebake CLI");
            return false;
        }

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (!string.IsNullOrEmpty(stdout))
            Debug.Log(stdout.TrimEnd());
        if (!string.IsNullOrEmpty(stderr))
            Debug.LogError(stderr.TrimEnd());

        if (process.ExitCode != 0)
        {
            Debug.LogError("[Interlude deco] " + mapName + ": rebake CLI exit " + process.ExitCode);
            return false;
        }

        string assetPath = Path.Combine("Assets", "Resources", "Data", "Maps", mapName, mapName + FileSuffix).Replace('\\', '/');
        AssetDatabase.ImportAsset(assetPath);
        Debug.Log("[Interlude deco] " + mapName + " rebaked via CLI → " + assetPath);
        return true;
    }
}
#endif