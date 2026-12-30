#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Shared character animation clip post-steps for PSA / FBX → standalone .anim export.
/// Importers and batch hygiene call this — no per-race one-offs.
/// </summary>
public static partial class L2AnimClipPipeline
{
    /// <summary>Bump when redundant-Euler strip/detect policy changes (EditMode fixtures reference this).</summary>
    public const int RedundantEulerPolicyEpoch = 4;

    /// <summary>
    /// PSA/FBX conversion often emits both quaternion and Euler rotation curves on the same bone.
    /// Unity evaluates both, which shows up as idle foot slide / sway while the root stays put.
    /// Prefer quaternion curves (Unreal export path).
    /// </summary>
    public static int StripRedundantEulerCurves(AnimationClip clip)
    {
        if (clip == null)
            return 0;

        int totalRemoved = 0;
        for (int pass = 0; pass < 4; pass++)
        {
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            HashSet<string> quatPaths = CollectQuaternionBonePaths(clip, bindings);
            if (quatPaths.Count == 0)
                break;

            int removed = 0;
            for (int i = 0; i < bindings.Length; i++)
            {
                EditorCurveBinding b = bindings[i];
                if (!IsRedundantEulerProperty(b.propertyName))
                    continue;
                if (!quatPaths.Contains(b.path))
                    continue;
                AnimationUtility.SetEditorCurve(clip, b, null);
                removed++;
            }

            removed += StripSerializedEulerEditorCurves(clip, quatPaths);
            removed += StripSerializedEditorFloatEulerCurves(clip, quatPaths);
            removed += StripSerializedRuntimeEulerCurves(clip, quatPaths);
            totalRemoved += removed;
            if (removed == 0)
                break;
        }

        return totalRemoved;
    }

    static int StripSerializedEditorFloatEulerCurves(AnimationClip clip, HashSet<string> quatPaths)
    {
        SerializedObject so = new SerializedObject(clip);
        so.Update();
        SerializedProperty editorCurves = so.FindProperty("m_EditorCurves");
        if (editorCurves == null || !editorCurves.isArray || editorCurves.arraySize == 0)
            return 0;

        int removed = 0;
        for (int i = editorCurves.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty entry = editorCurves.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            SerializedProperty attribute = entry.FindPropertyRelative("attribute");
            if (path == null || attribute == null)
                continue;
            if (path.propertyType != SerializedPropertyType.String
                || attribute.propertyType != SerializedPropertyType.String)
                continue;

            string bone = path.stringValue;
            if (string.IsNullOrEmpty(bone) || !quatPaths.Contains(bone))
                continue;
            if (!IsRedundantEulerProperty(attribute.stringValue))
                continue;

            editorCurves.DeleteArrayElementAtIndex(i);
            removed++;
        }

        if (removed > 0)
            so.ApplyModifiedPropertiesWithoutUndo();
        return removed;
    }

    static bool SerializedFloatCurveBlockHasKeys(SerializedProperty curveBlock)
    {
        if (curveBlock == null)
            return false;
        SerializedProperty keys = curveBlock.FindPropertyRelative("m_Curve");
        return keys != null && keys.isArray && keys.arraySize > 0;
    }

    static bool SerializedFloatCurveEntryHasKeys(SerializedProperty entry) =>
        SerializedFloatCurveBlockHasKeys(entry?.FindPropertyRelative("curve"));

    static bool SerializedVectorEulerCurveEntryHasKeys(SerializedProperty entry) =>
        SerializedFloatCurveBlockHasKeys(entry?.FindPropertyRelative("curve"));

    static HashSet<string> CollectQuaternionBonePaths(AnimationClip clip, EditorCurveBinding[] bindings)
    {
        var quatPaths = new HashSet<string>();
        for (int i = 0; i < bindings.Length; i++)
        {
            EditorCurveBinding b = bindings[i];
            if (b.propertyName.StartsWith("m_LocalRotation.", System.StringComparison.Ordinal))
                quatPaths.Add(b.path);
        }

        // FBX → standalone .anim via CopySerialized often keeps quats on m_RotationCurves while
        // duplicate Euler lives in editor float curves (before save flattens quats to m_LocalRotation.*).
        SerializedObject so = new SerializedObject(clip);
        so.Update();
        CollectRotationCurvePaths(so.FindProperty("m_RotationCurves"), quatPaths);
        return quatPaths;
    }

    static void CollectRotationCurvePaths(SerializedProperty array, HashSet<string> paths)
    {
        if (array == null || !array.isArray)
            return;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            if (path == null || path.propertyType != SerializedPropertyType.String)
                continue;
            string bone = path.stringValue;
            if (!string.IsNullOrEmpty(bone))
                paths.Add(bone);
        }
    }

    static bool IsRedundantEulerProperty(string propertyName) =>
        propertyName.StartsWith("localEulerAngles.", StringComparison.Ordinal)
        || propertyName.StartsWith("localEulerAnglesRaw.", StringComparison.Ordinal)
        || propertyName.StartsWith("localEulerAnglesBaked.", StringComparison.Ordinal)
        || propertyName.StartsWith("m_LocalEulerAngles.", StringComparison.Ordinal);

    static int StripSerializedEulerEditorCurves(AnimationClip clip, HashSet<string> quatPaths)
    {
        SerializedObject so = new SerializedObject(clip);
        so.Update();
        SerializedProperty eulerCurves = so.FindProperty("m_EulerEditorCurves");
        if (eulerCurves == null || !eulerCurves.isArray || eulerCurves.arraySize == 0)
            return 0;

        int removed = 0;
        for (int i = eulerCurves.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty entry = eulerCurves.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            SerializedProperty attribute = entry.FindPropertyRelative("attribute");
            if (path == null || attribute == null)
                continue;
            if (path.propertyType != SerializedPropertyType.String
                || attribute.propertyType != SerializedPropertyType.String)
                continue;

            string bone = path.stringValue;
            if (string.IsNullOrEmpty(bone) || !quatPaths.Contains(bone))
                continue;
            if (!IsRedundantEulerProperty(attribute.stringValue))
                continue;

            eulerCurves.DeleteArrayElementAtIndex(i);
            removed++;
        }

        if (removed > 0)
            so.ApplyModifiedPropertiesWithoutUndo();
        return removed;
    }

    static bool HasRedundantSerializedEulerEditorCurves(AnimationClip clip, HashSet<string> quatPaths)
    {
        SerializedObject so = new SerializedObject(clip);
        so.Update();
        SerializedProperty eulerCurves = so.FindProperty("m_EulerEditorCurves");
        if (eulerCurves == null || !eulerCurves.isArray)
            return false;

        for (int i = 0; i < eulerCurves.arraySize; i++)
        {
            SerializedProperty entry = eulerCurves.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            SerializedProperty attribute = entry.FindPropertyRelative("attribute");
            if (path == null || attribute == null)
                continue;
            if (path.propertyType != SerializedPropertyType.String
                || attribute.propertyType != SerializedPropertyType.String)
                continue;

            string bone = path.stringValue;
            if (string.IsNullOrEmpty(bone) || !quatPaths.Contains(bone))
                continue;
            if (!IsRedundantEulerProperty(attribute.stringValue))
                continue;
            if (SerializedFloatCurveEntryHasKeys(entry))
                return true;
        }

        return false;
    }

    static int StripSerializedRuntimeEulerCurves(AnimationClip clip, HashSet<string> quatPaths)
    {
        SerializedObject so = new SerializedObject(clip);
        so.Update();
        SerializedProperty eulerCurves = so.FindProperty("m_EulerCurves");
        if (eulerCurves == null || !eulerCurves.isArray || eulerCurves.arraySize == 0)
            return 0;

        int removed = 0;
        for (int i = eulerCurves.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty entry = eulerCurves.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            if (path == null || path.propertyType != SerializedPropertyType.String)
                continue;

            string bone = path.stringValue;
            if (string.IsNullOrEmpty(bone) || !quatPaths.Contains(bone))
                continue;

            eulerCurves.DeleteArrayElementAtIndex(i);
            removed++;
        }

        if (removed > 0)
            so.ApplyModifiedPropertiesWithoutUndo();
        return removed;
    }

    static bool HasRedundantSerializedRuntimeEulerCurves(AnimationClip clip, HashSet<string> quatPaths)
    {
        SerializedObject so = new SerializedObject(clip);
        so.Update();
        SerializedProperty eulerCurves = so.FindProperty("m_EulerCurves");
        if (eulerCurves == null || !eulerCurves.isArray)
            return false;

        for (int i = 0; i < eulerCurves.arraySize; i++)
        {
            SerializedProperty entry = eulerCurves.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            if (path == null || path.propertyType != SerializedPropertyType.String)
                continue;
            string bone = path.stringValue;
            if (string.IsNullOrEmpty(bone) || !quatPaths.Contains(bone))
                continue;
            if (SerializedVectorEulerCurveEntryHasKeys(entry))
                return true;
        }

        return false;
    }

    static bool HasRedundantSerializedEditorFloatEulerCurves(AnimationClip clip, HashSet<string> quatPaths)
    {
        SerializedObject so = new SerializedObject(clip);
        so.Update();
        SerializedProperty editorCurves = so.FindProperty("m_EditorCurves");
        if (editorCurves == null || !editorCurves.isArray)
            return false;

        for (int i = 0; i < editorCurves.arraySize; i++)
        {
            SerializedProperty entry = editorCurves.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            SerializedProperty attribute = entry.FindPropertyRelative("attribute");
            if (path == null || attribute == null)
                continue;
            if (path.propertyType != SerializedPropertyType.String
                || attribute.propertyType != SerializedPropertyType.String)
                continue;

            string bone = path.stringValue;
            if (string.IsNullOrEmpty(bone) || !quatPaths.Contains(bone))
                continue;
            if (!IsRedundantEulerProperty(attribute.stringValue))
                continue;
            if (SerializedFloatCurveEntryHasKeys(entry))
                return true;
        }

        return false;
    }

    static bool EulerEditorBindingHasKeyframeData(AnimationClip clip, EditorCurveBinding binding)
    {
        AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
        return curve != null && curve.length > 0;
    }

    /// <summary>
    /// Same contract as <c>scripts/check-anim-rotation-hygiene.py</c> on committed .anim YAML.
    /// Unity may materialize ephemeral euler editor curves when an on-disk clip is loaded; playback uses runtime arrays.
    /// </summary>
    public static bool HasRedundantEulerFloatCurvesInAnimYaml(string animYaml)
    {
        if (string.IsNullOrEmpty(animYaml))
            return false;

        var quatPaths = new HashSet<string>(StringComparer.Ordinal);
        var eulerPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (string block in animYaml.Split(new[] { "  - serializedVersion: 2\n" }, StringSplitOptions.None))
        {
            if (!block.Contains("serializedVersion: 2", StringComparison.Ordinal))
                continue;
            string attr = TryMatchLine(block, "attribute: ");
            string path = TryMatchLine(block, "path: ");
            if (string.IsNullOrEmpty(attr) || string.IsNullOrEmpty(path))
                continue;
            if (attr.StartsWith("m_LocalRotation.", StringComparison.Ordinal))
                quatPaths.Add(path);
            else if (IsRedundantEulerProperty(attr))
                eulerPaths.Add(path);
        }

        foreach (string path in eulerPaths)
        {
            if (quatPaths.Contains(path))
                return true;
        }

        return false;
    }

    static string TryMatchLine(string block, string prefix)
    {
        int start = 0;
        while (start < block.Length)
        {
            int lineEnd = block.IndexOf('\n', start);
            if (lineEnd < 0)
                lineEnd = block.Length;
            string line = block.Substring(start, lineEnd - start).Trim();
            if (line.StartsWith(prefix, StringComparison.Ordinal))
                return line.Substring(prefix.Length).Trim();
            start = lineEnd + 1;
        }

        return null;
    }

    /// <summary>
    /// Interlude wait/walk/run loop; SpWait/social/atk are one-shots.
    /// Do not match SpWait via substring "wait".
    /// </summary>
    public static bool ShouldLoopNpcLocomotion(string clipName) =>
        ShouldLoopCreatureLocomotion(clipName);

    /// <summary>Shared classifier: death-wait corpse loop (must be checked BEFORE <see cref="IsDeathSequence"/>).</summary>
    public static bool IsDeathWaitSequence(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return false;
        string sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clipName);
        return !string.IsNullOrEmpty(sequence) && sequence.ToLowerInvariant().Contains("deathwait");
    }

    /// <summary>Shared classifier: one-shot death fall clip (excludes <see cref="IsDeathWaitSequence"/>).</summary>
    public static bool IsDeathSequence(string clipName)
    {
        if (IsDeathWaitSequence(clipName))
            return false;
        if (string.IsNullOrEmpty(clipName))
            return false;
        string sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clipName);
        return !string.IsNullOrEmpty(sequence) && sequence.ToLowerInvariant().Contains("death");
    }

    public static bool ShouldLoopCreatureLocomotion(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return false;
        if (IsDeathWaitSequence(clipName))
            return true;
        if (IsDeathSequence(clipName))
            return false;
        string sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clipName);
        if (string.IsNullOrEmpty(sequence))
            return false;
        string n = sequence.ToLowerInvariant();
        if (n.Contains("spwait") || n.Contains("social") || n.Contains("atk01"))
            return false;
        return n.Contains("wait") || n.Contains("walk") || n.Contains("run") || n.Contains("swim");
    }

    public static void ApplyStandardLoopSettings(AnimationClip clip, bool loop)
    {
        if (clip == null)
            return;
        AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = loop;
        st.loopBlend = false;
        st.loopBlendOrientation = false;
        st.loopBlendPositionY = false;
        st.loopBlendPositionXZ = false;
        AnimationUtility.SetAnimationClipSettings(clip, st);
    }

    /// <summary>
    /// Clears editor-only m_EditorCurves / m_EulerEditorCurves serialized arrays that Unity
    /// materializes after SetEditorCurve calls. Runtime playback reads only m_RotationCurves /
    /// m_PositionCurves / m_ScaleCurves / m_EulerCurves / m_FloatCurves; keeping editor arrays
    /// duplicates every curve 2-3x in YAML .anim files (#2417).
    /// </summary>
    public static void ClearEditorCurves(AnimationClip clip)
    {
        if (clip == null)
            return;
        using var so = new SerializedObject(clip);
        SerializedProperty editorCurves = so.FindProperty("m_EditorCurves");
        if (editorCurves != null && editorCurves.arraySize > 0)
            editorCurves.ClearArray();
        SerializedProperty eulerEditorCurves = so.FindProperty("m_EulerEditorCurves");
        if (eulerEditorCurves != null && eulerEditorCurves.arraySize > 0)
            eulerEditorCurves.ClearArray();
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>UKX / FBX export hygiene for NPC and monster standalone clips.</summary>
    public static void PostProcessCreatureExportClip(AnimationClip clip, bool clearEditorCurves = true)
    {
        if (clip == null)
            throw new ArgumentNullException(nameof(clip));
        StripRedundantEulerCurves(clip);
        StripChildBoneTranslationCurves(clip);
        bool loop = ShouldLoopCreatureLocomotion(clip.name);
        if (loop)
            CloseLoopSeam(clip);
        ApplyStandardLoopSettings(clip, loop);
        if (clearEditorCurves)
            ClearEditorCurves(clip);
        StripRedundantEulerCurves(clip);
    }

    /// <summary>Player race standalone clips (Fighter/Magic/Elf/…): same hygiene as creatures.</summary>
    public static void PostProcessPlayerExportClip(AnimationClip clip)
    {
        // Keep m_EditorCurves so EditMode SampleAnimation and rig-contract probes see bind-pose offsets.
        PostProcessCreatureExportClip(clip, clearEditorCurves: false);
        if (AlignShieldSocketHoldFromRetailFixture(clip))
            EditorUtility.SetDirty(clip);
    }

    /// <summary>True when any bone on <paramref name="clip"/> has both quaternion and Euler rotation curves.</summary>
    public static bool HasRedundantEulerCurves(AnimationClip clip)
    {
        if (clip == null)
            return false;

        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        HashSet<string> quatPaths = CollectQuaternionBonePaths(clip, bindings);
        if (quatPaths.Count == 0)
            return false;

        for (int i = 0; i < bindings.Length; i++)
        {
            EditorCurveBinding b = bindings[i];
            if (!IsRedundantEulerProperty(b.propertyName) || !quatPaths.Contains(b.path))
                continue;
            if (EulerEditorBindingHasKeyframeData(clip, b))
                return true;
        }

        if (HasRedundantSerializedEulerEditorCurves(clip, quatPaths))
            return true;
        if (HasRedundantSerializedRuntimeEulerCurves(clip, quatPaths))
            return true;
        return HasRedundantSerializedEditorFloatEulerCurves(clip, quatPaths);
    }

    [MenuItem("L2/Anims/Apply Creature Loop Flags (SpWait one-shot)")]
    public static void ApplyCreatureLoopFlagsMenu()
    {
        string[] folders =
        {
            "Assets/Resources/Data/Animations/LineageMonsters",
            "Assets/Resources/Data/Animations/LineageMonsters2",
            "Assets/Resources/Data/Animations/LineageNPCs",
            "Assets/Resources/Data/Animations/LineageNPCs2",
            "Assets/Resources/Data/Animations/LineageNPCs4",
            "Assets/Resources/Data/Animations/LineageNPCsEV",
        };
        string[] guids = AssetDatabase.FindAssets("t:AnimationClip", folders);
        int changed = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
                continue;
            bool want = ShouldLoopCreatureLocomotion(clip.name);
            AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
            if (st.loopTime == want)
                continue;
            ApplyStandardLoopSettings(clip, want);
            EditorUtility.SetDirty(clip);
            changed++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[L2AnimClipPipeline] Updated loopTime on " + changed + "/" + guids.Length + " creature clips.");
    }
}
#endif