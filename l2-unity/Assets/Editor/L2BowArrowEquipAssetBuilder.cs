#if UNITY_EDITOR
using UnityEditor;

/// <summary>#3275 — import path for etcitemgrp bow-arrow equip textures and rebuild arrow prefabs.</summary>
public static class L2BowArrowEquipAssetBuilder
{
    static readonly string[] EquipTextureStems =
    {
        "wooden_arrow_t00_et",
        "bone_arrow_t00_et",
        "fine_steel_arrow_t00_et",
        "silver_arrow_t00_et",
        "mithril_arrow_t00_et",
        "shining_arrow_t00_et",
    };

    [MenuItem("L2/Weapons/Build Bow Arrow Equip Assets (#3275)")]
    public static void BuildMenu() => BuildAll(logSummary: true);

    public static void RunCli() => BuildAll(logSummary: false);

    static void BuildAll(bool logSummary)
    {
        AssetDatabase.Refresh();
        int mats = 0;
        for (int i = 0; i < EquipTextureStems.Length; i++)
        {
            if (L2WeaponPrefabBuilder.TryEnsureMaterialForTextureStem(EquipTextureStems[i]))
                mats++;
        }

        AssetDatabase.SaveAssets();
        if (logSummary)
            UnityEngine.Debug.Log("[L2BowArrowEquipAssetBuilder] equip materials ensured=" + mats);
        EditorApplication.Exit(0);
    }
}
#endif