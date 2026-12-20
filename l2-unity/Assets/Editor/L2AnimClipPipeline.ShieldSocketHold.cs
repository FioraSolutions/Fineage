#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class L2AnimClipPipeline
{
    public const string ShieldSocketBoneName = "Shield_L_Bone";

    /// <summary>Bump when shield hold alignment policy changes (EditMode tests may reference this).</summary>
    public const int ShieldSocketHoldPolicyEpoch = 1;

    const float ShieldHoldDotThreshold = 0.5f;
    const float BindPoseDotThreshold = 0.9995f;

    public static bool IsOneHandShieldLocomotionClipName(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return false;
        string sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clipName);
        if (string.IsNullOrEmpty(sequence))
            return false;
        string lower = sequence.ToLowerInvariant();
        return (lower.StartsWith("walk_1hs", StringComparison.Ordinal)
                || lower.StartsWith("run_1hs", StringComparison.Ordinal))
            && lower.IndexOf("shield", StringComparison.Ordinal) < 0;
    }

    public static string ToWaitOneHandShieldClipName(string locomotionClipName)
    {
        if (string.IsNullOrEmpty(locomotionClipName))
            return null;

        string sequence;
        try
        {
            sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(locomotionClipName);
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        string lower = sequence.ToLowerInvariant();
        string waitSequence;
        if (lower.StartsWith("walk_1hs", StringComparison.Ordinal))
            waitSequence = "wait_1HS" + sequence.Substring("walk_1HS".Length);
        else if (lower.StartsWith("run_1hs", StringComparison.Ordinal))
            waitSequence = "wait_1HS" + sequence.Substring("run_1HS".Length);
        else
            return null;

        int ao = locomotionClipName.LastIndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (ao < 0)
            return waitSequence;
        return locomotionClipName.Substring(0, ao + 4) + waitSequence;
    }

    /// <summary>
    /// Interlude walk/run often ship constant <see cref="ShieldSocketBoneName"/> keys at skeletal bind pose while
    /// wait_1HS carries the 1HS shield hold. Copy wait hold onto locomotion when walk/run still matches bind but not wait.
    /// </summary>
    public static bool AlignShieldSocketHoldFromWait(AnimationClip locomotion, AnimationClip waitHold)
    {
        if (locomotion == null || waitHold == null)
            return false;

        string locomotionPath = FindBonePathEndingWith(locomotion, ShieldSocketBoneName);
        string waitPath = FindBonePathEndingWith(waitHold, ShieldSocketBoneName);
        if (string.IsNullOrEmpty(locomotionPath) || string.IsNullOrEmpty(waitPath))
            return false;

        if (!TryReadNativeQuaternionAt(locomotion, locomotionPath, 0f, out Quaternion locoQ))
            return false;
        if (!TryReadNativeQuaternionAt(waitHold, waitPath, 0f, out Quaternion waitQ))
            return false;

        float holdDot = Quaternion.Dot(locoQ, waitQ);
        if (holdDot >= ShieldHoldDotThreshold)
            return false;

        if (TryReadPrefabBindQuaternion(locomotion.name, out Quaternion bindQ))
        {
            float bindDot = Quaternion.Dot(locoQ, bindQ);
            if (bindDot < BindPoseDotThreshold)
                return false;
        }

        bool changed = CopyNativeCurvesForBone(waitHold, waitPath, locomotion, locomotionPath, rotation: true);
        changed |= CopyNativeCurvesForBone(waitHold, waitPath, locomotion, locomotionPath, rotation: false);
        changed |= CopyEditorCurvesForBone(waitHold, waitPath, locomotion, locomotionPath);
        return changed;
    }

    public static bool AlignShieldSocketHoldFromSiblingWait(AnimationClip locomotion)
    {
        if (locomotion == null || !IsOneHandShieldLocomotionClipName(locomotion.name))
            return false;

        string assetPath = AssetDatabase.GetAssetPath(locomotion);
        if (string.IsNullOrEmpty(assetPath))
            return false;

        string waitName = ToWaitOneHandShieldClipName(locomotion.name);
        if (string.IsNullOrEmpty(waitName))
            return false;

        string waitPath = Path.Combine(Path.GetDirectoryName(assetPath) ?? string.Empty, waitName + ".anim");
        waitPath = waitPath.Replace('\\', '/');
        AnimationClip wait = AssetDatabase.LoadAssetAtPath<AnimationClip>(waitPath);
        if (wait == null)
        {
            Debug.LogError(
                "[L2AnimClipPipeline] missing wait_1HS clip for shield hold align locomotion="
                + locomotion.name + " expected=" + waitPath);
            return false;
        }

        return AlignShieldSocketHoldFromWait(locomotion, wait);
    }

    public static void PostProcessPlayerExportClipWithShieldHold(AnimationClip clip)
    {
        PostProcessPlayerExportClip(clip);
        if (AlignShieldSocketHoldFromSiblingWait(clip))
            EditorUtility.SetDirty(clip);
    }

    static bool TryReadPrefabBindQuaternion(string locomotionClipName, out Quaternion bindQ)
    {
        bindQ = default;
        if (string.IsNullOrEmpty(locomotionClipName))
            return false;

        if (!TryRaceTokenFromClipName(locomotionClipName, out string race))
            return false;

        string[] families = { "Fighter", "Elf", "DarkElf", "Dwarf", "Orc", "Magic", "Shaman" };
        foreach (string family in families)
        {
            string rig = $"Assets/Resources/Data/Animations/{family}/{race}/{race}_anim_player.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(rig);
            if (prefab == null)
                continue;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                Transform shield = FindTransformByName(instance, ShieldSocketBoneName);
                if (shield == null)
                    return false;
                bindQ = shield.localRotation;
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        return false;
    }

    static bool TryRaceTokenFromClipName(string clipName, out string race)
    {
        race = null;
        try
        {
            string sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clipName);
            int us = sequence.LastIndexOf('_');
            if (us < 0 || us >= sequence.Length - 1)
                return false;
            race = sequence.Substring(us + 1);
            return race.Length > 0;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    static Transform FindTransformByName(GameObject root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name)
                return t;
        }

        return null;
    }

    static string FindBonePathEndingWith(AnimationClip clip, string boneName)
    {
        var so = new SerializedObject(clip);
        so.Update();
        string found = FindPathInArray(so.FindProperty("m_RotationCurves"), boneName);
        if (!string.IsNullOrEmpty(found))
            return found;
        return FindPathInArray(so.FindProperty("m_PositionCurves"), boneName);
    }

    static string FindPathInArray(SerializedProperty array, string boneName)
    {
        if (array == null || !array.isArray)
            return null;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty path = array.GetArrayElementAtIndex(i).FindPropertyRelative("path");
            if (path == null || path.propertyType != SerializedPropertyType.String)
                continue;
            string value = path.stringValue;
            if (!string.IsNullOrEmpty(value) && value.EndsWith("/" + boneName, StringComparison.Ordinal))
                return value;
        }

        return null;
    }

    static bool TryReadNativeQuaternionAt(
        AnimationClip clip,
        string bonePath,
        float time,
        out Quaternion q)
    {
        q = default;
        var so = new SerializedObject(clip);
        so.Update();
        SerializedProperty array = so.FindProperty("m_RotationCurves");
        if (array == null || !array.isArray)
            return false;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            if (path == null || path.stringValue != bonePath)
                continue;
            SerializedProperty keys = entry.FindPropertyRelative("curve.m_Curve");
            if (keys == null || !keys.isArray || keys.arraySize == 0)
                return false;
            int best = 0;
            float bestDt = float.MaxValue;
            for (int k = 0; k < keys.arraySize; k++)
            {
                float kt = keys.GetArrayElementAtIndex(k).FindPropertyRelative("time").floatValue;
                float dt = Mathf.Abs(kt - time);
                if (dt < bestDt)
                {
                    bestDt = dt;
                    best = k;
                }
            }

            SerializedProperty v = keys.GetArrayElementAtIndex(best).FindPropertyRelative("value");
            q = new Quaternion(
                v.FindPropertyRelative("x").floatValue,
                v.FindPropertyRelative("y").floatValue,
                v.FindPropertyRelative("z").floatValue,
                v.FindPropertyRelative("w").floatValue);
            return true;
        }

        return false;
    }

    static bool CopyNativeCurvesForBone(
        AnimationClip src,
        string srcPath,
        AnimationClip dst,
        string dstPath,
        bool rotation)
    {
        string arrayName = rotation ? "m_RotationCurves" : "m_PositionCurves";
        var srcSo = new SerializedObject(src);
        var dstSo = new SerializedObject(dst);
        srcSo.Update();
        dstSo.Update();
        SerializedProperty srcArray = srcSo.FindProperty(arrayName);
        SerializedProperty dstArray = dstSo.FindProperty(arrayName);
        if (srcArray == null || dstArray == null || !srcArray.isArray || !dstArray.isArray)
            return false;

        SerializedProperty srcCurve = null;
        for (int i = 0; i < srcArray.arraySize; i++)
        {
            SerializedProperty entry = srcArray.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("path").stringValue == srcPath)
            {
                srcCurve = entry.FindPropertyRelative("curve");
                break;
            }
        }

        if (srcCurve == null)
            return false;

        int dstIndex = -1;
        for (int i = 0; i < dstArray.arraySize; i++)
        {
            if (dstArray.GetArrayElementAtIndex(i).FindPropertyRelative("path").stringValue == dstPath)
            {
                dstIndex = i;
                break;
            }
        }

        if (dstIndex < 0)
            return false;

        SerializedProperty dstCurve =
            dstArray.GetArrayElementAtIndex(dstIndex).FindPropertyRelative("curve");
        OverwriteNativeCurveProperty(srcCurve, dstCurve);
        dstSo.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    static void OverwriteNativeCurveProperty(SerializedProperty src, SerializedProperty dst)
    {
        SerializedProperty srcKeys = src.FindPropertyRelative("m_Curve");
        SerializedProperty dstKeys = dst.FindPropertyRelative("m_Curve");
        if (srcKeys == null || dstKeys == null || !srcKeys.isArray)
            return;

        dstKeys.ClearArray();
        for (int k = 0; k < srcKeys.arraySize; k++)
        {
            dstKeys.InsertArrayElementAtIndex(k);
            CopyNativeKeyframeShape(
                srcKeys.GetArrayElementAtIndex(k),
                dstKeys.GetArrayElementAtIndex(k));
        }

        foreach (string name in new[] { "m_PreInfinity", "m_PostInfinity", "m_RotationOrder" })
        {
            SerializedProperty srcMeta = src.FindPropertyRelative(name);
            SerializedProperty dstMeta = dst.FindPropertyRelative(name);
            if (srcMeta != null && dstMeta != null)
                dstMeta.intValue = srcMeta.intValue;
        }
    }

    static bool CopyEditorCurvesForBone(
        AnimationClip src,
        string srcPath,
        AnimationClip dst,
        string dstPath)
    {
        bool changed = false;
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(src))
        {
            if (binding.path != srcPath)
                continue;
            if (!binding.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal)
                && !binding.propertyName.StartsWith("m_LocalRotation.", StringComparison.Ordinal)
                && !binding.propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal))
                continue;

            AnimationCurve curve = AnimationUtility.GetEditorCurve(src, binding);
            if (curve == null)
                continue;

            var dstBinding = binding;
            dstBinding.path = dstPath;
            AnimationUtility.SetEditorCurve(dst, dstBinding, new AnimationCurve(curve.keys));
            changed = true;
        }

        return changed;
    }
}
#endif