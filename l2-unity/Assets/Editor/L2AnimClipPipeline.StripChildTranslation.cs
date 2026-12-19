#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public static partial class L2AnimClipPipeline
{
    const float ChildTranslationConstantTolerance = 1e-6f;

    /// <summary>
    /// Interlude/UE skeletal sequences drive child bones with rotation only; PSA→FBX often
    /// still writes <c>m_PositionCurves</c> on spine/thigh. Unity applies animated translations
    /// and idle feet skate (#2564). Constant single-key offsets are bind-pose bone lengths and
    /// must stay (rig contract / <see cref="BoneLocalOffset"/>).
    /// Keep translation on the skeleton root bone named <c>bip01</c> (path ends with <c>/bip01</c>).
    /// </summary>
    public static int StripChildBoneTranslationCurves(AnimationClip clip)
    {
        if (clip == null)
            return 0;

        int removed = 0;
        var pathsToStrip = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (!b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal))
                continue;
            if (!ShouldStripBoneTranslationPath(b.path))
                continue;
            if (EditorPositionPathIsAnimated(clip, b.path))
                pathsToStrip.Add(b.path);
        }

        var so = new SerializedObject(clip);
        so.Update();
        removed += RemoveAnimatedNativePositionCurves(so.FindProperty("m_PositionCurves"), pathsToStrip);
        so.ApplyModifiedPropertiesWithoutUndo();

        foreach (string path in pathsToStrip)
        {
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.path != path || !b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal))
                    continue;
                AnimationUtility.SetEditorCurve(clip, b, null);
                removed++;
            }
        }

        return removed;
    }

    static bool ShouldStripBoneTranslationPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return false;
        string n = path.Replace('\\', '/');
        if (n.EndsWith("/bip01", StringComparison.OrdinalIgnoreCase))
            return false;
        if (n.IndexOf("/bip01/", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }

    static bool EditorPositionPathIsAnimated(AnimationClip clip, string path)
    {
        string[] props = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
        bool hasCurve = false;
        for (int i = 0; i < props.Length; i++)
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(clip, new EditorCurveBinding
            {
                path = path,
                propertyName = props[i],
                type = typeof(Transform)
            });
            if (c == null || c.length == 0)
                continue;
            hasCurve = true;
            float v0 = c[0].value;
            for (int k = 1; k < c.length; k++)
            {
                if (Mathf.Abs(c[k].value - v0) > ChildTranslationConstantTolerance)
                    return true;
            }
        }

        if (hasCurve)
            return false;

        return NativePositionPathIsAnimated(clip, path);
    }

    static bool NativePositionPathIsAnimated(AnimationClip clip, string path)
    {
        using var so = new SerializedObject(clip);
        SerializedProperty array = so.FindProperty("m_PositionCurves");
        if (array == null || !array.isArray)
            return false;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            SerializedProperty pathProp = entry.FindPropertyRelative("path");
            if (pathProp == null || pathProp.propertyType != SerializedPropertyType.String)
                continue;
            if (!string.Equals(pathProp.stringValue, path, StringComparison.Ordinal))
                continue;
            SerializedProperty keys = entry.FindPropertyRelative("curve.m_Curve");
            return NativePositionKeysAnimated(keys);
        }

        return false;
    }

    static bool NativePositionKeysAnimated(SerializedProperty keys)
    {
        if (keys == null || !keys.isArray || keys.arraySize <= 1)
            return false;
        SerializedProperty first = keys.GetArrayElementAtIndex(0);
        for (int i = 1; i < keys.arraySize; i++)
        {
            if (!ValuesMatch(first, keys.GetArrayElementAtIndex(i), rotation: false))
                return true;
        }

        return false;
    }

    static int RemoveAnimatedNativePositionCurves(
        SerializedProperty array,
        System.Collections.Generic.HashSet<string> pathsToStrip)
    {
        if (array == null || !array.isArray || array.arraySize == 0)
            return 0;

        int removed = 0;
        for (int i = array.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            SerializedProperty path = entry.FindPropertyRelative("path");
            if (path == null || path.propertyType != SerializedPropertyType.String)
                continue;
            string pathValue = path.stringValue;
            if (!ShouldStripBoneTranslationPath(pathValue))
                continue;
            SerializedProperty keys = entry.FindPropertyRelative("curve.m_Curve");
            if (!NativePositionKeysAnimated(keys))
                continue;
            pathsToStrip.Add(pathValue);
            array.DeleteArrayElementAtIndex(i);
            removed++;
        }

        return removed;
    }
}
#endif