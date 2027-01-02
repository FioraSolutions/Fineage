#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3117 PR2: refresh committed LineageMonstersTex* actor materials (_Cull / _Cutoff / cutout).
/// Unity -batchmode -executeMethod L2NpcMonsterActorMaterial3117Cli.RunCli
/// </summary>
public static class L2NpcMonsterActorMaterial3117Cli
{
    const string ShaderPath = "Assets/Resources/Data/Shaders/World/ActorModulate2X.shader";

    static readonly string[] MonsterTexRoots =
    {
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials",
        "Assets/Resources/Data/SysTextures/LineageMonstersTex2/Materials",
        "Assets/Resources/Data/SysTextures/LineageMonstersTex3/Materials",
    };

    public static void RunCli()
    {
        try
        {
            int n = ApplyAllMonsterSkinMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("[NpcMonsterMaterial3117] refreshed " + n + " monster skin material(s)");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("[NpcMonsterMaterial3117] failed: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static int ApplyAllMonsterSkinMaterials()
    {
        Shader actor = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (actor == null)
            throw new InvalidOperationException("missing actor shader at " + ShaderPath);

        var props = L2ActorMaterialSetup.CollectPropsIndex(null);
        int count = 0;

        foreach (string folder in MonsterTexRoots)
        {
            string abs = Path.Combine(Application.dataPath, "..", folder.Replace("Assets/", "").Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(abs))
                continue;

            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                string matPath = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                    continue;

                string stem = mat.name;
                string pkg = matPath.Split('/')[4];
                string texPath = "Assets/Resources/Data/SysTextures/" + pkg + "/" + stem + ".png";
                Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(texPath);

                L2ActorMaterialSetupEditor.ApplyToMaterial(
                    mat,
                    actor,
                    tex,
                    stem,
                    props,
                    logMissingTexture: true);
                EditorUtility.SetDirty(mat);
                count++;
            }
        }

        return count;
    }
}
#endif