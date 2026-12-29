#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class L2CharCreateHairPrefabBuilder
{
    const int HairColorCount = 4;
    const string AnimRoot = "Assets/Resources/Data/Animations";
    const string SysTexRoot = "Assets/Resources/Data/SysTextures";

    public static void RunCli()
    {
        RefreshHairMaterials();
        RebuildAllFaces();
        string[] races = BatchArgs.After(nameof(RunCli));
        if (races.Length == 0) { RebuildAll(); return; }
        foreach (string raceName in races)
        {
            if (!Enum.TryParse(raceName, ignoreCase: true, out CharacterRaceAnimation race))
                throw new InvalidOperationException("[CharCreateHair] unknown race " + raceName);
            RebuildRace(race);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [MenuItem("Fineage/Character Create/Rebuild Hair Prefabs (all 14 bodies)")]
    public static void RebuildAll()
    {
        var log = new List<string>();
        foreach (CharacterRaceAnimation race in HairGrpCatalog.PlayableRaces)
            log.Add(RebuildRace(race));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[CharCreateHair] " + string.Join(" | ", log));
    }

    public static int RefreshHairMaterials()
    {
        EnsureAllHairMaterials();
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(L2ActorRaceMaterials.ShaderPath);
        if (shader == null)
            throw new InvalidOperationException("Missing shader " + L2ActorRaceMaterials.ShaderPath);
        var props = L2ActorMaterialSetup.CollectPropsIndex(null);
        int n = 0;
        foreach (CharacterRaceAnimation race in HairGrpCatalog.PlayableRaces)
        {
            string folder = SysTexRoot + "/" + race + "/Materials";
            if (!AssetDatabase.IsValidFolder(folder)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.IndexOf("_m00_", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                if (tex == null && mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");
                L2ActorMaterialSetupEditor.ApplyToMaterial(mat, shader, tex, name, props, logMissingTexture: true);
                EditorUtility.SetDirty(mat);
                n++;
            }
        }
        return n;
    }

    static void EnsureAllHairMaterials()
    {
        foreach (CharacterRaceAnimation race in HairGrpCatalog.PlayableRaces)
        {
            string raceId = race.ToString();
            for (int style = 0; style < HairGrpCatalog.CharCreateStyleCount(race); style++)
            {
                if (!HairGrpCatalog.TryGetSlot(race, (byte)style, out HairGrpCatalog.HairSlotPair slot))
                    continue;
                for (int color = 0; color < HairColorCount; color++)
                {
                    if (slot.HasFront)
                        EnsureHairMaterial(raceId, raceId + "_m" + style.ToString("000") + "_t0" + color + "_m00_ah");
                    if (slot.HasBack)
                        EnsureHairMaterial(raceId, raceId + "_m" + style.ToString("000") + "_t0" + color + "_m00_bh");
                }
            }
        }
    }

    static void EnsureHairMaterial(string raceId, string texStem)
    {
        string matPath = SysTexRoot + "/" + raceId + "/Materials/" + texStem + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null)
            return;
        string texPath = ResolveHairTextureAsset(raceId, texStem);
        if (texPath == null)
        {
            throw new InvalidOperationException(
                "[CharCreateHair] missing retail hair texture for material stem="
                + texStem + " under SysTextures/" + raceId);
        }

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(L2ActorRaceMaterials.ShaderPath);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        var props = L2ActorMaterialSetup.CollectPropsIndex(null);
        Material mat = L2ActorMaterialSetupEditor.CreateActorMaterial(shader, tex, texStem, props, logMissingTexture: true);
        if (mat == null)
            throw new InvalidOperationException("[CharCreateHair] failed to create material for " + texStem);
        Directory.CreateDirectory(Path.GetDirectoryName(matPath) ?? ".");
        AssetDatabase.CreateAsset(mat, matPath);
    }

    static string ResolveHairTextureAsset(string raceId, string texStem)
    {
        string bodyDir = SysTexRoot + "/" + raceId;
        string direct = bodyDir + "/" + texStem + ".png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(direct) != null)
            return direct;
        string ori = bodyDir + "/" + texStem + "_ori.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(ori) != null)
            return ori;
        foreach (string guid in AssetDatabase.FindAssets(texStem + " t:Texture2D", new[] { bodyDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.Equals(texStem, StringComparison.OrdinalIgnoreCase)
                || name.Equals(texStem + "_ori", StringComparison.OrdinalIgnoreCase))
                return path;
        }

        return null;
    }

    public static void RebuildAllFaces()
    {
        foreach (CharacterRaceAnimation race in HairGrpCatalog.PlayableRaces)
            RebuildFaces(race);
    }

    public static void RebuildFaces(CharacterRaceAnimation race)
    {
        string raceId = race.ToString();
        string gearRace = CharacterRaceParser.ParseRace(race).ToString();
        string faceDir = AnimRoot + "/" + gearRace + "/" + raceId + "/Faces";
        string fbx = ResolveHairFbx(RigFor(raceId).Models, raceId + "_m000_f");
        if (fbx == null)
            throw new InvalidOperationException("[CharCreateHair] missing face FBX for " + raceId);
        for (int face = 0; face < 3; face++)
        {
            string key = raceId + "_m000_t0" + face + "_f";
            Material faceMat = LoadFaceMaterial(raceId, key);
            if (faceMat == null)
                throw new InvalidOperationException("[CharCreateHair] missing face material " + key);
            string key1 = key + "1";
            Material faceMat1 = LoadFaceMaterial(raceId, key1);
            Material[] mats = faceMat1 != null ? new[] { faceMat, faceMat1 } : new[] { faceMat };
            L2CharCreateHairPrefabWrap.WrapFbx(
                fbx,
                faceDir + "/" + raceId + "_f_" + face + ".prefab",
                raceId + "_f_" + face,
                mats);
        }
    }

    static Material LoadFaceMaterial(string raceId, string key)
    {
        string[] paths =
        {
            "Assets/Resources/Data/SysTextures/LineageFaceTex/Materials/" + key + ".mat",
            SysTexRoot + "/" + raceId + "/Materials/" + key + ".mat",
        };
        foreach (string path in paths)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
                return mat;
        }

        return null;
    }

    public static string RebuildRace(CharacterRaceAnimation race)
    {
        string raceId = race.ToString();
        MeterRig rig = RigFor(raceId);
        string modelsDir = rig.Models;
        string gearRace = CharacterRaceParser.ParseRace(race).ToString();
        string hairDir = AnimRoot + "/" + gearRace + "/" + raceId + "/Hair";
        Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath).FullName, hairDir));
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int built = 0;
        for (int style = 0; style < HairGrpCatalog.CharCreateStyleCount(race); style++)
        {
            if (!HairGrpCatalog.TryGetSlot(race, (byte)style, out HairGrpCatalog.HairSlotPair slot)) continue;
            for (int color = 0; color < HairColorCount; color++)
            {
                if (slot.HasFront)
                {
                    expected.Add(PrefabName(raceId, style, color, "ah"));
                    BuildOne(raceId, modelsDir, hairDir, style, color, "ah", slot.FrontAhIndex);
                    built++;
                }
                if (slot.HasBack)
                {
                    expected.Add(PrefabName(raceId, style, color, "bh"));
                    BuildOne(raceId, modelsDir, hairDir, style, color, "bh", slot.BackBhIndex);
                    built++;
                }
            }
        }
        int removed = RemoveUnexpectedPrefabs(hairDir, raceId, expected);
        return raceId + " built=" + built + " removed=" + removed;
    }

    static void BuildOne(string raceId, string modelsDir, string hairDir, int style, int color, string part, int meshIndex)
    {
        if (meshIndex < 0) return;
        string meshStem = raceId + "_m" + meshIndex.ToString("000") + "_m00_" + part;
        string fbx = ResolveHairFbx(modelsDir, meshStem);
        if (fbx == null)
            throw new InvalidOperationException("[CharCreateHair] missing FBX " + modelsDir + "/" + meshStem + ".fbx");
        string texStem = raceId + "_m" + style.ToString("000") + "_t0" + color + "_m00_" + part;
        string matPath = SysTexRoot + "/" + raceId + "/Materials/" + texStem + ".mat";
        EnsureHairMaterial(raceId, texStem);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
            throw new InvalidOperationException("[CharCreateHair] missing material " + matPath);
        L2CharCreateHairPrefabWrap.WrapFbx(
            fbx,
            hairDir + "/" + PrefabName(raceId, style, color, part) + ".prefab",
            raceId + "_h_" + style + "_" + color + "_" + part,
            new[] { mat });
    }

    static string ResolveHairFbx(string modelsDir, string meshStem)
    {
        string exact = modelsDir + "/" + meshStem + ".fbx";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(exact) != null)
            return exact;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { modelsDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), meshStem, StringComparison.OrdinalIgnoreCase))
                return path;
        }

        return null;
    }

    static string PrefabName(string raceId, int style, int color, string part) => raceId + "_h_" + style + "_" + color + "_" + part;

    static int RemoveUnexpectedPrefabs(string hairDir, string raceId, HashSet<string> expected)
    {
        if (!AssetDatabase.IsValidFolder(hairDir)) return 0;
        int removed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { hairDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            if (!name.StartsWith(raceId + "_h_", StringComparison.Ordinal) || expected.Contains(name)) continue;
            if (AssetDatabase.DeleteAsset(path)) removed++;
        }
        return removed;
    }

    static MeterRig RigFor(string raceId)
    {
        foreach (MeterRig rig in L2MeterRigs.Discover())
            if (rig.NamePrefixes.Any(p => string.Equals(p, raceId, StringComparison.OrdinalIgnoreCase)))
                return rig;
        throw new InvalidOperationException("[CharCreateHair] no meter rig for race " + raceId);
    }
}

public static class L2CharCreateHairPrefabWrap
{
    public static void WrapFbx(string fbxPath, string prefabPath, string name, Material[] materials)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (source == null) throw new InvalidOperationException("[CharCreateHair] missing fbx " + fbxPath);
        Directory.CreateDirectory(Path.GetDirectoryName(prefabPath) ?? ".");
        var root = new GameObject(name);
        root.layer = 6;
        try { root.tag = "User"; } catch (UnityException) { }
        var instance = UnityEngine.Object.Instantiate(source);
        instance.transform.SetParent(root.transform, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        if (materials != null && materials.Length > 0)
        {
            foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int count = Mathf.Min(materials.Length, Mathf.Max(1, r.sharedMaterials.Length));
                var slots = new Material[count];
                for (int i = 0; i < count; i++)
                    slots[i] = materials[i];
                r.sharedMaterials = slots;
            }
        }

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }
}
#endif
