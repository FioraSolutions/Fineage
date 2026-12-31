using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Compilation;
using UnityEngine;

/// <summary>
/// CI compile gate: editor script + player script + required test assemblies, then writes a marker file.
/// Unity -batchmode -executeMethod FineageUnityCompileGateCli.Run -fineageCompileMarker &lt;path&gt;
/// </summary>
public static class FineageUnityCompileGateCli
{
    const string DefaultMarkerRel = "Temp/FineageUnityCompileGate.ok";

    static readonly string[] RequiredAssemblies =
    {
        "Assembly-CSharp",
        "Assembly-CSharp-Editor",
        "Fineage.EditModeTests",
        "Fineage.PlayModeTests",
    };

    public static void Run()
    {
        try
        {
            VerifyRequiredAssemblies();
            CompilePlayerScripts();
            WriteMarker(ResolveMarkerPath());
            if (!string.IsNullOrEmpty(ReadCommandLineArg("-customBuildPath")))
            {
                WriteGameCiBuildStub();
            }

            Debug.Log("[FineageUnityCompileGate] compile gate passed");
        }
        catch (Exception ex)
        {
            Debug.LogError("[FineageUnityCompileGate] failed: " + ex);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>game-ci/unity-builder validateBuild requires the custom build artifact path to exist.</summary>
    static void WriteGameCiBuildStub()
    {
        string buildPath = ReadCommandLineArg("-customBuildPath");
        if (string.IsNullOrEmpty(buildPath))
        {
            throw new InvalidOperationException(
                "Missing -customBuildPath (required for unity-builder compile gate stub).");
        }

        buildPath = Path.GetFullPath(buildPath);
        string dir = Path.GetDirectoryName(buildPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(buildPath, "fineage-unity-compiles-gate-stub\n", Encoding.UTF8);
        Debug.Log("[FineageUnityCompileGate] game-ci build stub written: " + buildPath);
    }

    static void VerifyRequiredAssemblies()
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.Editor))
        {
            present.Add(assembly.name);
        }

        foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.Player))
        {
            present.Add(assembly.name);
        }

        var missing = RequiredAssemblies.Where(name => !present.Contains(name)).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "Required assemblies missing from compilation graph: " + string.Join(", ", missing));
        }
    }

    static void CompilePlayerScripts()
    {
        string outputDir = Path.Combine("Temp", "FineageUnityCompileGatePlayer");
        if (Directory.Exists(outputDir))
        {
            Directory.Delete(outputDir, true);
        }

        Directory.CreateDirectory(outputDir);

        var settings = new ScriptCompilationSettings
        {
            group = BuildTargetGroup.Standalone,
            target = BuildTarget.StandaloneLinux64,
            options = ScriptCompilationOptions.None,
        };

        PlayerBuildInterface.CompilePlayerScripts(settings, outputDir);
    }

    static string ResolveMarkerPath()
    {
        string fromArgs = ReadCommandLineArg("-fineageCompileMarker");
        if (!string.IsNullOrEmpty(fromArgs))
        {
            return Path.GetFullPath(fromArgs);
        }

        string projectRoot = Directory.GetCurrentDirectory();
        return Path.Combine(projectRoot, DefaultMarkerRel);
    }

    static void WriteMarker(string path)
    {
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var body = new StringBuilder();
        body.AppendLine("ok=true");
        body.AppendLine("unityVersion=" + Application.unityVersion);
        body.AppendLine("utc=" + DateTime.UtcNow.ToString("o"));
        string sha = Environment.GetEnvironmentVariable("GITHUB_SHA");
        if (!string.IsNullOrEmpty(sha))
        {
            body.AppendLine("github_sha=" + sha);
        }

        File.WriteAllText(path, body.ToString(), Encoding.UTF8);
        Debug.Log("[FineageUnityCompileGate] marker written: " + path);
    }

    static string ReadCommandLineArg(string flag)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}