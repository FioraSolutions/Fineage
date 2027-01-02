#if UNITY_EDITOR

/// <summary>
/// Copies canonical dion_sv_t committed materials onto Dion_SV_S URP Lit forks.
/// Unity -batchmode -projectPath l2-unity -executeMethod L2DionSvForkSync3025Cli.RunCli
/// </summary>
public static class L2DionSvForkSync3025Cli
{
    public static void RunCli() => L2StaticMeshCommittedForkSyncCli.RunDionSv3025Cli();
}
#endif