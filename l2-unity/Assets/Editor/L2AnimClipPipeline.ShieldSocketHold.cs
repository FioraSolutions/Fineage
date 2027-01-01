#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class L2AnimClipPipeline
{
    public const string ShieldSocketBoneName = "Shield_L_Bone";

    /// <summary>Bump when shield hold alignment policy changes (EditMode tests may reference this).</summary>
    public const int ShieldSocketHoldPolicyEpoch = 4;

    /// <summary>UKX locomotion sequences use a 20-frame cycle; clip key times use frame / cycle * length.</summary>
    public const float RetailLocomotionCycleFrames = 20f;

    /// <summary>Maps Cruma/UKX Shield_L_Bone local quaternion to Unity clip space: (x, y, -z, w).</summary>
    public static Quaternion ConvertRetailShieldLocalToUnity(
        Quaternion retailLocal,
        Quaternion retailWait = default,
        Quaternion unityWait = default)
    {
        retailLocal.Normalize();
        return NormalizeQuaternion(
            new Quaternion(retailLocal.x, retailLocal.y, -retailLocal.z, retailLocal.w));
    }

    static Quaternion NormalizeQuaternion(Quaternion q)
    {
        float mag = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
        if (mag < 1e-8f)
            return Quaternion.identity;
        return new Quaternion(q.x / mag, q.y / mag, q.z / mag, q.w / mag);
    }

    const float ShieldHoldAlignedDotThreshold = 0.9998477f; // ~1°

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

    /// <summary>
    /// Replace spurious multi-key Shield_L_Bone swings on 1HS walk/run with retail locomotion hold
    /// (converted UKX keys — not wait_1HS). Multi-key gaits use frame/20 timing and repeat key0 at clip end.
    /// </summary>
    public static bool AlignShieldSocketHoldFromRetailFixture(AnimationClip locomotion)
    {
        if (locomotion == null || !IsOneHandShieldLocomotionClipName(locomotion.name))
            return false;

        string assetPath = AssetDatabase.GetAssetPath(locomotion);
        if (string.IsNullOrEmpty(assetPath))
            return false;

        if (!ShieldRetailLocomotionFixture.TryGetGaitHold(assetPath, out ShieldRetailLocomotionFixture.GaitHold hold))
        {
            Debug.LogError(
                "[L2AnimClipPipeline] no retail shield locomotion fixture entry for clip="
                + locomotion.name + " path=" + assetPath);
            return false;
        }

        string bonePath = FindBonePathEndingWith(locomotion, ShieldSocketBoneName);
        if (string.IsNullOrEmpty(bonePath))
        {
            Debug.LogError(
                "[L2AnimClipPipeline] clip missing " + ShieldSocketBoneName + " curves: " + locomotion.name);
            return false;
        }

        if (ShieldHoldAlreadyMatches(locomotion, bonePath, hold))
            return false;

        float clipEnd = Mathf.Max(locomotion.length, 1e-5f);
        var keyframes = BuildShieldHoldKeyframes(clipEnd, hold);
        return ApplyShieldHoldSamples(locomotion, bonePath, keyframes);
    }

    public static void PostProcessPlayerExportClipWithShieldHold(AnimationClip clip)
    {
        PostProcessPlayerExportClip(clip);
        if (AlignShieldSocketHoldFromRetailFixture(clip))
            EditorUtility.SetDirty(clip);
    }

    static bool ShieldHoldAlreadyMatches(
        AnimationClip clip,
        string bonePath,
        ShieldRetailLocomotionFixture.GaitHold hold)
    {
        float clipEnd = Mathf.Max(clip.length, 1e-5f);
        var samples = BuildShieldHoldSampleTimes(clipEnd, hold);
        for (int i = 0; i < samples.Count; i++)
        {
            float time = samples[i];
            Quaternion expected = EvaluateHoldAtTime(clipEnd, hold, time);
            if (!TrySampleQuaternionAt(clip, bonePath, time, out Quaternion actual))
                return false;
            if (Quaternion.Dot(actual, expected) < ShieldHoldAlignedDotThreshold)
                return false;
        }

        return true;
    }

    static List<(float time, Quaternion q)> BuildShieldHoldKeyframes(
        float clipEnd,
        ShieldRetailLocomotionFixture.GaitHold hold)
    {
        var list = new List<(float, Quaternion)>(hold.UnityKeys.Length);
        if (hold.UnityKeys.Length == 1)
        {
            list.Add((0f, hold.UnityKeys[0]));
            return list;
        }

        for (int i = 0; i < hold.UnityKeys.Length; i++)
        {
            float frame = hold.KeyTimes != null && i < hold.KeyTimes.Length ? hold.KeyTimes[i] : i;
            float t = clipEnd * (frame / RetailLocomotionCycleFrames);
            list.Add((t, hold.UnityKeys[i]));
        }

        list.Add((clipEnd, hold.UnityKeys[0]));
        return list;
    }

    static List<float> BuildShieldHoldSampleTimes(float clipEnd, ShieldRetailLocomotionFixture.GaitHold hold)
    {
        var times = new List<float>();
        var keyframes = BuildShieldHoldKeyframes(clipEnd, hold);
        for (int i = 0; i < keyframes.Count; i++)
            times.Add(keyframes[i].time);

        if (hold.UnityKeys.Length == 1)
        {
            times.Add(clipEnd * 0.25f);
            times.Add(clipEnd * 0.5f);
            times.Add(clipEnd * 0.75f);
            return times;
        }

        for (int i = 0; i < keyframes.Count - 1; i++)
            times.Add((keyframes[i].time + keyframes[i + 1].time) * 0.5f);
        return times;
    }

    static Quaternion EvaluateHoldAtTime(
        float clipEnd,
        ShieldRetailLocomotionFixture.GaitHold hold,
        float time)
    {
        if (hold.UnityKeys.Length == 1)
            return hold.UnityKeys[0];

        var keyframes = BuildShieldHoldKeyframes(clipEnd, hold);
        if (time <= keyframes[0].time)
            return keyframes[0].q;
        for (int i = 1; i < keyframes.Count; i++)
        {
            if (time <= keyframes[i].time)
            {
                float span = keyframes[i].time - keyframes[i - 1].time;
                float u = span > 1e-6f ? (time - keyframes[i - 1].time) / span : 0f;
                return Quaternion.Slerp(keyframes[i - 1].q, keyframes[i].q, u);
            }
        }

        return keyframes[keyframes.Count - 1].q;
    }

    static bool ApplyShieldHoldSamples(
        AnimationClip clip,
        string bonePath,
        List<(float time, Quaternion q)> samples)
    {
        if (samples == null || samples.Count == 0)
            return false;

        samples.Sort((a, b) => a.time.CompareTo(b.time));
        var distinct = new List<(float time, Quaternion q)>();
        for (int i = 0; i < samples.Count; i++)
        {
            if (distinct.Count > 0 && Mathf.Abs(distinct[distinct.Count - 1].time - samples[i].time) < 1e-6f)
                continue;
            distinct.Add(samples[i]);
        }

        bool changed = false;
        if (SetQuaternionNativeCurve(clip, bonePath, distinct))
        {
            changed = true;
            changed |= ClearShieldRotationEditorCurves(clip, bonePath);
        }
        else
        {
            changed |= SetQuaternionEditorCurves(clip, bonePath, distinct);
        }

        return changed;
    }

    /// <summary>
    /// Unity 6000+ drops redundant component editor curves when native quaternion curves exist;
    /// keep clips canonical on disk so EditMode baseline digests match after import.
    /// </summary>
    static bool ClearShieldRotationEditorCurves(AnimationClip clip, string bonePath)
    {
        bool changed = false;
        string[] comps = { "x", "y", "z", "w" };
        for (int c = 0; c < comps.Length; c++)
        {
            var binding = EditorCurveBinding.FloatCurve(
                bonePath,
                typeof(Transform),
                "m_LocalRotation." + comps[c]);
            if (AnimationUtility.GetEditorCurve(clip, binding) == null)
                continue;
            AnimationUtility.SetEditorCurve(clip, binding, null);
            changed = true;
        }

        return changed;
    }

    static bool SetQuaternionEditorCurves(
        AnimationClip clip,
        string bonePath,
        List<(float time, Quaternion q)> keys)
    {
        bool changed = false;
        string[] comps = { "x", "y", "z", "w" };
        for (int c = 0; c < comps.Length; c++)
        {
            string comp = comps[c];
            var curve = new AnimationCurve();
            for (int i = 0; i < keys.Count; i++)
            {
                float v = comp switch
                {
                    "x" => keys[i].q.x,
                    "y" => keys[i].q.y,
                    "z" => keys[i].q.z,
                    _ => keys[i].q.w,
                };
                curve.AddKey(keys[i].time, v);
            }

            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyBroken(curve, i, false);
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }

            var binding = EditorCurveBinding.FloatCurve(
                bonePath,
                typeof(Transform),
                "m_LocalRotation." + comp);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
            changed = true;
        }

        return changed;
    }

    static bool SetQuaternionNativeCurve(
        AnimationClip clip,
        string bonePath,
        List<(float time, Quaternion q)> keys)
    {
        var so = new SerializedObject(clip);
        so.Update();
        SerializedProperty array = so.FindProperty("m_RotationCurves");
        if (array == null || !array.isArray)
            return false;

        int index = -1;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("path").stringValue == bonePath)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
            return false;

        SerializedProperty curveBlock = array.GetArrayElementAtIndex(index).FindPropertyRelative("curve");
        SerializedProperty keyArray = curveBlock.FindPropertyRelative("m_Curve");
        if (keyArray == null)
            return false;

        keyArray.ClearArray();
        for (int k = 0; k < keys.Count; k++)
        {
            keyArray.InsertArrayElementAtIndex(k);
            SerializedProperty key = keyArray.GetArrayElementAtIndex(k);
            key.FindPropertyRelative("time").floatValue = keys[k].time;
            SerializedProperty val = key.FindPropertyRelative("value");
            val.FindPropertyRelative("x").floatValue = keys[k].q.x;
            val.FindPropertyRelative("y").floatValue = keys[k].q.y;
            val.FindPropertyRelative("z").floatValue = keys[k].q.z;
            val.FindPropertyRelative("w").floatValue = keys[k].q.w;
            Vector4 inSlope = ComputeNativeQuaternionSlope(keys, k, forward: false);
            Vector4 outSlope = ComputeNativeQuaternionSlope(keys, k, forward: true);
            key.FindPropertyRelative("inSlope").vector4Value = inSlope;
            key.FindPropertyRelative("outSlope").vector4Value = outSlope;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    static Vector4 ComputeNativeQuaternionSlope(
        List<(float time, Quaternion q)> keys,
        int index,
        bool forward)
    {
        if (keys.Count < 2)
            return Vector4.zero;
        if (forward)
        {
            if (index >= keys.Count - 1)
                return Vector4.zero;
            float dt = keys[index + 1].time - keys[index].time;
            if (Mathf.Abs(dt) < 1e-6f)
                return Vector4.zero;
            Quaternion a = keys[index].q;
            Quaternion b = keys[index + 1].q;
            return new Vector4(
                (b.x - a.x) / dt,
                (b.y - a.y) / dt,
                (b.z - a.z) / dt,
                (b.w - a.w) / dt);
        }

        if (index <= 0)
            return Vector4.zero;
        float dtIn = keys[index].time - keys[index - 1].time;
        if (Mathf.Abs(dtIn) < 1e-6f)
            return Vector4.zero;
        Quaternion prev = keys[index - 1].q;
        Quaternion cur = keys[index].q;
        return new Vector4(
            (cur.x - prev.x) / dtIn,
            (cur.y - prev.y) / dtIn,
            (cur.z - prev.z) / dtIn,
            (cur.w - prev.w) / dtIn);
    }

    static bool TrySampleQuaternionAt(AnimationClip clip, string path, float time, out Quaternion q)
    {
        q = default;
        if (TrySampleQuaternion(clip, path, time, out q))
            return true;
        return TryReadNativeQuaternionAt(clip, path, time, out q);
    }

    static bool TrySampleQuaternion(AnimationClip clip, string path, float time, out Quaternion q)
    {
        q = default;
        var x = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"));
        var y = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"));
        var z = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"));
        var w = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"));
        if (x == null || y == null || z == null || w == null)
            return false;
        q = new Quaternion(x.Evaluate(time), y.Evaluate(time), z.Evaluate(time), w.Evaluate(time));
        q.Normalize();
        return true;
    }

    static string FindBonePathEndingWith(AnimationClip clip, string boneName)
    {
        var so = new SerializedObject(clip);
        so.Update();
        string found = FindPathInArray(so.FindProperty("m_RotationCurves"), boneName);
        if (!string.IsNullOrEmpty(found))
            return found;
        found = FindPathInArray(so.FindProperty("m_PositionCurves"), boneName);
        if (!string.IsNullOrEmpty(found))
            return found;

        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (binding.path != null && binding.path.EndsWith("/" + boneName, StringComparison.Ordinal))
                return binding.path;
        }

        return null;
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
            q.Normalize();
            return true;
        }

        return false;
    }
}
#endif