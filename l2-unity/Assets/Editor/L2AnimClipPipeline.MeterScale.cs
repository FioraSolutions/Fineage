#if UNITY_EDITOR
using System;
using System.IO;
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

    /// <summary>What <see cref="ApplyMeterFactor"/> rewrote: position curves scaled, skeleton-root scale carriers reset.</summary>
    public readonly struct MeterApplyStats
    {
        public readonly int PositionCurves;
        public readonly int ScaleCurves;
        public bool Changed => PositionCurves > 0 || ScaleCurves > 0;

        public MeterApplyStats(int positionCurves, int scaleCurves)
        {
            PositionCurves = positionCurves;
            ScaleCurves = scaleCurves;
        }
    }

    /// <summary>
    /// Position curves x <paramref name="factor"/>; skeleton-root (.ao/.mo) localScale curves -> 1.
    /// The one writer of that conversion: importers pass a factor measured against the committed rig
    /// (<see cref="NormalizeToReferenceRig"/>), the rig migration passes the known legacy factor.
    /// </summary>
    public static MeterApplyStats ApplyMeterFactor(AnimationClip clip, float factor)
    {
        int positionCurves = 0;
        int scaleCurves = 0;
        if (clip == null || float.IsNaN(factor))
            return new MeterApplyStats(0, 0);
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
                positionCurves++;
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
                {
                    AnimationUtility.SetEditorCurve(clip, b, new AnimationCurve(keys));
                    scaleCurves++;
                }
            }
        }
        return new MeterApplyStats(positionCurves, scaleCurves);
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

    /// <summary>
    /// The one rig-reference pick for every character clip importer: the race's committed
    /// locomotion <c>wait_*</c> clip (never a Social_* clip), else the first other committed clip
    /// in the folder. Returned as a detached copy, so an importer that overwrites that committed
    /// clip in place (CopySerialized) cannot change the reference it measures against.
    /// Null when the folder has no committed non-social clip.
    /// </summary>
    public static AnimationClip CommittedRigReference(string clipDir)
    {
        string folder = clipDir.TrimEnd('/');
        if (!AssetDatabase.IsValidFolder(folder))
            return null;
        AnimationClip fallback = null;
        foreach (string g in AssetDatabase.FindAssets("t:AnimationClip", new[] { folder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string n = Path.GetFileNameWithoutExtension(p);
            if (n.IndexOf("_Social_", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
            if (clip == null)
                continue;
            if (n.IndexOf("_wait_", StringComparison.OrdinalIgnoreCase) >= 0)
                return UnityEngine.Object.Instantiate(clip);
            if (fallback == null)
                fallback = clip;
        }
        return fallback != null ? UnityEngine.Object.Instantiate(fallback) : null;
    }

    public readonly struct RigConformResult
    {
        public readonly float Factor;
        public readonly List<string> Problems;
        public bool Ok => Problems.Count == 0;

        public RigConformResult(float factor, List<string> problems)
        {
            Factor = factor;
            Problems = problems;
        }
    }

    /// <summary>
    /// The one rig-contract step every character clip importer runs on a freshly remapped clip:
    /// normalise onto the reference rig (positions x bone-length factor, skeleton-root scale
    /// carrier -> 1) and report what still misses the rig. A missing reference is a problem,
    /// never a silent skip. Callers reject (do not write) a clip whose result is not Ok.
    /// </summary>
    public static RigConformResult ConformToRigContract(AnimationClip clip, AnimationClip reference, string logTag, string clipLabel)
    {
        if (reference == null)
        {
            var missing = new List<string> { "no committed non-social reference clip to measure the rig contract against" };
            Debug.LogError(logTag + " " + clipLabel + " rejected by rig contract: " + missing[0]);
            return new RigConformResult(float.NaN, missing);
        }
        string rootBone = SkeletonRootPath(reference) ?? SkeletonRootPath(clip);
        float factor = NormalizeToReferenceRig(clip, reference, rootBone);
        List<string> problems = RigContractProblems(clip, reference, rootBone);
        if (problems.Count > 0)
            Debug.LogError(logTag + " " + clipLabel + " rejected by rig contract: " + string.Join("; ", problems));
        return new RigConformResult(factor, problems);
    }

    /// <summary>Skeleton root (.ao/.mo) node a clip's curves hang from, or null.</summary>
    public static string SkeletonRootPath(AnimationClip clip)
    {
        if (clip == null)
            return null;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (string.IsNullOrEmpty(b.path))
                continue;
            string first = b.path.Split('/')[0];
            if (IsSkeletonRootPath(first))
                return first;
        }
        return null;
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
