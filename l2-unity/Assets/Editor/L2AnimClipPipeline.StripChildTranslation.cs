#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public static partial class L2AnimClipPipeline
{
    /// <summary>
    /// Interlude/UE skeletal sequences drive child bones with rotation only; PSA→FBX often
    /// still writes <c>m_PositionCurves</c> on thigh/calf/foot. Unity applies them and idle feet skate (#2564).
    /// Keep translation only on the skeleton root bone named <c>bip01</c> (path ends with <c>/bip01</c>).
    /// </summary>
    public static int StripChildBoneTranslationCurves(AnimationClip clip)
    {
        if (clip == null)
            return 0;

        int removed = 0;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (!b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal))
                continue;
            if (!ShouldStripBoneTranslationPath(b.path))
                continue;
            AnimationUtility.SetEditorCurve(clip, b, null);
            removed++;
        }

        var so = new SerializedObject(clip);
        so.Update();
        removed += RemoveNativePositionCurves(so.FindProperty("m_PositionCurves"));
        if (removed > 0)
            so.ApplyModifiedPropertiesWithoutUndo();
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

    static int RemoveNativePositionCurves(SerializedProperty array)
    {
        if (array == null || !array.isArray || array.arraySize == 0)
            return 0;

        int removed = 0;
        for (int i = array.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty path = array.GetArrayElementAtIndex(i).FindPropertyRelative("path");
            if (path == null || path.propertyType != SerializedPropertyType.String)
                continue;
            if (!ShouldStripBoneTranslationPath(path.stringValue))
                continue;
            array.DeleteArrayElementAtIndex(i);
            removed++;
        }

        return removed;
    }
}
#endif