using System;

/// <summary>Bootstrap flags + overlay visibility for client perf metrics (#2265).</summary>
public static class FineagePerfOverlaySettings
{
    public const string OverlayEnvVarName = "FINEAGE_PERF_OVERLAY";
    public const string LogEnvVarName = "FINEAGE_PERF_LOG";
    public const string OverlayCommandLineFlag = "-perfOverlay";
    public const string LogCommandLineFlag = "-perfLog";

    /// <summary>Legacy alias: env enables bootstrap overlay at startup.</summary>
    public const string EnvVarName = OverlayEnvVarName;

    public const string CommandLineFlag = OverlayCommandLineFlag;

    public static bool BootstrapOverlayVisible { get; private set; }

    public static bool BootstrapLoggingEnabled { get; private set; }

    /// <summary>True when env/flag requested overlay at startup (EditMode contract).</summary>
    public static bool Enabled => BootstrapOverlayVisible;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        BootstrapOverlayVisible = ResolveTruthy(OverlayEnvVarName, OverlayCommandLineFlag);
        BootstrapLoggingEnabled = ResolveTruthy(LogEnvVarName, LogCommandLineFlag);
    }

    static bool ResolveTruthy(string envVar, string flag)
    {
        string env = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrEmpty(env) && env != "0" && !string.Equals(env, "false", StringComparison.OrdinalIgnoreCase))
            return true;

        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}