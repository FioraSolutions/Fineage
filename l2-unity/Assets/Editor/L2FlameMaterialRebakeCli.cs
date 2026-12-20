#if UNITY_EDITOR
using UnityEditor;

/// <summary>Batch rebake Flameset world materials (#2536).</summary>
public static class L2FlameMaterialRebakeCli
{
    const string DefaultFlameFinalProps =
        "Assets/Resources/Data/Textures/FX_E_T/Shader/Flameset/Default_Flame_Final.props.txt";
    const string DeFireGlowShaderProps =
        "Assets/Resources/Data/Textures/FX_E_T/Shader/Flameset/de_fire_glow_shader.props.txt";

    public static void RunCli()
    {
        L2MaterialBuilder.RebakeCommittedShaderMaterial(DefaultFlameFinalProps);
        L2MaterialBuilder.RebakeCommittedShaderMaterial(DeFireGlowShaderProps);
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}
#endif