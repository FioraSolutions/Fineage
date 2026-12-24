using System;
using System.IO;
using System.Security;
using UnityEngine;

/// <summary>
/// Portable paths for diagnostic dumps. Replaces hardcoded
/// <c>C:\unity\l2 client\decompile\...</c> paths from the upstream Windows machine.
/// Player builds write under <see cref="Application.persistentDataPath"/>; the Editor prefers
/// <c>{project}/logs/diag/</c> (gitignored via logs/) with the same fallbacks when creation fails.
/// </summary>
public static class L2DiagPaths
{
    const int Unresolved = 0;
    const int ResolvedOk = 1;
    const int ResolvedDisabled = -1;

    static int _diagState = Unresolved;
    static string _cachedDiagDir;
    static bool _loggedDiagDisabled;

#if UNITY_INCLUDE_TESTS
    static bool _testSimulateStandalonePlayer;
    static Func<string, bool> _testTryCreateDirectory;
#endif

    /// <summary>Resolved directory, or null when diagnostics are disabled (non-writable / denied).</summary>
    public static string DiagDir
    {
        get
        {
            EnsureDiagDirResolved();
            return _cachedDiagDir;
        }
    }

    /// <summary>True when <see cref="DiagDir"/> is available for writes.</summary>
    public static bool DiagWritesAvailable => !string.IsNullOrEmpty(DiagDir);

    /// <summary>Path under <see cref="DiagDir"/>. Named DiagFile so it does not shadow <see cref="System.IO.File"/>.</summary>
    /// <returns>Full path, or null when diagnostics are disabled.</returns>
    public static string DiagFile(string fileName)
    {
        string dir = DiagDir;
        if (string.IsNullOrEmpty(dir))
            return null;
        return Path.Combine(dir, fileName);
    }

    static void EnsureDiagDirResolved()
    {
        if (_diagState != Unresolved)
            return;

        string resolved = TryResolveDiagDir();
        if (!string.IsNullOrEmpty(resolved))
        {
            _cachedDiagDir = resolved;
            _diagState = ResolvedOk;
            return;
        }

        _cachedDiagDir = null;
        _diagState = ResolvedDisabled;
        if (!_loggedDiagDisabled)
        {
            _loggedDiagDisabled = true;
            Debug.LogWarning(
                "[L2DiagPaths] Diagnostic file logging is disabled: could not create logs/diag under any candidate path.");
        }
    }

    static string TryResolveDiagDir()
    {
        foreach (string candidate in BuildDiagDirCandidates())
        {
            if (string.IsNullOrEmpty(candidate))
                continue;
            if (TryCreateDirectory(candidate))
                return candidate;
        }

        return null;
    }

    static string[] BuildDiagDirCandidates()
    {
        bool playerBuild = SimulateStandalonePlayerBuild();
        if (playerBuild)
        {
            return new[]
            {
                Path.Combine(Application.persistentDataPath, "logs", "diag"),
                Path.Combine(Path.GetTempPath(), "Fineage", "logs", "diag"),
            };
        }

        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        string projectDiag = !string.IsNullOrEmpty(projectRoot)
            ? Path.Combine(projectRoot, "logs", "diag")
            : null;

        return new[]
        {
            projectDiag,
            Path.Combine(Application.persistentDataPath, "logs", "diag"),
            Path.Combine(Path.GetTempPath(), "Fineage", "logs", "diag"),
        };
    }

    static bool SimulateStandalonePlayerBuild()
    {
#if UNITY_INCLUDE_TESTS
        if (_testSimulateStandalonePlayer)
            return true;
#endif
        return !Application.isEditor;
    }

    static bool TryCreateDirectory(string dir)
    {
#if UNITY_INCLUDE_TESTS
        if (_testTryCreateDirectory != null)
            return _testTryCreateDirectory(dir);
#endif
        try
        {
            Directory.CreateDirectory(dir);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (SecurityException)
        {
            return false;
        }
    }

#if UNITY_INCLUDE_TESTS
    /// <summary>Clear cached diag resolution (EditMode tests).</summary>
    public static void ResetDiagCacheForTests()
    {
        _diagState = Unresolved;
        _cachedDiagDir = null;
        _loggedDiagDisabled = false;
        _testSimulateStandalonePlayer = false;
        _testTryCreateDirectory = null;
    }

    /// <summary>Resolve diag paths like a standalone player build (!Application.isEditor).</summary>
    public static void SetSimulateStandalonePlayerForTests(bool simulate) =>
        _testSimulateStandalonePlayer = simulate;

    /// <summary>Replace directory creation for denial / fallback tests.</summary>
    public static void SetTryCreateDirectoryForTests(Func<string, bool> handler) =>
        _testTryCreateDirectory = handler;
#endif

    /// <summary>
    /// Optional external capture/extract tree (bridge bake, umodel dumps).
    /// Set env <c>L2_DECOMPILE_ROOT</c>, or place files under <c>{project}/External/decompile/</c>.
    /// </summary>
    public static string DecompileRoot
    {
        get
        {
            string env = Environment.GetEnvironmentVariable("L2_DECOMPILE_ROOT");
            if (!string.IsNullOrEmpty(env) && Directory.Exists(env))
                return env;

            string projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
            string local = Path.Combine(projectRoot, "External", "decompile");
            if (Directory.Exists(local))
                return local;

            return local;
        }
    }

    public static string DecompileFile(params string[] parts)
    {
        string path = DecompileRoot;
        for (int i = 0; i < parts.Length; i++)
            path = Path.Combine(path, parts[i]);
        return path;
    }

    /// <summary>umodel extract tree. Env <c>L2_UMODEL_ROOT</c> or <c>External/umodel</c>.</summary>
    public static string UmodelRoot
    {
        get
        {
            string env = Environment.GetEnvironmentVariable("L2_UMODEL_ROOT");
            if (!string.IsNullOrEmpty(env))
                return env;
            string projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
            return Path.Combine(projectRoot, "External", "umodel");
        }
    }

    public static string UmodelFile(params string[] parts)
    {
        string path = UmodelRoot;
        for (int i = 0; i < parts.Length; i++)
            path = Path.Combine(path, parts[i]);
        return path;
    }

    /// <summary>Blender for psk/psa import. Env <c>L2_BLENDER</c> or PATH <c>blender</c>.</summary>
    public static string BlenderExe
    {
        get
        {
            string env = Environment.GetEnvironmentVariable("L2_BLENDER");
            if (!string.IsNullOrEmpty(env))
                return env;
#if UNITY_EDITOR_OSX
            const string macApp = "/Applications/Blender.app/Contents/MacOS/Blender";
            if (File.Exists(macApp))
                return macApp;
#endif
            return "blender";
        }
    }
}