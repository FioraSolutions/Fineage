using System;

/// <summary>
/// Interlude npcgrp rows often omit <c>texture_name</c> while still requiring per-row spawn skins (#3280).
/// When the retail client binds skins from mesh/class conventions, infer qualified SysTexture refs here.
/// </summary>
public partial class NpcgrpTable
{
    void ApplySpawnTextureInference()
    {
        if (_npcgrps == null)
            return;
        foreach (System.Collections.Generic.KeyValuePair<int, Npcgrp> pair in _npcgrps)
        {
            Npcgrp grp = pair.Value;
            if (grp == null || grp.Materials != null && grp.Materials.Length > 0)
                continue;
            if (NpcgrpSpawnTextureInference.TryInfer(grp, out string[] textures))
                grp.Materials = textures;
        }
    }
}

static class NpcgrpSpawnTextureInference
{
    const string NpcMeshPackage = "LineageNPCs";
    const string NpcTexPackage = "LineageNPCsTex";
    const string MonsterMeshPackage = "LineageMonsters";
    const string MonsterTexPackage = "LineageMonstersTex";

    public static bool TryInfer(Npcgrp grp, out string[] textures)
    {
        textures = null;
        if (grp == null || string.IsNullOrEmpty(grp.Mesh))
            return false;
        if (!SysTextureKey.TrySplit(grp.Mesh, out string meshPackage, out string meshShort))
            return false;

        if (string.Equals(meshPackage, NpcMeshPackage, StringComparison.OrdinalIgnoreCase)
            && meshShort.EndsWith("_m00", StringComparison.Ordinal))
        {
            textures = new[]
            {
                Qualify(NpcTexPackage, meshShort + "_t00_b00"),
                Qualify(NpcTexPackage, meshShort + "_t00_b01"),
                Qualify(NpcTexPackage, meshShort + "_t00_f"),
                Qualify(NpcTexPackage, meshShort + "_t00_h"),
            };
            return true;
        }

        if (string.Equals(meshPackage, MonsterMeshPackage, StringComparison.OrdinalIgnoreCase))
        {
            string asset = InferMonsterTextureAsset(grp.ClassName, meshShort);
            if (string.IsNullOrEmpty(asset))
                return false;
            textures = new[] { Qualify(MonsterTexPackage, asset) };
            return true;
        }

        return false;
    }

    static string InferMonsterTextureAsset(string className, string meshShort)
    {
        string fromClass = MonsterClassTextureStem(className);
        if (!string.IsNullOrEmpty(fromClass))
            return fromClass + "_t00";
        return MonsterMeshTextureStem(meshShort);
    }

    static string MonsterClassTextureStem(string className)
    {
        if (string.IsNullOrEmpty(className))
            return null;
        int dot = className.LastIndexOf('.');
        string stem = dot >= 0 ? className.Substring(dot + 1) : className;
        return string.IsNullOrEmpty(stem) ? null : stem;
    }

    static string MonsterMeshTextureStem(string meshShort)
    {
        if (string.IsNullOrEmpty(meshShort))
            return null;
        const string suffix = "_m00";
        if (!meshShort.EndsWith(suffix, StringComparison.Ordinal))
            return null;
        string stem = meshShort.Substring(0, meshShort.Length - suffix.Length);
        return string.IsNullOrEmpty(stem) ? null : stem + "_t00";
    }

    static string Qualify(string package, string asset) => package + "." + asset;
}