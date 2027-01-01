#if UNITY_EDITOR
using UnityEditor;

/// <summary>Refs #3280: rebake committed Statues_t shader materials still on SpeedTree8 from Shnok import.</summary>
public static class L2Issue3280StatueMaterialRebakeCli
{
    const string GiranStatueSpmProps =
        "Assets/Resources/Data/Textures/Statues_t/Shader/Giran_CH_statue_deco01_a_spm.props.txt";

    public static void RunCli()
    {
        L2MaterialBuilder.RebakeCommittedShaderMaterial(GiranStatueSpmProps);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorApplication.Exit(0);
    }
}
#endif