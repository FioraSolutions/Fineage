#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Meter contract for standalone character clips (issue #2065).
///
/// A PSA/FBX conversion can bake the FBX centimetre unit conversion into a constant
/// localScale=100 curve on the skeleton root <c>.ao</c> while writing every bone localPosition in
/// the un-scaled source units. The root scale multiplies every skinned bone matrix, so the pawn
/// balloons to giant size the moment such a clip plays (MFighter Social_* import 07066c6971).
///
/// One shared path: the bone-length ratio against the race's committed reference clip gives the
/// position factor; position curves are multiplied by it and the skeleton-root scale carrier is
/// reset to 1. A clip that still misses the rig afterwards is rejected with an error naming it.
/// </summary>
public static partial class L2AnimClipPipeline
{
    /// <summary>Bones whose local offset is a rigid bone length (used to measure the unit factor).</summary>
    static readonly string[] MeterProbeBones = { "Bip01_L_Calf", "Bip01_L_Forearm" };

    public const float MeterTolerance = 0.02f;

    /// <summary>Committed-reference / clip bone length. NaN when no probe bone exists in both clips.</summary>
    public static float MeasureMeterFactor(AnimationClip clip, AnimationClip reference, string rootBone)
    {
        foreach (string bone in MeterProbeBones)
        {
            Vector3? a = BoneLocalOffset(clip, bone, rootBone);
            Vector3? b = BoneLocalOffset(reference, bone, rootBone);
            if (!a.HasValue || !b.HasValue || a.Value.magnitude < 1e-5f || b.Value.magnitude < 1e-5f)
                continue;
            return b.Value.magnitude / a.Value.magnitude;
        }
        return float.NaN;
    }

    /// <summary>
    /// Brings <paramref name="clip"/> onto the meter contract of <paramref name="reference"/>:
    /// multiplies every localPosition curve (values and tangents) by the measured factor and resets
    /// the skeleton-root (.ao/.mo) localScale curves to 1. Returns the factor, NaN when unmeasurable.
    /// </summary>
    public static float NormalizeToReferenceRig(AnimationClip clip, AnimationClip reference, string rootBone)
    {
        if (clip == null || reference == null)
            return float.NaN;
        float factor = MeasureMeterFactor(clip, reference, rootBone);
        if (float.IsNaN(factor))
            return float.NaN;
        ApplyMeterFactor(clip, factor);
        return factor;
    }

    /// <summary>Position curves x <paramref name="factor"/>; skeleton-root (.ao/.mo) localScale curves -> 1.</summary>
    public static void ApplyMeterFactor(AnimationClip clip, float factor)
    {
        if (clip == null || float.IsNaN(factor))
            return;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
            if (curve == null || curve.length == 0)
                continue;
            if (b.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal))
            {
                if (Mathf.Abs(factor - 1f) <= 1e-4f)
                    continue;
                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value *= factor;
                    keys[i].inTangent *= factor;
                    keys[i].outTangent *= factor;
                }
                AnimationUtility.SetEditorCurve(clip, b, new AnimationCurve(keys));
            }
            else if (b.propertyName.StartsWith("m_LocalScale", StringComparison.Ordinal) && IsSkeletonRootPath(b.path))
            {
                Keyframe[] keys = curve.keys;
                bool changed = false;
                for (int i = 0; i < keys.Length; i++)
                {
                    if (Mathf.Abs(keys[i].value - 1f) > 1e-5f)
                    {
                        keys[i].value = 1f;
                        keys[i].inTangent = 0f;
                        keys[i].outTangent = 0f;
                        changed = true;
                    }
                }
                if (changed)
                    AnimationUtility.SetEditorCurve(clip, b, new AnimationCurve(keys));
            }
        }
    }

    /// <summary>
    /// Problems that make a character clip deform the pawn: a localScale curve off 1 on any bone,
    /// or probe bone lengths off the committed rig by more than <see cref="MeterTolerance"/>.
    /// Empty list = clip is on the rig contract.
    /// </summary>
    public static List<string> RigContractProblems(AnimationClip clip, AnimationClip reference, string rootBone)
    {
        var problems = new List<string>();
        if (clip == null)
        {
            problems.Add("clip is null");
            return problems;
        }
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (!b.propertyName.StartsWith("m_LocalScale", StringComparison.Ordinal))
                continue;
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
            if (curve == null)
                continue;
            foreach (Keyframe k in curve.keys)
            {
                if (Mathf.Abs(k.value - 1f) > 1e-3f)
                {
                    problems.Add("scale curve " + b.propertyName + " on '" + b.path + "' = " +
                                 k.value.ToString("0.###") + " (rig rest scale is 1)");
                    break;
                }
            }
        }
        if (reference != null)
        {
            float factor = MeasureMeterFactor(clip, reference, rootBone);
            if (float.IsNaN(factor))
                problems.Add("no probe bone (" + string.Join("/", MeterProbeBones) + ") shared with reference clip " + reference.name);
            else if (Mathf.Abs(factor - 1f) > MeterTolerance)
                problems.Add("bone length ratio vs reference " + reference.name + " = " + factor.ToString("0.####") +
                             " (positions are in wrong units)");
        }
        return problems;
    }

    public static Vector3? BoneLocalOffset(AnimationClip clip, string leaf, string rootBone)
    {
        if (clip == null)
            return null;
        string path = null;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (string.IsNullOrEmpty(b.path))
                continue;
            if (!string.IsNullOrEmpty(rootBone) && !b.path.StartsWith(rootBone + "/", StringComparison.Ordinal))
                continue;
            if (b.path.Substring(b.path.LastIndexOf('/') + 1).Equals(leaf, StringComparison.OrdinalIgnoreCase))
            {
                path = b.path;
                break;
            }
        }
        if (path == null)
            return null;
        var v = new float[3];
        string[] props = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
        for (int i = 0; i < 3; i++)
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(clip, new EditorCurveBinding
            {
                path = path, propertyName = props[i], type = typeof(Transform)
            });
            if (c == null || c.length == 0)
                return null;
            v[i] = c[0].value;
        }
        return new Vector3(v[0], v[1], v[2]);
    }

    public static bool IsSkeletonRootPath(string path)
    {
        return !string.IsNullOrEmpty(path) && !path.Contains("/") &&
               (path.EndsWith(".ao", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".mo", StringComparison.OrdinalIgnoreCase));
    }
}
#endif
