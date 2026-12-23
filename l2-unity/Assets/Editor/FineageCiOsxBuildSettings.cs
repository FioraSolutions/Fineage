using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.OSXStandalone;

/// <summary>
/// Playtest CI builds macOS on Linux (game-ci mac-mono editor image). Force ARM64 so
/// Apple Silicon players get a native binary; universal (x64ARM64) would approach the
/// 2 GiB GitHub Release asset cap given the Windows zip size.
/// </summary>
public sealed class FineageCiOsxBuildSettings : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneOSX)
            return;
        if (!string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase))
            return;

        UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
    }
}