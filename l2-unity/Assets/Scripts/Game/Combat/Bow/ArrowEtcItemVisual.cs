using UnityEngine;

/// <summary>Applies etcitemgrp equip texture to a nocked or flying arrow mesh.</summary>
public static class ArrowEtcItemVisual
{
    const string MaterialResourcesRoot = "Data/SysTextures/LineageWeaponsTex/Materials/";

    public static void ApplyEquipTexture(GameObject arrowRoot, EtcItemgrp grp, int itemId)
    {
        if (arrowRoot == null || grp == null)
            return;

        string textureKey = grp.Texture;
        if (string.IsNullOrEmpty(textureKey))
        {
            Debug.LogError("[Attack] arrow etcitemgrp has no equip texture itemId=" + itemId
                + " model=" + grp.Model);
            return;
        }

        string stem = BowArrowEtcItemMeshes.MeshStemFromModelKey(textureKey);
        if (string.IsNullOrEmpty(stem))
        {
            Debug.LogError("[Attack] arrow equip texture key is invalid itemId=" + itemId
                + " texture=" + textureKey);
            return;
        }

        Material mat = Resources.Load<Material>(MaterialResourcesRoot + stem);
        if (mat == null)
        {
            Debug.LogError("[Attack] arrow equip material missing in Resources itemId=" + itemId
                + " material=" + MaterialResourcesRoot + stem);
            return;
        }

        MeshRenderer[] renderers = arrowRoot.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            Debug.LogError("[Attack] arrow mesh has no MeshRenderer itemId=" + itemId
                + " model=" + grp.Model);
            return;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].sharedMaterial = mat;
        }
    }
}