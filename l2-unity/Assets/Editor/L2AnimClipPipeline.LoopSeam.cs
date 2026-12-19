#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public static partial class L2AnimClipPipeline
{
    /// <summary>Bump when loop-seam close / detection policy changes (EditMode fixtures may reference this).</summary>
    public const int LoopSeamPolicyEpoch = 1;

    const float LoopSeamValueTolerance = 1e-4f;
    const float LoopSeamTimeTolerance = 1e-5f;

    /// <summary>
    /// UE interpolates the last key into the first on loop; Unity stops at the last key and wraps to t=0.
    /// Append the first pose one frame after the end on every curve channel (native vector curves and float curves).
    /// </summary>
    public static bool CloseLoopSeam(AnimationClip clip)
    {
        if (clip == null)
            return false;

        float dt = 1f / Mathf.Max(1f, clip.frameRate);
        bool changed = CloseLoopSeamNativeCurves(clip, dt);
        changed |= CloseLoopSeamFloatCurves(clip, dt);
        return changed;
    }

    public static bool NeedsLoopSeamClose(AnimationClip clip)
    {
        if (clip == null)
            return false;

        float dt = 1f / Mathf.Max(1f, clip.frameRate);
        if (NativeCurvesNeedLoopSeamClose(clip, dt))
            return true;
        return FloatCurvesNeedLoopSeamClose(clip, dt);
    }

    static bool CloseLoopSeamFloatCurves(AnimationClip clip, float dt)
    {
        EditorCurveBinding[] binds = AnimationUtility.GetCurveBindings(clip);
        if (binds == null || binds.Length == 0)
            return false;

        float end = 0f;
        for (int i = 0; i < binds.Length; i++)
        {
            AnimationCurve cv = AnimationUtility.GetEditorCurve(clip, binds[i]);
            if (cv != null && cv.length > 0)
                end = Mathf.Max(end, cv[cv.length - 1].time);
        }

        if (end <= 0f)
            return false;

        float t = end + dt;
        var flipQuat = new System.Collections.Generic.Dictionary<string, bool>(StringComparer.Ordinal);
        for (int i = 0; i < binds.Length; i++)
        {
            EditorCurveBinding b = binds[i];
            if (!b.propertyName.StartsWith("m_LocalRotation.", StringComparison.Ordinal))
                continue;
            AnimationCurve cv = AnimationUtility.GetEditorCurve(clip, b);
            if (cv == null || cv.length == 0)
                continue;
            if (!flipQuat.TryGetValue(b.path, out bool flip))
            {
                float dot = 0f;
                for (int j = 0; j < binds.Length; j++)
                {
                    EditorCurveBinding bj = binds[j];
                    if (bj.path != b.path || !bj.propertyName.StartsWith("m_LocalRotation.", StringComparison.Ordinal))
                        continue;
                    AnimationCurve cj = AnimationUtility.GetEditorCurve(clip, bj);
                    if (cj != null && cj.length > 0)
                        dot += cj[0].value * cj[cj.length - 1].value;
                }

                flip = dot < 0f;
                flipQuat[b.path] = flip;
            }
        }

        bool changed = false;
        for (int i = 0; i < binds.Length; i++)
        {
            EditorCurveBinding b = binds[i];
            AnimationCurve cv = AnimationUtility.GetEditorCurve(clip, b);
            if (cv == null || cv.length < 2)
                continue;
            if (FloatCurveAlreadySeamClosed(cv, dt))
                continue;

            float v = cv[0].value;
            if (b.propertyName.StartsWith("m_LocalRotation.", StringComparison.Ordinal)
                && flipQuat.TryGetValue(b.path, out bool flip) && flip)
                v = -v;

            Keyframe[] keys = cv.keys;
            Keyframe nk = new Keyframe(t, v, 0f, 0f);
            Array.Resize(ref keys, keys.Length + 1);
            keys[keys.Length - 1] = nk;
            AnimationUtility.SetEditorCurve(clip, b, new AnimationCurve(keys));
            changed = true;
        }

        return changed;
    }

    static bool FloatCurvesNeedLoopSeamClose(AnimationClip clip, float dt)
    {
        EditorCurveBinding[] binds = AnimationUtility.GetCurveBindings(clip);
        for (int i = 0; i < binds.Length; i++)
        {
            AnimationCurve cv = AnimationUtility.GetEditorCurve(clip, binds[i]);
            if (cv != null && cv.length >= 2 && !FloatCurveAlreadySeamClosed(cv, dt))
                return true;
        }

        return false;
    }

    static bool FloatCurveAlreadySeamClosed(AnimationCurve cv, float dt)
    {
        if (cv.length < 2)
            return true;
        Keyframe last = cv[cv.length - 1];
        Keyframe prev = cv[cv.length - 2];
        Keyframe first = cv[0];
        if (Mathf.Abs(last.time - prev.time - dt) > LoopSeamTimeTolerance)
            return false;
        return Mathf.Abs(last.value - first.value) <= LoopSeamValueTolerance;
    }

    static bool CloseLoopSeamNativeCurves(AnimationClip clip, float dt)
    {
        var so = new SerializedObject(clip);
        so.Update();
        bool changed = false;
        changed |= CloseNativeCurveArray(so.FindProperty("m_RotationCurves"), dt, rotation: true);
        changed |= CloseNativeCurveArray(so.FindProperty("m_PositionCurves"), dt, rotation: false);
        changed |= CloseNativeCurveArray(so.FindProperty("m_ScaleCurves"), dt, rotation: false);
        if (changed)
            so.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }

    static bool NativeCurvesNeedLoopSeamClose(AnimationClip clip, float dt)
    {
        var so = new SerializedObject(clip);
        so.Update();
        if (NativeArrayNeedsLoopSeam(so.FindProperty("m_RotationCurves"), dt, rotation: true))
            return true;
        if (NativeArrayNeedsLoopSeam(so.FindProperty("m_PositionCurves"), dt, rotation: false))
            return true;
        return NativeArrayNeedsLoopSeam(so.FindProperty("m_ScaleCurves"), dt, rotation: false);
    }

    static bool NativeArrayNeedsLoopSeam(SerializedProperty array, float dt, bool rotation)
    {
        if (array == null || !array.isArray)
            return false;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty keys = array.GetArrayElementAtIndex(i).FindPropertyRelative("curve.m_Curve");
            if (keys != null && keys.isArray && keys.arraySize >= 2
                && !NativeKeyArrayAlreadySeamClosed(keys, dt, rotation))
                return true;
        }

        return false;
    }

    static bool CloseNativeCurveArray(SerializedProperty array, float dt, bool rotation)
    {
        if (array == null || !array.isArray || array.arraySize == 0)
            return false;

        bool changed = false;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty keys = array.GetArrayElementAtIndex(i).FindPropertyRelative("curve.m_Curve");
            if (keys == null || !keys.isArray || keys.arraySize < 2)
                continue;
            if (NativeKeyArrayAlreadySeamClosed(keys, dt, rotation))
                continue;

            float endTime = keys.GetArrayElementAtIndex(keys.arraySize - 1).FindPropertyRelative("time").floatValue;
            float appendTime = endTime + dt;
            SerializedProperty first = keys.GetArrayElementAtIndex(0);
            SerializedProperty last = keys.GetArrayElementAtIndex(keys.arraySize - 1);
            Quaternion firstQ = rotation ? ReadQuaternionValue(first) : default;
            Quaternion lastQ = rotation ? ReadQuaternionValue(last) : default;
            if (rotation && Quaternion.Dot(firstQ, lastQ) < 0f)
                firstQ = new Quaternion(-firstQ.x, -firstQ.y, -firstQ.z, -firstQ.w);

            keys.InsertArrayElementAtIndex(keys.arraySize);
            SerializedProperty dst = keys.GetArrayElementAtIndex(keys.arraySize - 1);
            CopyNativeKeyframeShape(first, dst);
            dst.FindPropertyRelative("time").floatValue = appendTime;
            ZeroNativeKeyframeSlopes(dst, rotation);
            if (rotation)
                WriteQuaternionValue(dst, firstQ);
            changed = true;
        }

        return changed;
    }

    static bool NativeKeyArrayAlreadySeamClosed(SerializedProperty keys, float dt, bool rotation)
    {
        int n = keys.arraySize;
        if (n < 2)
            return true;
        SerializedProperty last = keys.GetArrayElementAtIndex(n - 1);
        SerializedProperty prev = keys.GetArrayElementAtIndex(n - 2);
        SerializedProperty first = keys.GetArrayElementAtIndex(0);
        float lastT = last.FindPropertyRelative("time").floatValue;
        float prevT = prev.FindPropertyRelative("time").floatValue;
        bool hasBridge = Mathf.Abs(lastT - prevT - dt) <= LoopSeamTimeTolerance
                         && ValuesMatch(first, last, rotation);
        if (hasBridge)
            return true;

        if (rotation)
        {
            Quaternion a = ReadQuaternionValue(first);
            Quaternion b = ReadQuaternionValue(last);
            return Quaternion.Dot(a, b) > 1f - LoopSeamValueTolerance
                   || Quaternion.Dot(a, new Quaternion(-b.x, -b.y, -b.z, -b.w)) > 1f - LoopSeamValueTolerance;
        }

        return ValuesMatch(first, last, rotation: false);
    }

    static bool ValuesMatch(SerializedProperty a, SerializedProperty b, bool rotation)
    {
        if (rotation)
        {
            Quaternion qa = ReadQuaternionValue(a);
            Quaternion qb = ReadQuaternionValue(b);
            return Quaternion.Dot(qa, qb) > 1f - LoopSeamValueTolerance
                   || Quaternion.Dot(qa, new Quaternion(-qb.x, -qb.y, -qb.z, -qb.w)) > 1f - LoopSeamValueTolerance;
        }

        Vector3 aV = ReadVector3Value(a);
        Vector3 bV = ReadVector3Value(b);
        return (aV - bV).sqrMagnitude <= LoopSeamValueTolerance * LoopSeamValueTolerance;
    }

    static void CopyNativeKeyframeShape(SerializedProperty src, SerializedProperty dst)
    {
        dst.FindPropertyRelative("time").floatValue = src.FindPropertyRelative("time").floatValue;
        CopyVector4Property(src.FindPropertyRelative("value"), dst.FindPropertyRelative("value"));
        CopyVector4Property(src.FindPropertyRelative("inSlope"), dst.FindPropertyRelative("inSlope"));
        CopyVector4Property(src.FindPropertyRelative("outSlope"), dst.FindPropertyRelative("outSlope"));
        dst.FindPropertyRelative("tangentMode").intValue = src.FindPropertyRelative("tangentMode").intValue;
        dst.FindPropertyRelative("weightedMode").intValue = src.FindPropertyRelative("weightedMode").intValue;
        CopyVector4Property(src.FindPropertyRelative("inWeight"), dst.FindPropertyRelative("inWeight"));
        CopyVector4Property(src.FindPropertyRelative("outWeight"), dst.FindPropertyRelative("outWeight"));
    }

    static void ZeroNativeKeyframeSlopes(SerializedProperty key, bool rotation)
    {
        ZeroVector4Property(key.FindPropertyRelative("inSlope"));
        ZeroVector4Property(key.FindPropertyRelative("outSlope"));
        key.FindPropertyRelative("tangentMode").intValue = 0;
        key.FindPropertyRelative("weightedMode").intValue = 0;
        if (rotation)
        {
            ZeroVector4Property(key.FindPropertyRelative("inWeight"));
            key.FindPropertyRelative("outWeight").FindPropertyRelative("x").floatValue = 0f;
            key.FindPropertyRelative("outWeight").FindPropertyRelative("y").floatValue = 0f;
            key.FindPropertyRelative("outWeight").FindPropertyRelative("z").floatValue = 0f;
            key.FindPropertyRelative("outWeight").FindPropertyRelative("w").floatValue = 0f;
        }
    }

    static Quaternion ReadQuaternionValue(SerializedProperty key)
    {
        SerializedProperty v = key.FindPropertyRelative("value");
        return new Quaternion(
            v.FindPropertyRelative("x").floatValue,
            v.FindPropertyRelative("y").floatValue,
            v.FindPropertyRelative("z").floatValue,
            v.FindPropertyRelative("w").floatValue);
    }

    static void WriteQuaternionValue(SerializedProperty key, Quaternion q)
    {
        SerializedProperty v = key.FindPropertyRelative("value");
        v.FindPropertyRelative("x").floatValue = q.x;
        v.FindPropertyRelative("y").floatValue = q.y;
        v.FindPropertyRelative("z").floatValue = q.z;
        v.FindPropertyRelative("w").floatValue = q.w;
    }

    static Vector3 ReadVector3Value(SerializedProperty key)
    {
        SerializedProperty v = key.FindPropertyRelative("value");
        return new Vector3(
            v.FindPropertyRelative("x").floatValue,
            v.FindPropertyRelative("y").floatValue,
            v.FindPropertyRelative("z").floatValue);
    }

    static void CopyVector4Property(SerializedProperty src, SerializedProperty dst)
    {
        dst.FindPropertyRelative("x").floatValue = src.FindPropertyRelative("x").floatValue;
        dst.FindPropertyRelative("y").floatValue = src.FindPropertyRelative("y").floatValue;
        dst.FindPropertyRelative("z").floatValue = src.FindPropertyRelative("z").floatValue;
        dst.FindPropertyRelative("w").floatValue = src.FindPropertyRelative("w").floatValue;
    }

    static void ZeroVector4Property(SerializedProperty v)
    {
        v.FindPropertyRelative("x").floatValue = 0f;
        v.FindPropertyRelative("y").floatValue = 0f;
        v.FindPropertyRelative("z").floatValue = 0f;
        v.FindPropertyRelative("w").floatValue = 0f;
    }
}
#endif