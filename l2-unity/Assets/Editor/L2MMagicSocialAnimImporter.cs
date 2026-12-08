#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Human mystic (MMagic) social / extra clips from the original client, same pipeline as L2MElfAnimImporter:
/// Magic.ukx MMagic_anim.psa + MMagic_M000_b.psk -> (umodel, psk_psa_to_fbx.py under Blender 3.6) -> Assets/L2ImportTmp/MMagic_anim.fbx
/// Only sequences that MMagic/Clips does not have yet are written (Social_*, etc.); existing clips are untouched.
/// Runs once automatically when the tmp FBX is present (editor reload), or via the menu.
/// </summary>
[InitializeOnLoad]
public static class L2MMagicSocialAnimImporter
{
    const string Src = "Assets/L2ImportTmp/MMagic_anim.fbx";
    const string Root = "Assets/Resources/Data/Animations/";
    const string ClipDir = Root + "Magic/MMagic/Clips/";
    const string RefFbx = Root + "Magic/MMagic/Models/anim/MMagic_anim.fbx";

    static L2MMagicSocialAnimImporter()
    {
        EditorApplication.delayCall += () =>
        {
            if (File.Exists(Src)) Debug.Log("[MMagicSocial] " + Run());
        };
    }

    [MenuItem("Shnok/Characters/Import MMagic social animations (Magic.ukx)")]
    public static void Menu() { Debug.Log("[MMagicSocial] " + Run()); }

    const string RootBone = "MMagic_M000_b.ao";

    /// <summary>Committed MMagic locomotion clip already on the meter contract (rig reference).</summary>
    static AnimationClip CommittedRigReference()
    {
        AnimationClip fallback = null;
        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipDir.TrimEnd('/') }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string seq = Seq(Path.GetFileNameWithoutExtension(p), "MMagic_M000_b.ao_", "_MMagic");
            if (seq.StartsWith("Social_", StringComparison.OrdinalIgnoreCase)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
            if (clip == null) continue;
            if (seq.StartsWith("wait_", StringComparison.OrdinalIgnoreCase))
                return clip;
            if (fallback == null) fallback = clip;
        }
        return fallback;
    }

    static string Seq(string clipName, string prefix, string suffix)
    {
        string n = clipName;
        int i = n.LastIndexOf('|'); if (i >= 0) n = n.Substring(i + 1);
        if (n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) n = n.Substring(prefix.Length);
        if (n.StartsWith("ao_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(3);
        if (n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - suffix.Length);
        return n.ToLowerInvariant();
    }

    public static string Run()
    {
        if (!File.Exists(Src)) return "missing " + Src;
        var refImp = (ModelImporter)UnityEditor.AssetImporter.GetAtPath(RefFbx);
        var imp = (ModelImporter)UnityEditor.AssetImporter.GetAtPath(Src);
        if (imp == null) { AssetDatabase.ImportAsset(Src); imp = (ModelImporter)UnityEditor.AssetImporter.GetAtPath(Src); }
        if (imp == null) return "importer null for " + Src;
        imp.globalScale = refImp.globalScale; imp.useFileScale = refImp.useFileScale; imp.useFileUnits = refImp.useFileUnits;
        imp.bakeAxisConversion = refImp.bakeAxisConversion;
        imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        imp.importAnimation = true; imp.resampleCurves = true; imp.animationCompression = refImp.animationCompression;
        imp.SaveAndReimport();

        var refGo = AssetDatabase.LoadAssetAtPath<GameObject>(RefFbx);
        var map = new Dictionary<string, string>();
        foreach (var t in refGo.GetComponentsInChildren<Transform>(true))
            map[t.name.ToLowerInvariant()] = AnimationUtility.CalculateTransformPath(t, refGo.transform);

        AnimationClip reference = CommittedRigReference();

        var have = new HashSet<string>();
        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipDir.TrimEnd('/') }))
            have.Add(Seq(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)), "MMagic_M000_b.ao_", "_MMagic"));

        var added = new List<string>(); int unmapped = 0;
        foreach (var src in AssetDatabase.LoadAllAssetsAtPath(Src).OfType<AnimationClip>())
        {
            if (src.name.StartsWith("__preview__")) continue;
            string seq = Seq(src.name, "MMagic_M000_b.ao|", "_MMagic");
            if (have.Contains(seq)) continue;
            string raw = src.name.Substring(src.name.LastIndexOf('|') + 1);
            if (raw.StartsWith("ao_")) raw = raw.Substring(3);
            var dst = new AnimationClip { frameRate = src.frameRate };
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                string leaf = b.path.Length == 0 ? "MMagic_M000_b.ao" : b.path.Substring(b.path.LastIndexOf('/') + 1);
                if (!map.TryGetValue(leaf.ToLowerInvariant(), out var np)) { unmapped++; continue; }
                var nb = b; nb.path = np;
                AnimationUtility.SetEditorCurve(dst, nb, AnimationUtility.GetEditorCurve(src, b));
            }
            L2AnimClipPipeline.StripRedundantEulerCurves(dst);
            // Shared rig contract (issue #2065): bone-length ratio vs the committed rig, positions x factor,
            // skeleton-root (.ao) x100 scale carrier -> 1; reject a clip that still misses the rig.
            if (reference == null)
            {
                Debug.LogError("[MMagicSocialImport] no committed rig reference clip in " + ClipDir + "; refusing to write " + seq);
                UnityEngine.Object.DestroyImmediate(dst);
                continue;
            }
            L2AnimClipPipeline.NormalizeToReferenceRig(dst, reference, RootBone);
            var problems = L2AnimClipPipeline.RigContractProblems(dst, reference, RootBone);
            if (problems.Count > 0)
            {
                Debug.LogError("[MMagicSocialImport] " + seq + " rejected by rig contract: " + string.Join("; ", problems));
                UnityEngine.Object.DestroyImmediate(dst);
                continue;
            }
            bool loop = seq.Contains("wait") || seq.StartsWith("swim");
            var st = AnimationUtility.GetAnimationClipSettings(dst);
            st.loopTime = loop; st.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(dst, st);
            string path = ClipDir + "MMagic_M000_b.ao_" + raw + ".anim";
            dst.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(dst, path);
            added.Add(raw);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.DeleteAsset("Assets/L2ImportTmp");
        string result = "added " + added.Count + " (unmapped bindings " + unmapped + "): " + string.Join(",", added);
        File.WriteAllText("Logs/MMagicSocialImport.txt", result);
        return result;
    }
}
#endif
