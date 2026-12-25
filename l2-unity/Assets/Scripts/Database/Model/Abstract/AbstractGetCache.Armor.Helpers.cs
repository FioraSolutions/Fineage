using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;

public abstract partial class AbstractGetCache
{
    private string GetValidTextureName(Armor armor, CharacterRaceAnimation raceId)
    {
        byte raceIndex = (byte)raceId;
        string texture = null;
        string[] textureArray = armor.Armorgrp.FirstTexture;
        if (textureArray != null && raceIndex < textureArray.Length)
            texture = textureArray[raceIndex];

        // Onepiece robes: FirstTexture used to be wrongly parsed as "None" (legs slot).
        // Fall back to the first real entry in AllTextures for this race.
        if (IsMissingArmorToken(texture) &&
            armor.Armorgrp.AllTextures != null &&
            raceIndex < armor.Armorgrp.AllTextures.Count)
        {
            List<string> all = armor.Armorgrp.AllTextures[raceIndex];
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (!IsMissingArmorToken(all[i]))
                    {
                        texture = all[i];
                        break;
                    }
                }
            }
        }

        return IsMissingArmorToken(texture) ? null : texture;
    }

    static bool IsMissingArmorToken(string token)
    {
        return string.IsNullOrEmpty(token) ||
               string.Equals(token, "None", StringComparison.OrdinalIgnoreCase);
    }

    private bool TryGetMaterials(L2Armor l2Armor, string textureName, out Material firstMaterial, out Material[] allMaterials)
    {
        firstMaterial = null;
        allMaterials = null;

        if (l2Armor.materials == null)
            l2Armor.materials = new Dictionary<string, Material>();

        l2Armor.materials.TryGetValue(textureName, out firstMaterial);
        if (firstMaterial == null)
        {
            firstMaterial = LoadArmorMaterial(textureName);
            if (firstMaterial != null)
                l2Armor.materials[textureName] = firstMaterial;
        }

        if (l2Armor.allMaterials != null)
            l2Armor.allMaterials.TryGetValue(textureName, out allMaterials);

        if (firstMaterial == null)
        {
            // Debug.LogWarning($"Can't find armor material for model: {textureName} in ModelTable");
            return false;
        }

        // Onepiece robes ship texture={t00;[None]} — cache may omit allMaterials when the
        // first LoadArmorMaterial failed earlier. Synthesize so EquipFullArmor still dresses.
        if (allMaterials == null || allMaterials.Length == 0)
        {
            allMaterials = new[] { firstMaterial };
            if (l2Armor.allMaterials == null)
                l2Armor.allMaterials = new Dictionary<string, Material[]>();
            l2Armor.allMaterials[textureName] = allMaterials;
        }

        return true;
    }

    protected Material LoadArmorMaterial(string texture)
    {
        if (string.IsNullOrEmpty(texture))
            return null;
        if (string.Equals(texture, "None", StringComparison.OrdinalIgnoreCase))
            return null;

        if (SysTextureMaterialRedirects.TryRedirect(texture, out string redirected))
        {
            Material redirectedMaterial = LoadArmorMaterial(redirected);
            if (redirectedMaterial != null)
                return redirectedMaterial;
        }

        foreach (string path in EnumerateArmorMaterialResourcePaths(texture))
        {
            Material material = Resources.Load<Material>(path);
            if (material != null)
                return material;
        }

        return null;
    }

    internal static IEnumerable<string> EnumerateArmorMaterialResourcePaths(string texture)
    {
        if (string.IsNullOrEmpty(texture) ||
            string.Equals(texture, "None", StringComparison.OrdinalIgnoreCase))
            yield break;

        if (SysTextureMaterialRedirects.TryRedirect(texture, out string redirected))
        {
            foreach (string path in EnumerateArmorMaterialResourcePaths(redirected))
                yield return path;
        }

        if (!SysTextureKey.TrySplit(texture, out string folder, out string file))
            yield break;

        string canonFolder = CanonicalSysTexturePackage(folder);
        string canonFile = file;
        if (!string.IsNullOrEmpty(folder) &&
            file.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
            canonFile = canonFolder + file.Substring(folder.Length);

        var folderList = new List<string>
        {
            folder,
            canonFolder,
            folder.Replace("NPCs", "Npcs"),
            folder.Replace("Npcs", "NPCs")
        };
        int secondDot = texture.IndexOf('.', folder.Length + 1);
        if (secondDot > 0 && secondDot < texture.LastIndexOf('.'))
        {
            string group = texture.Substring(folder.Length + 1, secondDot - folder.Length - 1);
            string raceFolder = CanonicalSysTexturePackage(group);
            if (!string.IsNullOrEmpty(raceFolder) && !folderList.Contains(raceFolder))
                folderList.Add(raceFolder);
        }

        string[] folders = folderList.ToArray();
        string[] files = { file, canonFile };
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (int f = 0; f < folders.Length; f++)
        {
            string fold = folders[f];
            if (string.IsNullOrEmpty(fold))
                continue;
            for (int n = 0; n < files.Length; n++)
            {
                string asset = files[n];
                if (string.IsNullOrEmpty(asset))
                    continue;
                string[] candidates =
                {
                    $"Data/SysTextures/{fold}/Materials/{asset}",
                    $"Data/SysTextures/{fold}/Materials/{fold}.{asset}",
                    $"Data/SysTextures/{fold}/Materials/{texture}",
                    $"Data/SysTextures/{fold}/{asset}",
                    $"Data/SysTextures/{fold}/{texture}"
                };

                for (int i = 0; i < candidates.Length; i++)
                {
                    if (seen.Add(candidates[i]))
                        yield return candidates[i];
                }
            }
        }
    }
}
