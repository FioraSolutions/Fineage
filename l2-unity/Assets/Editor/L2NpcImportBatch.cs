#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Data-driven import of official Interlude town/village NPC FBX + textures.
/// Meter FBX (pskimport bScaleDown=True) then <see cref="L2TownNpcFbxImport.EnsureMeterContract"/>.
/// Wires Npc_Basic like the Dark Elf / Orc village builders. No per-npc gameplay branches.
/// </summary>
public static class L2NpcImportBatch
{
    const string AnimRoot = "Assets/Resources/Data/Animations";
    const string TexRoot = "Assets/Resources/Data/SysTextures/LineageNpcsTex";
    const string BasicController = "Assets/Resources/Data/Animations/Animator/_Template/Npc_Basic.controller";
    const string OverrideFolder = "Assets/Resources/Data/Animations/Animator/Npc";
    const string ActorShader = "Assets/Resources/Data/Shaders/World/L2ActorModulate2X.shader";
    static readonly string[] Suffixes = { "_t00_b00", "_t00_b01", "_t00_f", "_t00_h", "_t00_wand", "_t00", "_t01", "_t02", "_t03" };

    [Serializable]
    class Manifest
    {
        public Item[] items;
    }

    [Serializable]
    class Item
    {
        public string package;
        public string asset;
        public string[] textures;
        public bool skip_mesh;
        public bool humanoid = true;

        /// <summary>
        /// Static prop (event object, decoration) rather than a body. Materials are bound from the
        /// slots the FBX actually carries, resolved through the original UE2 props, instead of the
        /// humanoid <see cref="Suffixes"/> table, which would collapse distinct slots into one.
        /// </summary>
        public bool static_prop;

        /// <summary>Texture package the material slots live in, e.g. LineageNpcsTexEV.</summary>
        public string tex_package;
    }

    [MenuItem("L2/NPCs/Import Batch Manifest")]
    public static void RunCli()
    {
        string path = Environment.GetEnvironmentVariable("L2_NPC_IMPORT_MANIFEST");
        if (string.IsNullOrEmpty(path))
            path = "/tmp/npc-audit/batch_town_npcs_unity.json";
        Run(path);
    }

    public static void Run(string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            Debug.LogError("[NpcImport] missing manifest " + manifestPath);
            return;
        }

        Manifest manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
        if (manifest == null || manifest.items == null)
        {
            Debug.LogError("[NpcImport] empty manifest");
            return;
        }

        AnimatorController basic = AssetDatabase.LoadAssetAtPath<AnimatorController>(BasicController);
        if (basic == null)
        {
            Debug.LogError("[NpcImport] missing " + BasicController);
            return;
        }

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ActorShader);
        int ok = 0;
        for (int i = 0; i < manifest.items.Length; i++)
        {
            Item item = manifest.items[i];
            try
            {
                if (item.skip_mesh)
                {
                    EnsureMaterials(item, shader);
                    Debug.Log("[NpcImport] textures " + item.asset);
                    ok++;
                    continue;
                }

                string line = BuildOne(item, basic, shader);
                Debug.Log("[NpcImport] " + line);
                ok++;
            }
            catch (Exception e)
            {
                Debug.LogError("[NpcImport] FAIL " + item.package + "." + item.asset + " " + e);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[NpcImport] built " + ok + "/" + manifest.items.Length);
    }

    static string BuildOne(Item item, AnimatorController basic, Shader shader)
    {
        string folder = AnimRoot + "/" + item.package + "/" + item.asset;
        string fbxPath = ResolveModelFbxAssetPath(folder, item.asset);
        if (string.IsNullOrEmpty(fbxPath))
            throw new Exception("FBX missing under " + folder + "/Model for stem " + item.asset);

        AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
        L2TownNpcFbxImport.EnsureMeterContract(fbxPath);
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (src == null)
            throw new Exception("cannot load " + fbxPath);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(src);
        instance.name = item.asset;
        int entityLayer = LayerMask.NameToLayer("Entity");
        if (entityLayer >= 0)
            SetLayer(instance, entityLayer);

        if (item.humanoid)
        {
            try { L2TownNpcFbxImport.AssertHumanoidHeight(instance, item.asset); }
            catch (Exception e)
            {
                UnityEngine.Object.DestroyImmediate(instance);
                throw e;
            }
        }

        Dictionary<string, Material> mats;
        if (item.static_prop)
        {
            // A static prop's slots are bound individually below; the humanoid suffix table
            // would create unrelated materials and collapse distinct slots into one.
            mats = new Dictionary<string, Material>();
            AssignSlotMaterials(instance, item, shader);
        }
        else
        {
            mats = BindMaterials(item, shader);
            AssignMaterials(instance, mats, fbxPath, item);
            SyncFbxPlaceholderModelMaterials(fbxPath, item, mats);
        }
        L2ActorMeshPolicy.DisableSkeletonPlaceholders(instance.transform);
        L2ActorMeshPolicy.DisableAlphaOverlays(instance.transform);
        EnsureNpcComponents(instance, item.humanoid);
        var clips = ExtractClips(item.asset, fbxPath, folder + "/Model");
        Animator animator = instance.GetComponent<Animator>();
        if (animator != null && clips.Count > 0)
        {
            AnimatorOverrideController ov = LoadOrCreateOverride(item.asset, basic);
            ApplyOverrides(ov, clips);
            animator.runtimeAnimatorController = ov;
            animator.applyRootMotion = false;
        }

        string prefabPath = folder + "/" + item.asset + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        UnityEngine.Object.DestroyImmediate(instance);
        return item.asset + " clips=" + clips.Count + " mats=" + mats.Count;
    }

    static void EnsureMaterials(Item item, Shader shader)
    {
        BindMaterials(item, shader);
    }

    static Dictionary<string, Material> BindMaterials(Item item, Shader shader)
    {
        var map = new Dictionary<string, Material>();
        Directory.CreateDirectory(TexRoot + "/Materials");
        foreach (string suf in Suffixes)
        {
            string matPath = TexRoot + "/Materials/" + item.asset + suf + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Texture2D tex = LoadTex(item, suf);
            if (tex == null && mat == null)
                continue;
            if (mat == null)
            {
                if (shader == null || tex == null)
                    continue;
                mat = new Material(shader) { name = item.asset + suf };
                AssetDatabase.CreateAsset(mat, matPath);
            }

            var props = L2ActorMaterialSetup.CollectPropsIndex(null);
            L2ActorMaterialSetupEditor.ApplyToMaterial(
                mat,
                shader,
                tex,
                item.asset + suf,
                props,
                logMissingTexture: true);

            SyncModelMaterialCopy(
                AnimRoot + "/" + item.package + "/" + item.asset + "/Model/Materials",
                item.asset + suf,
                mat);

            map[suf] = mat;
        }

        // Also create leaf-named mats in the npcgrp package so GetNpc can bind them.
        if (item.textures != null)
        {
            for (int i = 0; i < item.textures.Length; i++)
            {
                string key = item.textures[i];
                if (!SysTextureKey.TrySplit(key, out string pkg, out string asset))
                    continue;
                string texPath = FindTexAsset("Assets/Resources/Data/SysTextures/" + pkg, asset);
                Texture2D tex = texPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null;
                if (tex == null)
                    continue;
                string matDir = "Assets/Resources/Data/SysTextures/" + pkg + "/Materials";
                Directory.CreateDirectory(matDir);
                string matPath = matDir + "/" + asset + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null && shader != null)
                {
                    mat = new Material(shader) { name = asset };
                    AssetDatabase.CreateAsset(mat, matPath);
                }

                if (mat != null)
                {
                    var props = L2ActorMaterialSetup.CollectPropsIndex(null);
                    L2ActorMaterialSetupEditor.ApplyToMaterial(mat, shader, tex, asset, props, logMissingTexture: true);
                }
            }
        }

        return map;
    }

    static Texture2D LoadTex(Item item, string suf)
    {
        string[] folders =
        {
            TexRoot,
            "Assets/Resources/Data/SysTextures/LineageNPCsTex",
            "Assets/Resources/Data/SysTextures/LineageNpcsTex3"
        };
        string[] stems = { item.asset + suf };
        string meshBase = MeshBaseName(item.asset);
        if (!string.Equals(meshBase, item.asset, StringComparison.Ordinal))
            stems = Append(stems, meshBase + suf);
        if (item.textures != null)
        {
            for (int i = 0; i < item.textures.Length; i++)
            {
                if (!SysTextureKey.TrySplit(item.textures[i], out _, out string leaf))
                    continue;
                string leafAlbedo = StripShaderSuffix(leaf);
                if (leaf.EndsWith(suf, StringComparison.OrdinalIgnoreCase) ||
                    leafAlbedo.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                {
                    stems = Append(stems, leaf);
                    stems = Append(stems, leafAlbedo);
                }
            }
        }

        for (int f = 0; f < folders.Length; f++)
        {
            for (int s = 0; s < stems.Length; s++)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(folders[f] + "/" + stems[s] + ".png");
                if (tex != null)
                    return tex;
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(folders[f] + "/" + stems[s] + ".tga");
                if (tex != null)
                    return tex;
            }
        }

        return null;
    }

    static string StripShaderSuffix(string leaf)
    {
        if (leaf.EndsWith("_sh", StringComparison.OrdinalIgnoreCase))
            return leaf.Substring(0, leaf.Length - 3);
        return leaf;
    }

    static string MeshBaseName(string asset)
    {
        int cut = asset.LastIndexOf('_');
        if (cut <= 0 || cut >= asset.Length - 1)
            return asset;
        if (asset[cut + 1] != 'm' && asset[cut + 1] != 'M')
            return asset;
        for (int i = cut + 2; i < asset.Length; i++)
        {
            if (!char.IsDigit(asset[i]))
                return asset;
        }
        return asset.Substring(0, cut);
    }

    /// <summary>Interlude mesh folders often name the FBX without the <c>_m00</c> suffix (e.g. a_chamberlain_MHuman.fbx).</summary>
    internal static string ResolveModelFbxAssetPath(string npcFolderAssetPath, string meshStem)
    {
        if (string.IsNullOrEmpty(npcFolderAssetPath) || string.IsNullOrEmpty(meshStem))
            return null;
        string modelDir = npcFolderAssetPath + "/Model";
        string[] candidates =
        {
            modelDir + "/" + meshStem + ".fbx",
            modelDir + "/" + MeshBaseName(meshStem) + ".fbx",
        };
        for (int i = 0; i < candidates.Length; i++)
        {
            if (File.Exists(Abs(candidates[i])))
                return candidates[i];
        }

        return null;
    }

    static string[] Append(string[] src, string extra)
    {
        for (int i = 0; i < src.Length; i++)
            if (src[i] == extra)
                return src;
        var next = new string[src.Length + 1];
        Array.Copy(src, next, src.Length);
        next[src.Length] = extra;
        return next;
    }

    /// <summary>
    /// FBX import leaves placeholder URP Lit mats under Model/Materials; mirror canonical SysTextures mats.
    /// </summary>
    static void SyncModelMaterialCopy(string modelMatDir, string matAssetName, Material canonical)
    {
        if (canonical == null)
            return;
        Directory.CreateDirectory(Abs(modelMatDir));
        string path = modelMatDir + "/" + matAssetName + ".mat";
        Material copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (copy == null)
        {
            copy = new Material(canonical) { name = matAssetName };
            AssetDatabase.CreateAsset(copy, path);
        }
        else
            EditorUtility.CopySerialized(canonical, copy);
        EditorUtility.SetDirty(copy);
    }

    /// <summary>
    /// FBX import leaves URP Lit stubs under Model/Materials for each Material:: name in the file
    /// (often different casing from SysTextures). Mirror the resolved actor material for every slot.
    /// </summary>
    static void SyncFbxPlaceholderModelMaterials(string fbxPath, Item item, Dictionary<string, Material> mats)
    {
        if (mats == null || mats.Count == 0)
            return;
        string modelMatDir = AnimRoot + "/" + item.package + "/" + item.asset + "/Model/Materials";
        foreach (string fbxName in ReadFbxMaterialNames(Abs(fbxPath)))
        {
            if (string.IsNullOrEmpty(fbxName) || fbxName.StartsWith("material_", StringComparison.OrdinalIgnoreCase))
                continue;
            Material canonical = ResolveSlotMaterial(fbxName, mats);
            if (canonical == null)
                continue;
            SyncModelMaterialCopy(modelMatDir, fbxName, canonical);
        }
    }

    static string FindTexAsset(string folder, string asset)
    {
        string png = folder + "/" + asset + ".png";
        if (File.Exists(Abs(png)))
            return png;
        string tga = folder + "/" + asset + ".tga";
        if (File.Exists(Abs(tga)))
            return tga;
        return null;
    }

    /// <summary>
    /// Binds each FBX material slot to the texture the original UE2 material actually uses.
    /// A slot name is a UE2 object; a Shader is followed through its props to the Diffuse texture,
    /// a Texture is used as is. Nothing is guessed from the mesh name and no material property is
    /// written here: cull / blend / zwrite / cutoff come from
    /// <see cref="L2ActorMaterialSetupEditor.ApplyToMaterial"/> so the one apply point stays the
    /// only writer (see L2Ue2MaterialApply). An unresolvable slot is an error naming the mesh,
    /// the slot, the texture package and the path.
    /// </summary>
    /// <summary>
    /// Material slot names in FBX order. The FBX importer runs with materialImportMode 0 like every
    /// other actor mesh in the repo, so Unity does not expose the names; they are carried in the
    /// manifest, transcribed from the original package by the export step. The count is checked
    /// against the mesh, so a reordered export fails loudly instead of binding the wrong texture.
    /// </summary>
    static string[] SlotNames(GameObject root, Item item)
    {
        int slotCount = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.sharedMaterials != null)
                slotCount += renderer.sharedMaterials.Length;
        }
        string[] names = item.textures ?? new string[0];
        if (names.Length == slotCount)
            return names;

        Debug.LogError("[NpcImport] mesh " + item.package + "." + item.asset + ": manifest lists "
            + names.Length + " material slots but the FBX has " + slotCount
            + "; refusing to bind by position because the order is not established");
        return new string[0];
    }

    static void AssignSlotMaterials(GameObject root, Item item, Shader shader)
    {
        string texFolder = "Assets/Resources/Data/SysTextures/" + item.tex_package;
        // One props lookup for the whole repo: the same call every other builder makes. It is not
        // given a SysTextures root here on purpose — that is a second discovery path, and the
        // canonical one is being extended inside L2Ue2MaterialApply. Until that lands, a shader
        // slot in a SysTextures package reports the concrete error below instead of being guessed.
        var props = L2ActorMaterialSetup.CollectPropsIndex(null);
        string[] slotNames = SlotNames(root, item);
        int slot = 0;
        int bound = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] slots = renderer.sharedMaterials;
            if (slots == null || slots.Length == 0)
                continue;
            for (int i = 0; i < slots.Length; i++, slot++)
            {
                string slotName = slot < slotNames.Length ? slotNames[slot] : null;
                if (string.IsNullOrEmpty(slotName))
                {
                    Debug.LogError("[NpcImport] mesh " + item.package + "." + item.asset
                        + " renderer " + renderer.name + " slot " + slot + " has no material name");
                    continue;
                }

                string textureName = ResolveDiffuse(slotName, props, item, renderer.name, slot);
                if (textureName == null)
                    continue;

                string texPath = texFolder + "/" + textureName + ".png";
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex == null)
                {
                    Debug.LogError("[NpcImport] mesh " + item.package + "." + item.asset
                        + " renderer " + renderer.name + " slot " + slot + " material " + slotName
                        + ": diffuse texture " + textureName + " has no asset at " + texPath
                        + " (package " + item.tex_package + ")");
                    continue;
                }

                string matDir = texFolder + "/Materials";
                Directory.CreateDirectory(Abs(matDir));
                string matPath = matDir + "/" + slotName + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = L2ActorMaterialSetupEditor.CreateActorMaterial(
                        shader, tex, slotName, props, logMissingTexture: false);
                    if (mat == null)
                    {
                        Debug.LogError("[NpcImport] mesh " + item.package + "." + item.asset
                            + " material " + slotName + ": actor shader missing");
                        continue;
                    }
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    L2ActorMaterialSetupEditor.ApplyToMaterial(mat, shader, tex, slotName, props, false);
                }

                SyncModelMaterialCopy(
                    AnimRoot + "/" + item.package + "/" + item.asset + "/Model/Materials",
                    slotName,
                    mat);

                slots[i] = mat;
                bound++;
            }
            renderer.sharedMaterials = slots;
        }

        if (bound == 0)
            Debug.LogError("[NpcImport] mesh " + item.package + "." + item.asset
                + ": no material slot resolved to a texture in " + texFolder);
    }

    static bool TextureExists(Item item, string name)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/Resources/Data/SysTextures/" + item.tex_package + "/" + name + ".png") != null;
    }

    /// <summary>
    /// UE2 leaf name for a slot: a Shader is followed to the Diffuse it names (the shader object
    /// carries no pixels), a Texture is itself. Returns null, after logging, when the chain breaks.
    /// </summary>
    static string ResolveDiffuse(string slotName, Dictionary<string, string> props, Item item, string rendererName, int slot)
    {
        // A shader or modifier object carries no pixels: it is only resolvable through its props.
        // A plain Texture name is itself the albedo, so no props are required for it.
        if (!props.TryGetValue(slotName, out string propsPath))
        {
            if (TextureExists(item, slotName))
                return slotName;
            Debug.LogError("[NpcImport] mesh " + item.package + "." + item.asset + " renderer "
                + rendererName + " slot " + slot + " material " + slotName
                + ": no *.props.txt for it and no " + slotName + ".png under SysTextures/"
                + item.tex_package + " (it is neither a texture nor a documented shader)");
            return null;
        }

        string text = File.ReadAllText(propsPath);
        var match = System.Text.RegularExpressions.Regex.Match(text, @"^\s*Diffuse\s*=\s*Texture'([^']+)'", System.Text.RegularExpressions.RegexOptions.Multiline);
        if (!match.Success)
        {
            Debug.LogError("[NpcImport] mesh " + item.package + "." + item.asset + " material "
                + slotName + ": props " + propsPath + " has no Diffuse Texture'...' to follow");
            return null;
        }

        string reference = match.Groups[1].Value;
        int dot = reference.LastIndexOf('.');
        return dot >= 0 ? reference.Substring(dot + 1) : reference;
    }

    internal static string[] ReadFbxMaterialNames(string absFbxPath)
    {
        if (string.IsNullOrEmpty(absFbxPath) || !File.Exists(absFbxPath))
            return Array.Empty<string>();
        byte[] bytes = File.ReadAllBytes(absFbxPath);
        string ascii = System.Text.Encoding.ASCII.GetString(bytes);
        var matches = System.Text.RegularExpressions.Regex.Matches(ascii, @"Material::([A-Za-z0-9_.\-]+)");
        if (matches.Count == 0)
            matches = System.Text.RegularExpressions.Regex.Matches(ascii, @"([A-Za-z0-9_.\-]+)\x00\x01Material");
        var names = new List<string>(matches.Count);
        for (int i = 0; i < matches.Count; i++)
            names.Add(matches[i].Groups[1].Value);
        return names.ToArray();
    }

    internal static Material PickSingleSlotMaterial(string rendererName, Dictionary<string, Material> mats)
    {
        if (mats == null || mats.Count == 0)
            return null;
        string n = (rendererName ?? "").ToLowerInvariant();
        Material pick = null;
        if (n.EndsWith("_wand") || n.Contains("_t00_wand"))
            mats.TryGetValue("_t00_wand", out pick);
        else if (n.EndsWith("_b00") || n.Contains("_t00_b00"))
            mats.TryGetValue("_t00_b00", out pick);
        else if (n.EndsWith("_b01") || n.Contains("_t00_b01"))
            mats.TryGetValue("_t00_b01", out pick);
        else if (n.EndsWith("_f") || n.Contains("_t00_f"))
            mats.TryGetValue("_t00_f", out pick);
        else if (n.EndsWith("_h") || n.Contains("_t00_h"))
            mats.TryGetValue("_t00_h", out pick);
        else if (n.EndsWith("_t00") || n.Contains("_t00_"))
            mats.TryGetValue("_t00", out pick);
        else if (n.EndsWith("_t01") || n.Contains("_t01_"))
            mats.TryGetValue("_t01", out pick);

        if (pick == null && mats.TryGetValue("_t00_b00", out var body))
            pick = body;
        if (pick == null && mats.TryGetValue("_t00", out var t00))
            pick = t00;
        return pick;
    }

    static Material ResolveSlotMaterial(string slotName, Dictionary<string, Material> mats)
    {
        if (string.IsNullOrEmpty(slotName))
            return null;
        string leaf = slotName;
        int dot = leaf.LastIndexOf('.');
        if (dot >= 0)
            leaf = leaf.Substring(dot + 1);

        string lower = leaf.ToLowerInvariant();
        foreach (string suf in Suffixes)
        {
            if (lower.EndsWith(suf) && mats.TryGetValue(suf, out Material m) && m != null)
                return m;
        }

        string direct = TexRoot + "/Materials/" + leaf + ".mat";
        Material loaded = AssetDatabase.LoadAssetAtPath<Material>(direct);
        if (loaded != null)
            return loaded;
        return null;
    }

    static void AssignMaterials(GameObject root, Dictionary<string, Material> mats, string fbxPath, Item item)
    {
        if (root == null || mats.Count == 0)
            return;

        string[] fbxSlotNames = ReadFbxMaterialNames(Abs(fbxPath));
        bool hasNamedFbxSlots = fbxSlotNames.Length > 0
            && !fbxSlotNames[0].StartsWith("material_", StringComparison.OrdinalIgnoreCase);

        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
                continue;

            var slots = renderer.sharedMaterials;
            if (slots == null || slots.Length <= 1)
            {
                Material pick = PickSingleSlotMaterial(renderer.name, mats);
                if (pick == null)
                    continue;
                if (slots == null || slots.Length == 0)
                    renderer.sharedMaterial = pick;
                else
                {
                    slots[0] = pick;
                    renderer.sharedMaterials = slots;
                }
                renderer.enabled = true;
                continue;
            }

            // Multi-slot mesh: bind each submesh slot individually from FBX material names or manifest order.
            // Never collapse distinct submesh slots onto a single material based on renderer.name (#2531).
            string[] orderedNames = null;
            if (hasNamedFbxSlots && fbxSlotNames.Length == slots.Length)
                orderedNames = fbxSlotNames;
            else if (item != null && item.textures != null && item.textures.Length == slots.Length)
                orderedNames = item.textures;

            if (orderedNames != null)
            {
                bool allResolved = true;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material m = ResolveSlotMaterial(orderedNames[i], mats);
                    if (m == null)
                    {
                        Debug.LogError("[NpcImport] mesh " + (item != null ? item.asset : root.name)
                            + " renderer " + renderer.name + " slot " + i + " (" + orderedNames[i]
                            + "): missing material; refusing to collapse slot onto another texture");
                        allResolved = false;
                        continue;
                    }
                    slots[i] = m;
                }
                if (allResolved)
                    renderer.sharedMaterials = slots;
            }
            else
            {
                var orderedMats = new List<Material>(slots.Length);
                foreach (string suf in Suffixes)
                {
                    if (mats.TryGetValue(suf, out Material m) && m != null)
                        orderedMats.Add(m);
                }
                if (orderedMats.Count == slots.Length)
                {
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = orderedMats[i];
                    renderer.sharedMaterials = slots;
                }
                else
                {
                    Debug.LogError("[NpcImport] mesh " + (item != null ? item.asset : root.name)
                        + " renderer " + renderer.name + " has " + slots.Length
                        + " material slots but FBX names=" + fbxSlotNames.Length
                        + " and matched suffixes=" + orderedMats.Count
                        + "; refusing to collapse all slots onto one material");
                }
            }

            renderer.enabled = true;
        }
    }

    static Dictionary<string, AnimationClip> ExtractClips(string stem, string fbxPath, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var map = new Dictionary<string, AnimationClip>();
        foreach (var src in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>())
        {
            if (src.name.StartsWith("__preview__"))
                continue;
            string safe = stem + ".ao_" + src.name.Replace('|', '_').Replace(' ', '_');
            string path = outDir + "/" + safe + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(src, existing);
                PostProcessNpcClip(existing);
                EditorUtility.SetDirty(existing);
                map[Normalize(src.name)] = existing;
            }
            else
            {
                var copy = UnityEngine.Object.Instantiate(src);
                copy.name = safe;
                PostProcessNpcClip(copy);
                AssetDatabase.CreateAsset(copy, path);
                map[Normalize(src.name)] = copy;
            }
        }

        MergeSiblingModelAnimClips(stem, outDir, map);
        return map;
    }

    /// <summary>
    /// Town NPC mesh FBXs are often static (meter contract) while locomotion lives as sibling
    /// <c>Model/*.anim</c> exports. Import must wire overrides from those clips, not only embedded FBX takes.
    /// </summary>
    internal static void MergeSiblingModelAnimClips(
        string stem,
        string modelDirAssetPath,
        Dictionary<string, AnimationClip> map)
    {
        if (map == null || string.IsNullOrEmpty(stem) || string.IsNullOrEmpty(modelDirAssetPath))
            return;

        string prefix = stem + ".ao_";
        string absDir = Abs(modelDirAssetPath);
        if (!Directory.Exists(absDir))
            return;

        foreach (string absPath in Directory.EnumerateFiles(absDir, prefix + "*.anim", SearchOption.TopDirectoryOnly))
        {
            string assetPath = modelDirAssetPath + "/" + Path.GetFileName(absPath);
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (clip == null)
                continue;

            string fileStem = Path.GetFileNameWithoutExtension(absPath);
            string takePart = fileStem.Length > prefix.Length
                ? fileStem.Substring(prefix.Length)
                : fileStem;
            string key = Normalize(takePart);
            if (!map.ContainsKey(key))
                map[key] = clip;
        }
    }

    static void PostProcessNpcClip(AnimationClip clip) =>
        L2AnimClipPipeline.PostProcessCreatureExportClip(clip);

    static string Normalize(string n)
    {
        n = n.ToLowerInvariant();
        int i = n.LastIndexOf('|');
        if (i >= 0)
            n = n.Substring(i + 1);
        if (n.StartsWith("ao_"))
            n = n.Substring(3);
        return n;
    }

    static AnimatorOverrideController LoadOrCreateOverride(string stem, AnimatorController basic)
    {
        Directory.CreateDirectory(OverrideFolder);
        string path = OverrideFolder + "/" + stem + ".overrideController";
        var ov = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        if (ov == null)
        {
            ov = new AnimatorOverrideController { runtimeAnimatorController = basic };
            AssetDatabase.CreateAsset(ov, path);
        }
        else
            ov.runtimeAnimatorController = basic;
        return ov;
    }

    internal static bool IsPeacefulWaitClipKey(string normalizedKey)
    {
        if (string.IsNullOrEmpty(normalizedKey))
            return false;
        string k = normalizedKey.ToLowerInvariant();
        if (!k.Contains("wait"))
            return false;
        if (k.Contains("spwait") || k.Contains("atkwait") || k.Contains("deathwait") || k.Contains("death_wait")
            || k.Contains("table_") || k.Contains("chair_"))
            return false;
        return true;
    }

    internal static AnimationClip SelectClipForSlot(string slotName, Dictionary<string, AnimationClip> clips)
    {
        if (clips == null || clips.Count == 0)
            return null;

        AnimationClip FindWhere(Func<string, bool> predicate, params string[] preferredSubstrings)
        {
            foreach (string sub in preferredSubstrings)
            {
                foreach (var kv in clips)
                {
                    string k = kv.Key.ToLowerInvariant();
                    if (predicate(k) && k.Contains(sub))
                        return kv.Value;
                }
            }
            foreach (var kv in clips)
            {
                if (predicate(kv.Key.ToLowerInvariant()))
                    return kv.Value;
            }
            return null;
        }

        AnimationClip wait = FindWhere(IsPeacefulWaitClipKey, "wait_hand", "wait_1hs", "wait_pole", "wait_bow", "wait");
        AnimationClip atkWait = FindWhere(k => k.Contains("atkwait"), "atkwait_hand", "atkwait_1hs", "atkwait");
        AnimationClip deathWait = FindWhere(k => k.Contains("deathwait") || k.Contains("death_wait"), "deathwait", "death_wait");
        AnimationClip death = FindWhere(k => k.Contains("death") && !k.Contains("deathwait") && !k.Contains("death_wait"), "death_hand", "death");
        AnimationClip social = FindWhere(k => k.Contains("social"), "social01", "social");
        AnimationClip spwait = FindWhere(k => k.Contains("spwait"), "spwait01", "spwait");
        AnimationClip walk = FindWhere(k => k.Contains("walk"), "walk_hand", "walk");
        AnimationClip run = FindWhere(k => k.Contains("run"), "run_hand", "run");
        AnimationClip atk = FindWhere(k => k.Contains("atk") && !k.Contains("atkwait"), "atk01_hand", "atk01", "atk");

        string slot = (slotName ?? "").ToLowerInvariant();
        if (slot.Contains("deathwait") || slot.Contains("death_wait"))
            return deathWait ?? death ?? wait;
        if (slot.Contains("death"))
            return death ?? wait;
        if (slot.Contains("social"))
            return social ?? wait;
        if (slot.Contains("walk"))
            return walk ?? wait;
        if (slot.Contains("run"))
            return run ?? walk ?? wait;
        if (slot.Contains("spwait"))
            return spwait ?? wait;
        if (slot.Contains("atkwait"))
            return atkWait ?? wait;
        if (slot.Contains("wait"))
            return wait;
        if (slot.Contains("atk"))
            return atk ?? atkWait ?? wait;
        return null;
    }

    static void ApplyOverrides(AnimatorOverrideController ov, Dictionary<string, AnimationClip> clips)
    {
        AnimationClip wait = SelectClipForSlot("wait_hand", clips);
        if (wait == null)
            Debug.LogError("[NpcImport] missing peaceful base wait clip for override " + ov.name);

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        ov.GetOverrides(pairs);
        var next = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        foreach (var kv in pairs)
        {
            string slot = kv.Key != null ? kv.Key.name : "";
            AnimationClip o = SelectClipForSlot(slot, clips);
            next.Add(new KeyValuePair<AnimationClip, AnimationClip>(kv.Key, o));
        }

        ov.ApplyOverrides(next);
        EditorUtility.SetDirty(ov);
    }

    static void EnsureNpcComponents(GameObject root, bool humanoid)
    {
        if (root.GetComponent<Animator>() == null)
            root.AddComponent<Animator>();
        if (root.GetComponent<NetworkAnimationController>() == null)
            root.AddComponent<NetworkAnimationController>();
        if (root.GetComponent<CharacterController>() == null)
        {
            var cc = root.AddComponent<CharacterController>();
            cc.height = humanoid ? 1.8f : 0.6f;
            cc.radius = humanoid ? 0.35f : 0.25f;
            cc.center = new Vector3(0f, humanoid ? 0.9f : 0.3f, 0f);
        }

        if (root.GetComponent<CharacterAnimationAudioHandler>() == null)
            root.AddComponent<CharacterAnimationAudioHandler>();
        if (root.GetComponent<NpcEntity>() == null)
            root.AddComponent<NpcEntity>();
        if (root.GetComponent<NpcIdleScheduler>() == null)
            root.AddComponent<NpcIdleScheduler>();
        if (root.GetComponent<NpcStateMachine>() == null)
            root.AddComponent<NpcStateMachine>();

        Transform click = root.transform.Find("click_area");
        if (click == null)
        {
            var go = new GameObject("click_area");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(0f, humanoid ? 0.9f : 0.3f, 0f);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = humanoid ? 1.8f : 0.6f;
            col.radius = humanoid ? 0.4f : 0.3f;
            col.isTrigger = true;
            go.tag = "Npc";
            int layer = LayerMask.NameToLayer("EntityClick");
            go.layer = layer >= 0 ? layer : 0;
        }
        else
            click.gameObject.tag = "Npc";
    }

    static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++)
        {
            Transform child = go.transform.GetChild(i);
            if (child.name == "click_area")
                continue;
            SetLayer(child.gameObject, layer);
        }
    }

    static string Abs(string assetPath)
    {
        return Path.Combine(Directory.GetCurrentDirectory(), assetPath);
    }
}
#endif
