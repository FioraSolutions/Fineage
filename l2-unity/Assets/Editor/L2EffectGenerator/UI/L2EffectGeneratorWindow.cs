#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// UI for the L2 effect generation pipeline.
/// Menu: Tools/L2 Effects/Effect Generator...
/// Select an effect folder; the tool reads .uc files and the HF268 launch table,
/// then builds ParticleGroupV2 prefabs (unified HLSL) and a CompositeEffectV2.
/// </summary>
public sealed class L2EffectGeneratorWindow : EditorWindow
{
    private const string PrefEffectName = "L2EffectGenerator.EffectName";
    private const string PrefEffectRootGuid = "L2EffectGenerator.EffectRootGuid";
    private const string PrefSkillId = "L2EffectGenerator.SkillVisualId";
    private const string PrefBindToGlobalEffect = "L2EffectGenerator.BindToGlobalEffect";

    private string _effectName = string.Empty;
    private DefaultAsset _effectRootFolder;
    private int _skillVisualId;
    private bool _bindToGlobalEffect = true;
    private Vector2 _scrollPosition;
    private string _lastFolderPath = string.Empty;

    [MenuItem("Tools/L2 Effects/Effect Generator...")]
    public static void Open()
    {
        var window = GetWindow<L2EffectGeneratorWindow>("L2 Effect Generator");
        window.minSize = new Vector2(520f, 420f);
        window.Show();
    }

    /// <summary>
    /// Level-up FX (Interlude e_u004_a — white aura + feathers). Rebuilds the existing
    /// L2Particle prefab in place (keeps GlobalEffect 99999 GUID) with unified emitters.
    /// Unity.exe -batchmode -nographics -quit -executeMethod L2EffectGeneratorWindow.GenerateLevelUpCli
    /// </summary>
    public static void GenerateLevelUpCli()
    {
        AssetDatabase.Refresh();
        L2EffectGeneratorFolderBuilder.BuildResult result =
            L2EffectGeneratorFolderBuilder.CreateDecoFromFolder(
                "Assets/Resources/Data/Effects/e_u004_a",
                "e_u004_a");

        for (int i = 0; i < result.LogLines.Count; i++)
            Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);

        if (!result.Success)
        {
            Debug.LogError("[L2EffectGenerator] " + result.ErrorMessage);
            EditorApplication.Exit(1);
            return;
        }

        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Batch entry: Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateQuestArrowCli
    /// Quest arrow (e_u088_a) and its arrival burst (e_u088_b) for QuestArrowEffect (DrawQuestArrow 0x10544600).
    /// </summary>
    public static void GenerateQuestArrowCli()
    {
        AssetDatabase.Refresh();
        foreach (string name in new[] { "e_u088_a", "e_u088_b" })
        {
            L2EffectGeneratorFolderBuilder.BuildResult result =
                L2EffectGeneratorFolderBuilder.CreateDecoFromFolder("Assets/Resources/Data/Effects/" + name, name);
            for (int i = 0; i < result.LogLines.Count; i++)
                Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);
            if (!result.Success)
            {
                Debug.LogError("[L2EffectGenerator] " + name + ": " + result.ErrorMessage);
                EditorApplication.Exit(1);
                return;
            }
        }

        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Batch entry: Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateHeroWeaponGlowCli
    /// Infinity / hero weapon emitters e_u092_a..k (weapongrp is_hero effA).
    /// Requires exported .uc under Assets/Resources/Data/Effects/&lt;name&gt;/ per class.
    /// </summary>
    public static void GenerateHeroWeaponGlowCli()
    {
        AssetDatabase.Refresh();
        string[] names =
        {
            "e_u092_a", "e_u092_b", "e_u092_c", "e_u092_d", "e_u092_e", "e_u092_f",
            "e_u092_g", "e_u092_h", "e_u092_i", "e_u092_j", "e_u092_k",
        };

        foreach (string name in names)
        {
            L2EffectGeneratorFolderBuilder.BuildResult result =
                L2EffectGeneratorFolderBuilder.CreateDecoFromFolder(
                    "Assets/Resources/Data/Effects/" + name,
                    name);
            for (int i = 0; i < result.LogLines.Count; i++)
                Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);
            if (!result.Success)
            {
                Debug.LogError("[L2EffectGenerator] " + name + ": " + result.ErrorMessage);
                EditorApplication.Exit(1);
                return;
            }
        }

        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Batch entry: Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateWeaponEnchantCuCli
    /// Weapon +4..+16 aura LineageEffect.c_u000..c_u008 (weapongrp effA index).
    /// </summary>
    public static void GenerateWeaponEnchantCuCli()
    {
        AssetDatabase.Refresh();
        for (int i = 0; i <= 8; i++)
        {
            string name = "c_u00" + i;
            L2EffectGeneratorFolderBuilder.BuildResult result =
                L2EffectGeneratorFolderBuilder.CreateDecoFromFolder(
                    "Assets/Resources/Data/Effects/" + name,
                    name);
            for (int j = 0; j < result.LogLines.Count; j++)
                Debug.Log("[L2EffectGenerator] " + result.LogLines[j]);
            if (!result.Success)
            {
                Debug.LogError("[L2EffectGenerator] " + name + ": " + result.ErrorMessage);
                EditorApplication.Exit(1);
                return;
            }
        }

        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Batch entry: Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateWindStrikeCli
    /// </summary>
    public static void GenerateWindStrikeCli()
    {
        GenerateCli(
            "Assets/Resources/Data/Effects/el_wind_strike",
            "el_wind_strike",
            1177);
    }

    /// <summary>
    /// Batch entry: Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateProminenceCli
    /// </summary>
    public static void GenerateProminenceCli()
    {
        AssetDatabase.Refresh();
        L2EffectGeneratorFolderBuilder.BuildResult result = L2EffectGeneratorFolderBuilder.CreateFromFolder(
            "Assets/Resources/Data/Effects/el_prominence",
            "el_prominence",
            1230,
            true);

        for (int i = 0; i < result.LogLines.Count; i++)
            Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);

        if (!result.Success)
        {
            Debug.LogError("[L2EffectGenerator] " + result.ErrorMessage);
            EditorApplication.Exit(1);
            return;
        }

        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Human Mystic→3rd VFX batch from human_mage_vfx_manifest.json.
    /// Unity.exe -batchmode -nographics -quit -executeMethod L2EffectGeneratorWindow.GenerateHumanMageBatchCli
    /// </summary>
    public static void GenerateHumanMageBatchCli()
    {
        AssetDatabase.Refresh();
        bool ok = TryRunHumanMageBatch(out string summary);
        Debug.Log("[L2EffectGenerator] " + summary);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    /// <summary>
    /// Bind-only pass: map every manifest server skill id onto existing composites
    /// (no regenerate). Use after GenerateHumanMageBatchCli or when alias rows were skipped.
    /// Unity.exe -executeMethod L2EffectGeneratorWindow.BindHumanMageManifestCli
    /// </summary>
    public static void BindHumanMageManifestCli()
    {
        AssetDatabase.Refresh();
        bool ok = TryBindHumanMageManifest(out string summary);
        Debug.Log("[L2EffectGenerator] " + summary);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool TryBindHumanMageManifest(out string summary)
    {
        const string ManifestPath =
            "Assets/Editor/L2EffectGenerator/Data/human_mage_vfx_manifest.json";
        string abs = Path.Combine(
            Directory.GetParent(Application.dataPath).FullName,
            ManifestPath);
        if (!File.Exists(abs))
        {
            summary = "missing manifest: " + ManifestPath;
            return false;
        }

        HumanMageManifest manifest = JsonUtility.FromJson<HumanMageManifest>(File.ReadAllText(abs));
        if (manifest == null || manifest.entries == null)
        {
            summary = "manifest empty";
            return false;
        }

        // Prefer the original pre-batch manifest if present — regenerate from disk path
        // already rewritten; bind uses current modes + folders.
        int ok = 0;
        int fail = 0;
        int skip = 0;
        for (int i = 0; i < manifest.entries.Length; i++)
        {
            HumanMageManifestEntry entry = manifest.entries[i];
            if (entry == null || entry.serverSkillIds == null || entry.serverSkillIds.Length == 0)
            {
                continue;
            }

            string mode = entry.mode ?? string.Empty;
            if (string.Equals(mode, "skip", StringComparison.OrdinalIgnoreCase))
            {
                skip++;
                continue;
            }

            string composite = entry.aliasComposite;
            if (string.Equals(mode, "generate", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(composite))
            {
                composite = entry.effectRoot + "/" + entry.folderName + "_composite.prefab";
            }

            if (string.IsNullOrWhiteSpace(composite) ||
                AssetDatabase.LoadAssetAtPath<GameObject>(composite) == null)
            {
                Debug.LogWarning(
                    "[L2EffectGenerator] bind skip visual " + entry.visualId +
                    " missing composite " + composite);
                fail++;
                continue;
            }

            if (!L2EffectGeneratorSkillBinder.TryBindAliases(
                    entry.serverSkillIds,
                    composite,
                    out string log,
                    out string err))
            {
                Debug.LogError("[L2EffectGenerator] " + err);
                fail++;
                continue;
            }

            Debug.Log("[L2EffectGenerator] " + log);
            ok++;
        }

        summary = "HumanMageBind done groups=" + ok + " skip=" + skip + " fail=" + fail;
        return fail == 0;
    }

    /// <summary>
    /// Shared entry for CLI and Editor request-runner (open Unity holds the lock).
    /// </summary>
    public static void GenerateLightElfBatchCli()
    {
        AssetDatabase.Refresh();
        bool ok = TryRunLightElfBatch(out string summary);
        Debug.Log("[L2EffectGenerator] " + summary);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool TryRunLightElfBatch(out string summary)
    {
        return TryRunManifestBatch(
            "Assets/Editor/L2EffectGenerator/Data/light_elf_vfx_manifest.json",
            "LightElfBatch",
            out summary);
    }

    public static void GenerateDarkElfBatchCli()
    {
        AssetDatabase.Refresh();
        bool ok = TryRunDarkElfBatch(out string summary);
        Debug.Log("[L2EffectGenerator] " + summary);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool TryRunDarkElfBatch(out string summary)
    {
        return TryRunManifestBatch(
            "Assets/Editor/L2EffectGenerator/Data/dark_elf_vfx_manifest.json",
            "DarkElfBatch",
            out summary);
    }

    /// <summary>
    /// All player classes VFX batch from player_vfx_manifest.json
    /// (tools/l2-effect/human_mage_vfx_manifest.py --classes <every player class> --out ...).
    /// Unity -batchmode -nographics -quit -executeMethod L2EffectGeneratorWindow.GeneratePlayerBatchCli
    /// </summary>
    public static void GeneratePlayerBatchCli()
    {
        AssetDatabase.Refresh();
        string manifest = Environment.GetEnvironmentVariable("FINEAGE_VFX_MANIFEST");
        bool ok = TryRunManifestBatch(
            string.IsNullOrWhiteSpace(manifest)
                ? "Assets/Editor/L2EffectGenerator/Data/player_vfx_manifest.json"
                : manifest,
            "PlayerBatch",
            out string summary);
        Debug.Log("[L2EffectGenerator] " + summary);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    /// <summary>
    /// Batch: rebuild existing effect folders in place (materials, prefabs,
    /// composite) without touching GlobalEffect bindings. Folder list comes from
    /// env FINEAGE_VFX_REGEN_LIST (a text file, one Assets/... effect root per line).
    /// </summary>
    public static void RegenerateFoldersCli()
    {
        AssetDatabase.Refresh();
        string listPath = Environment.GetEnvironmentVariable("FINEAGE_VFX_REGEN_LIST");
        if (string.IsNullOrWhiteSpace(listPath) || !File.Exists(listPath))
        {
            Debug.LogError("[L2EffectGenerator] FINEAGE_VFX_REGEN_LIST not set or missing");
            EditorApplication.Exit(1);
            return;
        }

        int ok = 0;
        int fail = 0;
        foreach (string raw in File.ReadAllLines(listPath))
        {
            string folder = raw.Trim();
            if (folder.Length == 0 || folder.StartsWith("#"))
            {
                continue;
            }

            if (!AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogError("[L2EffectGenerator] regen: missing folder " + folder);
                fail++;
                continue;
            }

            // Folder names carry the skill visual id (<name>_v<id> or viz_<id>);
            // it disambiguates classes shared by several visuals.
            int visualId = 0;
            System.Text.RegularExpressions.Match idMatch =
                System.Text.RegularExpressions.Regex.Match(
                    Path.GetFileName(folder), @"(?:_v|^viz_)(\d+)$");
            if (idMatch.Success)
            {
                int.TryParse(idMatch.Groups[1].Value, out visualId);
            }

            L2EffectGeneratorFolderBuilder.BuildResult result =
                L2EffectGeneratorFolderBuilder.CreateFromFolder(
                    folder,
                    Path.GetFileName(folder),
                    visualId,
                    false);
            for (int li = 0; li < result.LogLines.Count; li++)
            {
                Debug.Log("[L2EffectGenerator] " + result.LogLines[li]);
            }

            if (!result.Success)
            {
                Debug.LogError("[L2EffectGenerator] regen failed " + folder + ": " + result.ErrorMessage);
                fail++;
                continue;
            }

            ok++;
        }

        Debug.Log("[L2EffectGenerator] Regenerate done ok=" + ok + " fail=" + fail);
        EditorApplication.Exit(fail == 0 ? 0 : 1);
    }

    /// <summary>
    /// Generate effect prefabs from .uc files already copied under the listed
    /// effect folders, without touching GlobalEffect bindings.
    /// Env FINEAGE_VFX_GENERATE_LIST: text file, one Assets/... folder per line.
    /// </summary>
    public static void GenerateListedFoldersCli()
    {
        AssetDatabase.Refresh();
        string listPath = Environment.GetEnvironmentVariable("FINEAGE_VFX_GENERATE_LIST");
        if (string.IsNullOrWhiteSpace(listPath) || !File.Exists(listPath))
        {
            Debug.LogError("[L2EffectGenerator] FINEAGE_VFX_GENERATE_LIST not set or missing");
            EditorApplication.Exit(1);
            return;
        }

        int ok = 0;
        int fail = 0;
        foreach (string raw in File.ReadAllLines(listPath))
        {
            string folder = raw.Trim();
            if (folder.Length == 0 || folder.StartsWith("#"))
            {
                continue;
            }

            if (!AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogError("[L2EffectGenerator] generate: missing folder " + folder);
                fail++;
                continue;
            }

            L2EffectGeneratorFolderBuilder.BuildResult result =
                L2EffectGeneratorFolderBuilder.CreateFromFolder(
                    folder,
                    Path.GetFileName(folder),
                    0,
                    false);
            for (int li = 0; li < result.LogLines.Count; li++)
            {
                Debug.Log("[L2EffectGenerator] " + result.LogLines[li]);
            }

            if (!result.Success)
            {
                Debug.LogError("[L2EffectGenerator] generate failed " + folder + ": " + result.ErrorMessage);
                fail++;
                continue;
            }

            ok++;
        }

        Debug.Log("[L2EffectGenerator] GenerateListedFolders done ok=" + ok + " fail=" + fail);
        EditorApplication.Exit(fail == 0 ? 0 : 1);
    }


    public static bool TryRunHumanMageBatch(out string summary)
    {
        return TryRunManifestBatch(
            "Assets/Editor/L2EffectGenerator/Data/human_mage_vfx_manifest.json",
            "HumanMageBatch",
            out summary);
    }

    static bool TryRunManifestBatch(string manifestPath, string label, out string summary)
    {
        string ManifestPath = manifestPath;

        string abs = Path.Combine(
            Directory.GetParent(Application.dataPath).FullName,
            ManifestPath);
        if (!File.Exists(abs))
        {
            summary = "missing manifest: " + ManifestPath;
            Debug.LogError("[L2EffectGenerator] " + summary);
            return false;
        }

        HumanMageManifest manifest;
        try
        {
            manifest = JsonUtility.FromJson<HumanMageManifest>(File.ReadAllText(abs));
        }
        catch (Exception ex)
        {
            summary = "manifest parse failed: " + ex.Message;
            Debug.LogError("[L2EffectGenerator] " + summary);
            return false;
        }

        if (manifest == null || manifest.entries == null)
        {
            summary = "manifest empty";
            Debug.LogError("[L2EffectGenerator] " + summary);
            return false;
        }

        int aliasOk = 0;
        int genOk = 0;
        int fail = 0;
        int skip = 0;
        var onlyVisuals = new HashSet<int>();
        string onlyRaw = Environment.GetEnvironmentVariable("FINEAGE_VFX_VISUALS");
        if (!string.IsNullOrWhiteSpace(onlyRaw))
        {
            string[] parts = onlyRaw.Split(',');
            for (int p = 0; p < parts.Length; p++)
            {
                if (int.TryParse(parts[p].Trim(), out int vid))
                {
                    onlyVisuals.Add(vid);
                }
            }
        }

        for (int i = 0; i < manifest.entries.Length; i++)
        {
            HumanMageManifestEntry entry = manifest.entries[i];
            if (entry == null || entry.serverSkillIds == null || entry.serverSkillIds.Length == 0)
            {
                continue;
            }

            if (onlyVisuals.Count > 0 && !onlyVisuals.Contains(entry.visualId))
            {
                continue;
            }

            string mode = entry.mode ?? string.Empty;
            if (string.Equals(mode, "skip", StringComparison.OrdinalIgnoreCase))
            {
                skip++;
                Debug.LogWarning(
                    "[L2EffectGenerator] skip visual " + entry.visualId +
                    " skills=[" + string.Join(",", entry.serverSkillIds) + "]");
                continue;
            }

            if (string.Equals(mode, "alias", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(entry.aliasComposite))
                {
                    Debug.LogError(
                        "[L2EffectGenerator] alias missing composite for visual " + entry.visualId);
                    fail++;
                    continue;
                }

                if (!L2EffectGeneratorSkillBinder.TryBindAliases(
                        entry.serverSkillIds,
                        entry.aliasComposite,
                        out string aliasLog,
                        out string aliasErr))
                {
                    Debug.LogError("[L2EffectGenerator] " + aliasErr);
                    fail++;
                    continue;
                }

                Debug.Log("[L2EffectGenerator] " + aliasLog);
                aliasOk++;
                continue;
            }

            if (!string.Equals(mode, "generate", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[L2EffectGenerator] unknown mode " + mode);
                fail++;
                continue;
            }

            string folder = entry.effectRoot;
            string effectName = entry.folderName;
            if (string.IsNullOrWhiteSpace(folder) || !AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogError("[L2EffectGenerator] missing effect folder " + folder);
                fail++;
                continue;
            }

            int primaryId = entry.serverSkillIds[0];
            L2EffectGeneratorFolderBuilder.BuildResult result =
                L2EffectGeneratorFolderBuilder.CreateFromFolder(
                    folder,
                    effectName,
                    primaryId,
                    true);

            for (int li = 0; li < result.LogLines.Count; li++)
            {
                Debug.Log("[L2EffectGenerator] " + result.LogLines[li]);
            }

            if (!result.Success)
            {
                Debug.LogError(
                    "[L2EffectGenerator] generate failed visual " + entry.visualId +
                    ": " + result.ErrorMessage);
                fail++;
                continue;
            }

            string compositePath = folder + "/" + effectName + "_composite.prefab";
            if (entry.serverSkillIds.Length > 1)
            {
                var rest = new int[entry.serverSkillIds.Length - 1];
                Array.Copy(entry.serverSkillIds, 1, rest, 0, rest.Length);
                if (!L2EffectGeneratorSkillBinder.TryBindAliases(
                        rest,
                        compositePath,
                        out string restLog,
                        out string restErr))
                {
                    Debug.LogError("[L2EffectGenerator] " + restErr);
                    fail++;
                    continue;
                }

                Debug.Log("[L2EffectGenerator] " + restLog);
            }

            genOk++;
        }

        summary =
            label + " done alias=" + aliasOk +
            " generate=" + genOk + " skip=" + skip + " fail=" + fail;
        return fail == 0;
    }

    [Serializable]
    sealed class HumanMageManifest
    {
        public HumanMageManifestEntry[] entries;
    }

    [Serializable]
    sealed class HumanMageManifestEntry
    {
        public int visualId;
        public int[] serverSkillIds;
        public string[] effectClasses;
        public string folderName;
        public string effectRoot;
        public string mode;
        public string aliasComposite;
    }

    /// <summary>
    /// Batch entry: Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateHealCli
    /// </summary>
    public static void GenerateHealCli()
    {
        GenerateCli(
            "Assets/Resources/Data/Effects/wh_heal",
            "wh_heal",
            1011);
    }

    /// <summary>
    /// Wolf Collar skill 2046, skillgrp visual 1111, class su_summon_a_ca.
    /// Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateSummonCli
    /// </summary>
    public static void GenerateSummonCli()
    {
        AssetDatabase.Refresh();
        GenerateCli(
            "Assets/Resources/Data/Effects/su_summon_a_ca",
            "su_summon_a_ca",
            2046);
    }

    /// <summary>
    /// Every effect class named in StreamingAssets/Data/Meta/EnterEventgrp.txt.
    /// Unity.exe -executeMethod L2EffectGeneratorWindow.GenerateEnterEventsCli
    /// </summary>
    public static void GenerateEnterEventsCli()
    {
        AssetDatabase.Refresh();
        bool ok = true;
        foreach (string effectName in ReadEnterEventEffectNames())
        {
            string folder = "Assets/Resources/Data/Effects/" + effectName;
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogError("[L2EffectGenerator] missing folder " + folder);
                ok = false;
                continue;
            }

            L2EffectGeneratorFolderBuilder.BuildResult result =
                L2EffectGeneratorFolderBuilder.CreateFromFolder(folder, effectName, 0, false);
            for (int i = 0; i < result.LogLines.Count; i++)
                Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);
            if (!result.Success)
            {
                Debug.LogError("[L2EffectGenerator] " + result.ErrorMessage);
                ok = false;
                continue;
            }

            string compositePath = folder + "/" + effectName + "_composite.prefab";
            if (!L2EffectGeneratorSkillBinder.TryEnsureEnterEvent(
                    effectName,
                    compositePath,
                    out string bindLog,
                    out string bindError))
            {
                Debug.LogError("[L2EffectGenerator] " + bindError);
                ok = false;
                continue;
            }

            Debug.Log("[L2EffectGenerator] " + bindLog);
        }

        EditorApplication.Exit(ok ? 0 : 1);
    }

    static IEnumerable<string> ReadEnterEventEffectNames()
    {
        var names = new List<string>();
        var seen = new HashSet<string>();
        string path = Path.Combine(
            Application.dataPath,
            "StreamingAssets/Data/Meta/EnterEventgrp.txt");
        if (!File.Exists(path))
            return names;

        foreach (string line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("id\t"))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 8)
                continue;
            string effect = cols[7].Trim();
            int dot = effect.LastIndexOf('.');
            if (dot >= 0)
                effect = effect.Substring(dot + 1);
            if (effect.Length == 0 || !seen.Add(effect))
                continue;
            names.Add(effect);
        }

        return names;
    }

    /// <summary>
    /// NPC deco: one Emitter class → one L2Particle under Resources/Data/Effects/deco.
    /// Unity.exe -batchmode -nographics -quit -executeMethod L2EffectGeneratorWindow.GenerateNpcDecoCli
    /// Required: -decoName &lt;Interlude LineageEffect deco class&gt;
    /// </summary>
    /// <summary>
    /// World map emitters: one official definition → one L2Particle under
    /// Resources/Data/Effects/world. No skill id, no composite.
    /// Unity.exe -batchmode -nographics -quit -executeMethod L2EffectGeneratorWindow.GenerateWorldMapEmittersCli
    /// Optional: -worldEmitterName we_&lt;hash&gt; to build one class;
    /// -worldEmitterMap &lt;map&gt; to build only the classes that map's official
    /// rows reference; otherwise every subfolder (whole world).
    /// </summary>
    public static void GenerateWorldMapEmittersCli()
    {
        const string worldRoot = "Assets/Resources/Data/Effects/world";
        string only = ReadNamedArg("-worldEmitterName");
        string map = ReadNamedArg("-worldEmitterMap");
        AssetDatabase.Refresh();
        if (!AssetDatabase.IsValidFolder(worldRoot))
        {
            Debug.LogError("[L2EffectGenerator] world emitter root is missing: " + worldRoot);
            EditorApplication.Exit(1);
            return;
        }

        int ok = 0;
        int fail = 0;
        if (!string.IsNullOrWhiteSpace(only))
        {
            if (!GenerateDeco(worldRoot + "/" + only, only))
            {
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[L2EffectGenerator][world] generated " + only);
            return;
        }

        if (!string.IsNullOrWhiteSpace(map))
        {
            OfficialWorldEmitterTable.ClearForTests();
            OfficialWorldEmitterTable.Load();
            IReadOnlyList<OfficialWorldEmitterTable.Emitter> rows = OfficialWorldEmitterTable.ForMap(map);
            if (rows == null || rows.Count == 0)
            {
                Debug.LogError("[L2EffectGenerator][world] map '" + map + "' has no official world emitter rows");
                EditorApplication.Exit(1);
                return;
            }
            var classes = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (OfficialWorldEmitterTable.Emitter row in rows)
                if (!string.IsNullOrEmpty(row.prefabClass))
                    classes.Add(row.prefabClass);
            foreach (string name in classes)
            {
                if (!AssetDatabase.IsValidFolder(worldRoot + "/" + name))
                {
                    Debug.LogError("[L2EffectGenerator][world] map " + map + " references class " + name +
                                   " but " + worldRoot + "/" + name + " is missing");
                    fail++;
                    continue;
                }
                if (!GenerateDeco(worldRoot + "/" + name, name))
                    fail++;
                else
                    ok++;
            }
            Debug.Log("[L2EffectGenerator][world] GenerateWorldMapEmittersCli map=" + map +
                      " rows=" + rows.Count + " classes=" + classes.Count + " ok=" + ok + " fail=" + fail);
            EditorApplication.Exit(fail == 0 ? 0 : 1);
            return;
        }

        string full = Path.Combine(Directory.GetCurrentDirectory(), worldRoot);
        if (!Directory.Exists(full))
        {
            Debug.LogError("[L2EffectGenerator] world emitter directory is missing on disk: " + worldRoot);
            EditorApplication.Exit(1);
            return;
        }

        bool skipExisting = System.Array.Exists(
            System.Environment.GetCommandLineArgs(),
            a => string.Equals(a, "-skipExisting", StringComparison.OrdinalIgnoreCase));
        int skipped = 0;
        foreach (string dir in Directory.GetDirectories(full))
        {
            string name = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(name) || !name.StartsWith("we_"))
                continue;
            if (skipExisting && File.Exists(Path.Combine(dir, name + ".prefab")))
            {
                skipped++;
                continue;
            }
            if (!GenerateDeco(worldRoot + "/" + name, name))
                fail++;
            else
                ok++;
        }
        if (skipped > 0)
            Debug.Log("[L2EffectGenerator][world] GenerateWorldMapEmittersCli skipped=" + skipped);

        Debug.Log("[L2EffectGenerator][world] GenerateWorldMapEmittersCli ok=" + ok + " fail=" + fail);
        EditorApplication.Exit(fail == 0 ? 0 : 1);
    }

    public static void GenerateNpcDecoCli()
    {
        string effectName = ReadNamedArg("-decoName");
        if (string.IsNullOrWhiteSpace(effectName))
        {
            Debug.LogError("[L2EffectGenerator] GenerateNpcDecoCli requires -decoName <Interlude LineageEffect deco class>.");
            EditorApplication.Exit(1);
            return;
        }

        if (!GenerateDeco("Assets/Resources/Data/Effects/deco", effectName))
        {
            EditorApplication.Exit(1);
        }
    }

    static bool GenerateDeco(string decoRoot, string effectName)
    {
        AssetDatabase.Refresh();
        L2EffectGeneratorFolderBuilder.BuildResult result =
            L2EffectGeneratorFolderBuilder.CreateDecoFromFolder(decoRoot, effectName);

        for (int i = 0; i < result.LogLines.Count; i++)
        {
            string line = result.LogLines[i];
            if (line.IndexOf("ERROR", System.StringComparison.Ordinal) >= 0)
            {
                Debug.LogError("[L2EffectGenerator][deco] " + line);
            }
            else
            {
                Debug.Log("[L2EffectGenerator][deco] " + line);
            }
        }

        if (!result.Success)
        {
            Debug.LogError("[L2EffectGenerator][deco] " + result.ErrorMessage);
            return false;
        }

        return true;
    }

    static string ReadNamedArg(string name)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase) &&
                i + 1 < args.Length)
            {
                return args[i + 1];
            }

            if (args[i].StartsWith(name + "=", System.StringComparison.OrdinalIgnoreCase))
            {
                return args[i].Substring(name.Length + 1);
            }
        }

        return null;
    }

    static void GenerateCli(string folder, string effectName, int skillVisualId)
    {
        L2EffectGeneratorFolderBuilder.BuildResult result = L2EffectGeneratorFolderBuilder.CreateFromFolder(
            folder,
            effectName,
            skillVisualId,
            true);

        for (int i = 0; i < result.LogLines.Count; i++)
        {
            Debug.Log("[L2EffectGenerator] " + result.LogLines[i]);
        }

        if (!result.Success)
        {
            Debug.LogError("[L2EffectGenerator] " + result.ErrorMessage);
        }
    }

    private void OnEnable()
    {
        _effectName = EditorPrefs.GetString(PrefEffectName, string.Empty);
        _effectRootFolder = LoadAssetByGuid<DefaultAsset>(PrefEffectRootGuid);
        _skillVisualId = EditorPrefs.GetInt(PrefSkillId, 0);
        _bindToGlobalEffect = EditorPrefs.GetBool(PrefBindToGlobalEffect, true);
        _lastFolderPath = GetFolderPath(_effectRootFolder);
    }

    private void OnDisable()
    {
        EditorPrefs.SetString(PrefEffectName, _effectName ?? string.Empty);
        SaveAssetGuid(PrefEffectRootGuid, _effectRootFolder);
        EditorPrefs.SetInt(PrefSkillId, _skillVisualId);
        EditorPrefs.SetBool(PrefBindToGlobalEffect, _bindToGlobalEffect);
    }

    private void OnGUI()
    {
        _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

        EditorGUILayout.LabelField("L2 Effect Generator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Select the effect folder. The generator finds .uc files, builds child prefabs with " +
            "L2/Effects/SpriteEmitter, MeshEmitter, and BeamEmitter (Decompile_Common HLSL), then wires CompositeEffectV2 " +
            "from skill-effects.tsv (one composite part per unique TSV row). Emitters use ParticleGroupV2 " +
            "(stream + DrawBatch). Skill Visual ID 0 auto-detects only " +
            "when exactly one skill matches all UC classes. Wind Strike is 1177. Heal is 1011. " +
            "_ca casts immediately, _ave or BeamEmitter waits for ShootEvent on the target, _ta is hit. " +
            "Skill ID is the server skill (1147 Vampiric Touch). Launch rows use skill_visual_effect " +
            "from skillgrp (1147 → 1090).",
            MessageType.Info);
        EditorGUILayout.Space(8f);

        DrawFolderField(
            "Effect Folder",
            ref _effectRootFolder,
            "Folder that contains .uc files (root or one subfolder level).");

        string folderPath = GetFolderPath(_effectRootFolder);
        if (!string.Equals(folderPath, _lastFolderPath, System.StringComparison.OrdinalIgnoreCase))
        {
            _lastFolderPath = folderPath;
            if (!string.IsNullOrEmpty(folderPath))
            {
                _effectName = System.IO.Path.GetFileName(folderPath.TrimEnd('/'));
            }
        }

        _effectName = EditorGUILayout.TextField("Effect Name", _effectName);
        _skillVisualId = EditorGUILayout.IntField(
            new GUIContent(
                "Skill ID",
                "Server skill id for GlobalEffect bind (1147 = Vampiric Touch). " +
                "0 = auto-detect launch-table visual id. Changing the folder only updates Effect Name, not this field."),
            _skillVisualId);
        _bindToGlobalEffect = EditorGUILayout.Toggle(
            new GUIContent(
                "Bind to GlobalEffect",
                "Write the generated composite onto GlobalEffect.asset. Bind warnings do not fail generate."),
            _bindToGlobalEffect);

        EditorGUILayout.Space(8f);
        DrawTableStatus();
        DrawResolvedPaths();
        DrawPlannedFoldersPreview();

        EditorGUILayout.Space(16f);
        using (new EditorGUI.DisabledScope(!CanGenerate()))
        {
            if (GUILayout.Button("Generate Effect Assets", GUILayout.Height(32f)))
            {
                GenerateEffect();
            }
        }

        if (!CanGenerate())
        {
            EditorGUILayout.HelpBox(GetGenerateBlockReason(), MessageType.None);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawTableStatus()
    {
        if (L2EffectSkillLaunchTable.TryLoad(out string tableError))
        {
            EditorGUILayout.LabelField("Launch table", L2EffectSkillLaunchTable.ResolveTablePath());
            return;
        }

        EditorGUILayout.HelpBox(
            tableError + " Composite parts will fall back to suffix defaults (_ca cast, _ave shoot, _fl shoot, _ta hit).",
            MessageType.Warning);
    }

    private void DrawResolvedPaths()
    {
        EditorGUILayout.LabelField("Resolved Paths", EditorStyles.boldLabel);
        EditorGUILayout.SelectableLabel(GetFolderPath(_effectRootFolder), EditorStyles.textField, GUILayout.Height(18f));
        EditorGUILayout.LabelField(
            "Composite",
            string.IsNullOrWhiteSpace(_effectName)
                ? "(effect name)"
                : L2EffectGeneratorCompositeBuilder.GetCompositeAssetPath(
                    GetFolderPath(_effectRootFolder),
                    _effectName));
    }

    private void DrawPlannedFoldersPreview()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Planned Parts", EditorStyles.boldLabel);

        if (!L2EffectGeneratorFolderBuilder.TryPlanFromFolder(
                GetFolderPath(_effectRootFolder),
                _effectName,
                _skillVisualId,
                out L2EffectGeneratorFolderBuilder.BuildResult preview))
        {
            if (_effectRootFolder != null || !string.IsNullOrWhiteSpace(_effectName))
            {
                EditorGUILayout.HelpBox(preview.ErrorMessage, MessageType.Warning);
            }
            else
            {
                EditorGUILayout.LabelField("(select an effect folder to preview)");
            }

            return;
        }

        EditorGUILayout.LabelField("Bind skill id", preview.SkillVisualId.ToString());
        int launchTableId = L2EffectSkillLaunchTable.ResolveLaunchTableId(preview.SkillVisualId);
        if (launchTableId != preview.SkillVisualId && launchTableId > 0)
        {
            EditorGUILayout.LabelField(
                "Launch table id",
                launchTableId + "  (skill_visual_effect for " + preview.SkillVisualId + ")");
        }

        if (preview.SkillVisualId <= 0)
        {
            EditorGUILayout.HelpBox(
                "No unique skill visual id. Composite parts will use suffix defaults unless you enter an id.",
                MessageType.Warning);
        }

        bool hasProjectileCompanion = false;
        for (int i = 0; i < preview.Planned.Count; i++)
        {
            if (preview.Planned[i].IsProjectile && !preview.Planned[i].IsHomeFlight)
            {
                hasProjectileCompanion = true;
                break;
            }
        }

        if (L2EffectGeneratorAssetOverrides.ShouldPrependSharedBodyToMindCa(preview.Planned))
        {
            DrawSharedBodyToMindCaPreview(preview.SkillVisualId, hasProjectileCompanion);
        }

        for (int i = 0; i < preview.Planned.Count; i++)
        {
            L2EffectGeneratorFolderBuilder.PlannedFolder planned = preview.Planned[i];
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(planned.Label + "  " + planned.FolderName, EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(planned.AssetPath, EditorStyles.textField, GUILayout.Height(18f));
            EditorGUILayout.SelectableLabel(
                L2EffectGeneratorPrefabBuilder.GetPrefabAssetPath(planned),
                EditorStyles.textField,
                GUILayout.Height(18f));
            EditorGUILayout.LabelField("UC", planned.SourceUcPath);
            if (L2EffectGeneratorAssetOverrides.IsM_u003_bHomeFlight(planned))
            {
                EditorGUILayout.HelpBox(
                    "m_u003_b live lock (class name, not UC): " +
                    "speed=" + L2EffectGeneratorAssetOverrides.M_u003_bLockedSpeed.ToString("0.###") +
                    " accel=" + L2EffectGeneratorAssetOverrides.M_u003_bLockedAcceleration.ToString("0.##") +
                    " max=" + L2EffectGeneratorAssetOverrides.M_u003_bLockedMaxSpeed.ToString("0.##") +
                    " side=" + L2EffectGeneratorAssetOverrides.M_u003_bLockedPathSideOffset.ToString("0.##") +
                    " height=" + L2EffectGeneratorAssetOverrides.M_u003_bLockedPathHeightOffset.ToString("0.##") +
                    " trail=" + L2EffectGeneratorAssetOverrides.M_u003_bLockedTrailHistorySeconds.ToString("0.###") +
                    "s spark=" + L2EffectGeneratorAssetOverrides.M_u003_bLockedTrailSparkSizeMeters.ToString("0.###") +
                    "m dual=1",
                    MessageType.Info);
            }
            EditorGUILayout.LabelField(
                "Class",
                planned.ClassName +
                (string.IsNullOrEmpty(planned.ExtendsClass) ? string.Empty : " extends " + planned.ExtendsClass) +
                (planned.IsHomeFlight ? "  [home→caster]" : string.Empty) +
                (planned.IsTargetTrailer ? "  [trailer→target]" : string.Empty) +
                (planned.IsProjectile && !planned.IsHomeFlight ? "  [projectile]" : string.Empty) +
                (planned.HasBeamEmitter ? "  [beam→shoot/target]" : string.Empty));

            List<L2EffectSkillLaunchTable.LaunchRow> rows =
                L2EffectSkillLaunchTable.RowsForComposite(preview.SkillVisualId, planned.ClassName, planned.Suffix);
            if (rows.Count == 0)
            {
                CompositePart mapped = L2EffectSkillLaunchTable.CreateV2Part(
                    planned, null, hasProjectileCompanion);
                EditorGUILayout.LabelField(
                    "Launch",
                    planned.IsHomeFlight || planned.IsTargetTrailer
                        ? "table miss → UC defaults (shoot/target)"
                        : "table miss → suffix defaults");
                EditorGUILayout.LabelField("Composite", mapped.Describe());
            }
            else
            {
                for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
                {
                    L2EffectSkillLaunchTable.LaunchRow row = rows[rowIndex];
                    CompositePart mapped = L2EffectSkillLaunchTable.CreateV2Part(
                        planned, row, hasProjectileCompanion);
                    string rowLabel = rows.Count == 1 ? "Launch" : "Launch " + (rowIndex + 1);
                    EditorGUILayout.LabelField(
                        rowLabel,
                        row.Phase +
                        " attach=" + (row.HasAttachOn ? row.AttachOn.ToString() : "-") +
                        (row.HasSpawnDelay ? " delay=" + row.SpawnDelay.ToString("0.###") : string.Empty) +
                        (row.HasScale ? " scale=" + row.Scale.ToString("0.###") : string.Empty) +
                        (string.IsNullOrEmpty(row.Bone) ? string.Empty : " bone=" + row.Bone));
                    EditorGUILayout.LabelField(
                        rows.Count == 1 ? "Composite" : "Composite " + (rowIndex + 1),
                        mapped.Describe() +
                        (mapped.spawnDelaySeconds > 0f
                            ? " spawnDelay=" + mapped.spawnDelaySeconds.ToString("0.###")
                            : string.Empty));
                    string warning = L2EffectSkillLaunchTable.DescribeLaunchWarning(row);
                    if (!string.IsNullOrEmpty(warning))
                    {
                        EditorGUILayout.HelpBox(warning, MessageType.Warning);
                    }
                }
            }

            DrawPlannedEmittersPreview(planned);
            EditorGUILayout.EndVertical();
        }
    }

    private static void DrawSharedBodyToMindCaPreview(int skillVisualId, bool hasProjectileCompanion)
    {
        L2EffectGeneratorFolderBuilder.PlannedFolder planned =
            L2EffectGeneratorAssetOverrides.CreateSharedBodyToMindCaPlanned();
        L2EffectSkillLaunchTable.LaunchRow row =
            L2EffectGeneratorAssetOverrides.ResolveSharedBodyToMindCaRow(skillVisualId);
        CompositePart mapped = L2EffectSkillLaunchTable.CreateV2Part(
            planned, row, hasProjectileCompanion);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("CA  " + planned.ClassName, EditorStyles.boldLabel);
        EditorGUILayout.SelectableLabel(
            L2EffectGeneratorAssetOverrides.SharedBodyToMindCaPrefabPath,
            EditorStyles.textField,
            GUILayout.Height(18f));
        EditorGUILayout.HelpBox(
            "Shared from curse_poison. Detected m_u003_b + m_u003_c; TSV CA is m_u003_a (not in this folder).",
            MessageType.Info);
        if (row != null)
        {
            EditorGUILayout.LabelField(
                "Launch",
                row.Phase +
                " attach=" + (row.HasAttachOn ? row.AttachOn.ToString() : "-") +
                (row.HasScale ? " scale=" + row.Scale.ToString("0.###") : string.Empty));
        }

        EditorGUILayout.LabelField("Composite", mapped.Describe());
        EditorGUILayout.EndVertical();
    }

    private static void DrawPlannedEmittersPreview(L2EffectGeneratorFolderBuilder.PlannedFolder planned)
    {
        if (planned == null || string.IsNullOrWhiteSpace(planned.SourceUcPath))
        {
            return;
        }

        if (!L2EffectUcEmitterParser.TryParseFile(
                planned.SourceUcPath,
                out List<UcEmitterDefinition> emitters,
                out string parseError))
        {
            EditorGUILayout.HelpBox(parseError, MessageType.None);
            return;
        }

        List<UcEmitterDefinition> activeEmitters = new List<UcEmitterDefinition>();
        for (int i = 0; i < emitters.Count; i++)
        {
            UcEmitterDefinition emitter = emitters[i];
            if (emitter == null ||
                L2EffectGeneratorAssetOverrides.ShouldSkipEmitter(planned.ClassName, emitter.EmitterName))
            {
                continue;
            }

            activeEmitters.Add(emitter);
        }

        bool isHomeOrb = planned.IsHomeFlight ||
                         L2EffectGeneratorAssetOverrides.IsM_u003_bHomeFlight(planned);
        UcEmitterDefinition trail = null;
        UcEmitterDefinition core = null;
        if (isHomeOrb)
        {
            L2EffectGeneratorHomeOrbLayout.TryResolve(activeEmitters, out trail, out core);
        }

        if (trail != null && core != null)
        {
            EditorGUILayout.HelpBox(
                "Home orbs: trail=" + trail.EmitterName +
                " (" + (string.IsNullOrEmpty(trail.CoordinateSystem) ? "Independent" : trail.CoordinateSystem) +
                " life=" + L2EffectGeneratorHomeOrbLayout.ResolveLifetime(trail).ToString("0.###") +
                "s) core=" + core.EmitterName +
                " (life=" + L2EffectGeneratorHomeOrbLayout.ResolveLifetime(core).ToString("0.###") +
                "s) → HomeProjectileTrailVelocityProvider",
                MessageType.Info);
        }

        EditorGUILayout.LabelField("Emitters", EditorStyles.miniBoldLabel);
        for (int i = 0; i < emitters.Count; i++)
        {
            UcEmitterDefinition emitter = emitters[i];
            if (L2EffectGeneratorAssetOverrides.ShouldSkipEmitter(
                    planned.ClassName, emitter.EmitterName))
            {
                EditorGUILayout.LabelField(
                    "  " + emitter.EmitterName,
                    "skipped");
                continue;
            }

            string role = L2EffectGeneratorHomeOrbLayout.DescribeRole(emitter, trail, core);
            string coord = string.IsNullOrEmpty(emitter.CoordinateSystem)
                ? string.Empty
                : " " + emitter.CoordinateSystem;
            EditorGUILayout.LabelField(
                "  " + emitter.EmitterName,
                (string.IsNullOrEmpty(role) ? string.Empty : role + ", ") +
                emitter.ClassName + coord +
                DescribeEssencePreview(emitter) +
                ", ParticleGroupV2, slots=" + System.Math.Max(1, emitter.MaxParticles) +
                ", life=" + L2EffectGeneratorHomeOrbLayout.ResolveLifetime(emitter).ToString("0.###") +
                "s, slotName=" + (string.IsNullOrWhiteSpace(emitter.ParticleSlotName)
                    ? emitter.EmitterName
                    : emitter.ParticleSlotName));
        }
    }

    private bool CanGenerate()
    {
        return L2EffectGeneratorFolderBuilder.TryPlanFromFolder(
            GetFolderPath(_effectRootFolder),
            _effectName,
            _skillVisualId,
            out _);
    }

    private string GetGenerateBlockReason()
    {
        if (_effectRootFolder == null && string.IsNullOrWhiteSpace(_effectName))
        {
            return "Select a project folder that contains at least one .uc file.";
        }

        L2EffectGeneratorFolderBuilder.TryPlanFromFolder(
            GetFolderPath(_effectRootFolder),
            _effectName,
            _skillVisualId,
            out L2EffectGeneratorFolderBuilder.BuildResult preview);
        return string.IsNullOrEmpty(preview.ErrorMessage)
            ? "Select a project folder that contains at least one .uc file."
            : preview.ErrorMessage;
    }

    private void GenerateEffect()
    {
        L2EffectGeneratorFolderBuilder.BuildResult result = L2EffectGeneratorFolderBuilder.CreateFromFolder(
            GetFolderPath(_effectRootFolder),
            _effectName,
            _skillVisualId,
            _bindToGlobalEffect);

        for (int i = 0; i < result.LogLines.Count; i++)
        {
            string line = result.LogLines[i];
            if (line.IndexOf("ERROR", System.StringComparison.Ordinal) >= 0)
            {
                Debug.LogError("[L2EffectGenerator] " + line);
            }
            else
            {
                Debug.Log("[L2EffectGenerator] " + line);
            }
        }

        string dialogBody = result.LogLines.Count > 0
            ? string.Join("\n", result.LogLines)
            : result.ErrorMessage;

        EditorUtility.DisplayDialog("L2 Effect Generator", dialogBody, "OK");
    }

    private static void DrawFolderField(string label, ref DefaultAsset folder, string tooltip)
    {
        EditorGUILayout.BeginHorizontal();
        folder = (DefaultAsset)EditorGUILayout.ObjectField(
            new GUIContent(label, tooltip),
            folder,
            typeof(DefaultAsset),
            false);

        if (GUILayout.Button("Browse", GUILayout.Width(70f)))
        {
            string selected = EditorUtility.OpenFolderPanel(label, "Assets", string.Empty);
            if (!string.IsNullOrEmpty(selected))
            {
                folder = LoadProjectFolder(selected);
            }
        }

        EditorGUILayout.EndHorizontal();

        if (folder != null && !AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(folder)))
        {
            EditorGUILayout.HelpBox("Selected object is not a project folder.", MessageType.Warning);
        }
    }

    private static string GetAssetPath(UnityEngine.Object asset)
    {
        return asset == null ? string.Empty : AssetDatabase.GetAssetPath(asset);
    }

    private static string GetFolderPath(DefaultAsset folder)
    {
        return folder == null ? string.Empty : AssetDatabase.GetAssetPath(folder);
    }

    private static DefaultAsset LoadProjectFolder(string absolutePath)
    {
        string projectRelative = ToProjectRelativePath(absolutePath);
        if (string.IsNullOrEmpty(projectRelative) || !AssetDatabase.IsValidFolder(projectRelative))
        {
            return null;
        }

        return AssetDatabase.LoadAssetAtPath<DefaultAsset>(projectRelative);
    }

    private static string ToProjectRelativePath(string absolutePath)
    {
        absolutePath = absolutePath.Replace('\\', '/');
        string dataPath = Application.dataPath.Replace('\\', '/');
        if (!absolutePath.StartsWith(dataPath, System.StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogWarning("[L2EffectGenerator] Path is outside the Unity project: " + absolutePath);
            return null;
        }

        return "Assets" + absolutePath.Substring(dataPath.Length);
    }

    private static T LoadAssetByGuid<T>(string prefKey) where T : UnityEngine.Object
    {
        string guid = EditorPrefs.GetString(prefKey, string.Empty);
        if (string.IsNullOrEmpty(guid))
        {
            return null;
        }

        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static void SaveAssetGuid(string prefKey, UnityEngine.Object asset)
    {
        string path = GetAssetPath(asset);
        string guid = string.IsNullOrEmpty(path) ? string.Empty : AssetDatabase.AssetPathToGUID(path);
        EditorPrefs.SetString(prefKey, guid ?? string.Empty);
    }

    private static string DescribeEssencePreview(UcEmitterDefinition emitter)
    {
        if (emitter == null)
        {
            return string.Empty;
        }

        var flags = new List<string>();
        if (emitter.IsPolarShape)
        {
            flags.Add("polar");
        }
        else if (emitter.IsSphereShape)
        {
            flags.Add("sphere");
        }

        if (emitter.UseRevolution)
        {
            flags.Add("rev");
        }

        if (!string.IsNullOrEmpty(emitter.UseDirectionAs) &&
            !string.Equals(emitter.UseDirectionAs, "PTDU_None", StringComparison.OrdinalIgnoreCase))
        {
            flags.Add(emitter.UseDirectionAs);
        }

        if (string.Equals(emitter.ClassName, "VertMeshEmitter", StringComparison.OrdinalIgnoreCase))
        {
            flags.Add("VertMesh");
        }

        int coordinateSystem = emitter.ResolveNativeCoordinateSystem();
        if (coordinateSystem != L2ParticleCoordinateSystemUtil.NativeRelative)
        {
            flags.Add("CS=" + coordinateSystem);
        }

        if (emitter.IndependentSprayAccel)
        {
            flags.Add("IndependentSprayAccel");
        }

        if (emitter.AddLocationFromOtherEmitter >= 0)
        {
            flags.Add("AddLocation=" + emitter.AddLocationFromOtherEmitter);
        }

        return flags.Count == 0 ? string.Empty : ", " + string.Join("+", flags);
    }
}
#endif
