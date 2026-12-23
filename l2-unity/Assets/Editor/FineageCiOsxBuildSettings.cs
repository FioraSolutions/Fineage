#if UNITY_STANDALONE_OSX
using System;
using UnityEditor;
using UnityEditor.Build;

public static class FineageCiOsxBuildSettings
{
    [InitializeOnLoadMethod]
    private static void Apply()
    {
        // game-ci does not forward GITHUB_ACTIONS into the Docker container, but it forwards GITHUB_SHA.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_SHA")))
            return;
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.ARM64;
    }
}
#endif