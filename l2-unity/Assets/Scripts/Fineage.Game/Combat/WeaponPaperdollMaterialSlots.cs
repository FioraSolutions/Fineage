using UnityEngine;

/// <summary>
/// Binds Weapongrp <see cref="Weapongrp.Texture"/> / <see cref="Weapongrp.TextureLeft"/> to weapon
/// mesh submeshes as per-instance materials. Shared weapon prefabs are keyed by model only; without
/// this bind, recycled shields (e.g. Brigandine on Dark Crystal mesh) keep the wrong rear texture (#2844).
/// </summary>
public static class WeaponPaperdollMaterialSlots
{
    const string MaterialResourcesRoot = "Data/SysTextures/LineageWeaponsTex/Materials/";
    const string LogPrefix = "[WeaponPaperdollMaterialSlots]";

    public static void Bind(GameObject weaponRoot, Weapongrp grp, int itemId = 0)
    {
        if (weaponRoot == null || grp == null)
            return;

        if (!TryResolveSlotMaterialStems(grp, itemId, out string slot0Stem, out string slot1Stem))
            return;

        if (!TryLoadSharedSlotMaterials(slot0Stem, slot1Stem, grp, itemId, out Material shared0, out Material shared1))
            return;

        Renderer[] renderers = weaponRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || renderer is not MeshRenderer)
                continue;

            int submeshes = SubmeshCount(renderer);
            if (submeshes <= 0)
                continue;

            if (submeshes > 1 && shared1 == null)
            {
                Debug.LogError(LogPrefix + " multi-slot mesh requires TextureLeft material itemId=" + itemId
                    + " model=" + grp.Model + " subMeshes=" + submeshes
                    + " texture=" + grp.Texture + " textureLeft=" + grp.TextureLeft);
                continue;
            }

            Material[] applied = new Material[submeshes];
            for (int s = 0; s < submeshes; s++)
            {
                Material source = s == 0 ? shared0 : shared1 ?? shared0;
                applied[s] = source != null ? new Material(source) : null;
            }

            renderer.materials = applied;
        }
    }

    /// <summary>For tests: resolve expected material base names without mutating renderers.</summary>
    public static bool TryGetExpectedSlotMaterialNames(
        Weapongrp grp,
        int itemId,
        out string slot0MaterialName,
        out string slot1MaterialName)
    {
        slot0MaterialName = null;
        slot1MaterialName = null;
        if (!TryResolveSlotMaterialStems(grp, itemId, out string s0, out string s1))
            return false;
        slot0MaterialName = s0;
        slot1MaterialName = s1;
        return !string.IsNullOrEmpty(s0);
    }

    static bool TryResolveSlotMaterialStems(
        Weapongrp grp,
        int itemId,
        out string slot0Stem,
        out string slot1Stem)
    {
        slot0Stem = null;
        slot1Stem = null;

        if (grp.WeaponType == WeaponType.shield)
        {
            if (string.IsNullOrEmpty(grp.Texture))
            {
                Debug.LogError(LogPrefix + " shield weapongrp has no Texture itemId=" + itemId
                    + " model=" + grp.Model);
                return false;
            }
        }
        else if (string.IsNullOrEmpty(grp.Texture) && string.IsNullOrEmpty(grp.TextureLeft))
            return false;

        slot0Stem = MaterialStemFromTextureKey(grp.Texture);
        slot1Stem = MaterialStemFromTextureKey(grp.TextureLeft);

        if (!string.IsNullOrEmpty(grp.Texture) && string.IsNullOrEmpty(slot0Stem))
        {
            Debug.LogError(LogPrefix + " invalid Texture key itemId=" + itemId + " texture=" + grp.Texture);
            return false;
        }

        if (!string.IsNullOrEmpty(grp.TextureLeft) && string.IsNullOrEmpty(slot1Stem))
        {
            Debug.LogError(LogPrefix + " invalid TextureLeft key itemId=" + itemId
                + " textureLeft=" + grp.TextureLeft);
            return false;
        }

        return !string.IsNullOrEmpty(slot0Stem) || !string.IsNullOrEmpty(slot1Stem);
    }

    static bool TryLoadSharedSlotMaterials(
        string slot0Stem,
        string slot1Stem,
        Weapongrp grp,
        int itemId,
        out Material shared0,
        out Material shared1)
    {
        shared0 = LoadSharedMaterial(slot0Stem, grp, itemId, slotLabel: "Texture");
        shared1 = LoadSharedMaterial(slot1Stem, grp, itemId, slotLabel: "TextureLeft");
        if (shared0 == null && shared1 == null)
            return false;
        if (!string.IsNullOrEmpty(slot0Stem) && shared0 == null)
            return false;
        if (!string.IsNullOrEmpty(slot1Stem) && shared1 == null)
            return false;
        return true;
    }

    static Material LoadSharedMaterial(string stem, Weapongrp grp, int itemId, string slotLabel)
    {
        if (string.IsNullOrEmpty(stem))
            return null;

        string resourcePath = MaterialResourcesRoot + stem;
        Material mat = Resources.Load<Material>(resourcePath);
        if (mat == null)
        {
            Debug.LogError(LogPrefix + " missing material in Resources itemId=" + itemId
                + " model=" + grp.Model + " " + slotLabel + "=" + stem
                + " path=" + resourcePath);
        }

        return mat;
    }

    static string MaterialStemFromTextureKey(string textureKey)
    {
        if (string.IsNullOrEmpty(textureKey))
            return null;
        int dot = textureKey.IndexOf('.');
        return dot >= 0 ? textureKey.Substring(dot + 1) : textureKey;
    }

    static int SubmeshCount(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null)
            return skin.sharedMesh.subMeshCount;
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
            return filter.sharedMesh.subMeshCount;
        return 0;
    }
}