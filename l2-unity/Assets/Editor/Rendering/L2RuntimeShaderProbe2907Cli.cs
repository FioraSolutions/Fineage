#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor/batchmode entry for <see cref="L2RuntimeShaderProbe2907"/> (#2907).
/// Unity -batchmode -nographics -quit -projectPath l2-unity \
///   -executeMethod L2RuntimeShaderProbe2907Cli.RunCli -logFile -
/// </summary>
public static class L2RuntimeShaderProbe2907Cli
{
    [MenuItem("L2/Shaders/Log runtime shader probe (#2907)")]
    public static void Menu()
    {
        L2RuntimeShaderProbe2907.LogAll();
    }

    public static void RunCli()
    {
        L2RuntimeShaderProbe2907.LogAll();
        EditorApplication.Exit(0);
    }
}
#endif