#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds shield-socket-bind.json (mesh-on-shield quaternions) from anim rig prefab rest pose.
/// </summary>
public static class L2ShieldSocketBindCatalog
{
    public const string OutputStreamingPath = "Assets/StreamingAssets/Data/Meta/Anim/shield-socket-bind.json";

    static readonly (string family, string race)[] PlayableBodies =
    {
        ("Fighter", "MFighter"), ("Fighter", "FFighter"),
        ("Elf", "MElf"), ("Elf", "FElf"),
        ("DarkElf", "MDarkElf"), ("DarkElf", "FDarkElf"),
        ("Dwarf", "MDwarf"), ("Dwarf", "FDwarf"),
        ("Orc", "MOrc"), ("Orc", "FOrc"), ("Orc", "MShaman"), ("Orc", "FShaman"),
        ("Magic", "MMagic"), ("Magic", "FMagic"),
    };

    [MenuItem("Fineage/Extract Shield Socket Bind Catalog")]
    public static void MenuExtract() => ExtractAndWrite();

    public static void RunCliExtract()
    {
        string log = ExtractAndWrite();
        File.WriteAllText("/tmp/shield-socket-bind-extract.log", log);
        Debug.Log(log);
        EditorApplication.Exit(0);
    }

    public static string RepairSuspiciousRigSockets()
    {
        var sb = new StringBuilder("L2ShieldSocketBindCatalog repair suspicious:\n");
        string animRoot = "Assets/Resources/Data/Animations/";
        foreach (string race in ShieldSocketMeshFrame.SuspiciousRepairBodies)
        {
            string family = FamilyFor(race);
            string bodyPath = FindBodyPrefab(family, race);
            string rigPath = FindAnimRig(family, race);
            if (bodyPath == null || rigPath == null)
            {
                sb.AppendLine(race + ": skip missing body=" + bodyPath + " rig=" + rigPath);
                continue;
            }

            var authored = ReadSocketPair(bodyPath);
            if (!authored.HasValue)
            {
                sb.AppendLine(race + ": body sockets missing");
                continue;
            }

            bool dirty = ApplySocketsToRig(rigPath, authored.Value, sb, race);
            sb.AppendLine(race + (dirty ? " rig updated" : " rig already aligned"));
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return sb.ToString();
    }

    public static string ExtractAndWrite()
    {
        var root = new JObject();
        var sb = new StringBuilder("Shield socket bind catalog:\n");
        foreach (var (family, race) in PlayableBodies)
        {
            string rigPath = FindAnimRig(family, race);
            if (rigPath == null)
            {
                sb.AppendLine(race + ": no rig");
                continue;
            }

            if (!TryReadMeshFrame(rigPath, out var weaponL, out var shieldL, out var meshOnShield))
            {
                sb.AppendLine(race + ": bone read failed " + rigPath);
                continue;
            }

            root[race] = new JObject
            {
                ["rigPrefab"] = rigPath,
                ["weaponL"] = Quat(weaponL),
                ["shieldL"] = Quat(shieldL),
                ["meshOnShield"] = Quat(meshOnShield),
            };
            sb.AppendLine(race + " ok " + rigPath);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutputStreamingPath)!);
        File.WriteAllText(OutputStreamingPath, root.ToString(Newtonsoft.Json.Formatting.Indented));
        AssetDatabase.ImportAsset(OutputStreamingPath);
        sb.AppendLine("wrote " + OutputStreamingPath + " bodies=" + root.Count);
        return sb.ToString();
    }

    static bool TryReadMeshFrame(
        string rigPath,
        out Quaternion weaponL,
        out Quaternion shieldL,
        out Quaternion meshOnShield)
    {
        weaponL = shieldL = meshOnShield = Quaternion.identity;
        var go = LoadRigInstance(rigPath);
        if (go == null)
            return false;
        try
        {
            Transform w = FindBone(go.transform, "Weapon_L_Bone");
            Transform s = FindBone(go.transform, "Shield_L_Bone");
            if (w == null || s == null)
                return false;
            weaponL = w.localRotation;
            shieldL = s.localRotation;
            meshOnShield = weaponL * Quaternion.Inverse(shieldL);
            return true;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static bool ApplySocketsToRig(string rigPath, (Quaternion weapon, Quaternion shield) pair, StringBuilder sb, string race)
    {
        var root = PrefabUtility.LoadPrefabContents(rigPath);
        bool dirty = false;
        try
        {
            Transform w = FindBone(root.transform, "Weapon_L_Bone");
            Transform s = FindBone(root.transform, "Shield_L_Bone");
            if (w != null && Quaternion.Angle(w.localRotation, pair.weapon) > 0.05f)
            {
                w.localRotation = pair.weapon;
                dirty = true;
                sb.AppendLine("  " + race + " Weapon_L_Bone");
            }

            if (s != null && Quaternion.Angle(s.localRotation, pair.shield) > 0.05f)
            {
                s.localRotation = pair.shield;
                dirty = true;
                sb.AppendLine("  " + race + " Shield_L_Bone");
            }

            if (dirty)
                PrefabUtility.SaveAsPrefabAsset(root, rigPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return dirty;
    }

    static (Quaternion weapon, Quaternion shield)? ReadSocketPair(string bodyPath)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(bodyPath);
        if (pf == null)
            return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
        try
        {
            Transform w = FindBone(go.transform, "Weapon_L_Bone");
            Transform s = FindBone(go.transform, "Shield_L_Bone");
            if (w == null || s == null)
                return null;
            return (w.localRotation, s.localRotation);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static GameObject LoadRigInstance(string rigPath)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(rigPath);
        if (pf == null)
            return null;
        return (GameObject)PrefabUtility.InstantiatePrefab(pf);
    }

    static string FindAnimRig(string family, string race)
    {
        string animRoot = "Assets/Resources/Data/Animations/";
        string[] cands =
        {
            animRoot + family + "/" + race + "/" + race + "_anim_player.prefab",
            animRoot + family + "/" + race + "/Models/anim/" + race + "_anim_user.prefab",
            animRoot + family + "/" + race + "/Models/anim/" + race + "_anim.prefab",
            animRoot + "Orc/" + race + "/" + race + "_anim_player.prefab",
            animRoot + "Dwarf/MDwarf/Models/anim/MDwarf_anim_player.prefab",
        };
        if (race == "MDwarf")
            return FindFirst(animRoot + "Dwarf/MDwarf/Models/anim/MDwarf_anim_player.prefab",
                animRoot + "Dwarf/MDwarf/Models/anim/MDwarf_anim_user.prefab");
        if (race == "MDarkElf")
            return FindFirst(animRoot + "DarkElf/MDarkElf/Models/anim/MDarkElf_anim.prefab",
                animRoot + "DarkElf/MDarkElf/MDarkElf_anim_player.prefab");
        if (race == "FElf")
            return FindFirst(animRoot + "Elf/FElf/Models/anim/FElf_anim_user.prefab",
                animRoot + "Elf/FElf/FElf_anim_player.prefab");
        if (race == "MElf")
            return FindFirst(animRoot + "Elf/MElf/MElf_anim_player.prefab",
                animRoot + "Elf/MElf/Models/anim/MElf_anim_user.prefab");
        return FindFirst(cands);
    }

    static string FindBodyPrefab(string family, string race)
    {
        string[] searchRoots =
        {
            "Assets/Resources/Data/Animations/" + family,
            "Assets/Resources/Data/Animations/Orc",
            "Assets/Resources/Data/Animations/Shaman",
            "Assets/Resources/Data/Animations/Dwarf",
            "Assets/Resources/Data/Animations/Elf",
            "Assets/Resources/Data/Animations/DarkElf",
            "Assets/Resources/Data/Animations/Magic",
            "Assets/Resources/Data/Animations/Fighter",
        };
        foreach (string root in searchRoots)
        {
            if (!AssetDatabase.IsValidFolder(root))
                continue;
            foreach (string guid in AssetDatabase.FindAssets(race + "_m t:Prefab", new[] { root }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string fn = Path.GetFileNameWithoutExtension(p);
                if (!fn.StartsWith(race + "_m", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!fn.EndsWith("_u", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (fn.Contains("_l", StringComparison.OrdinalIgnoreCase)
                    || fn.Contains("_b", StringComparison.OrdinalIgnoreCase)
                    || fn.Contains("_g", StringComparison.OrdinalIgnoreCase)
                    || fn.Contains("_h", StringComparison.OrdinalIgnoreCase)
                    || fn.Contains("_f", StringComparison.OrdinalIgnoreCase))
                    continue;
                return p;
            }
        }

        return null;
    }

    static string FamilyFor(string race) => race switch
    {
        "MFighter" or "FFighter" => "Fighter",
        "MElf" or "FElf" => "Elf",
        "MDarkElf" or "FDarkElf" => "DarkElf",
        "MDwarf" or "FDwarf" => "Dwarf",
        "MOrc" or "FOrc" or "MShaman" or "FShaman" => "Orc",
        _ => "Magic",
    };

    static JObject Quat(Quaternion q) => new JObject
    {
        ["x"] = q.x,
        ["y"] = q.y,
        ["z"] = q.z,
        ["w"] = q.w,
    };

    static Transform FindBone(Transform root, string name)
    {
        if (root.name == name)
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform c = FindBone(root.GetChild(i), name);
            if (c != null)
                return c;
        }

        return null;
    }

    static string FindFirst(params string[] paths)
    {
        foreach (string p in paths)
            if (AssetDatabase.LoadAssetAtPath<GameObject>(p) != null)
                return p;
        return null;
    }
}
#endif