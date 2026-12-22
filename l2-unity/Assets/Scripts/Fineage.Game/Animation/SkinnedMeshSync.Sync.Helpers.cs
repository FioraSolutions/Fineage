using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    const float BasisOrthoTolerance = 1e-3f;
    const float BasisDetTolerance = 1e-3f;

    static bool IsHairRenderer(SkinnedMeshRenderer renderer)
    {
        if (renderer == null || string.IsNullOrEmpty(renderer.name))
            return false;
        string n = renderer.name;
        return n.IndexOf("_ah", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("_bh", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsFaceOrHairRenderer(SkinnedMeshRenderer renderer)
    {
        if (renderer == null)
            return false;
        string n = renderer.name;
        if (string.IsNullOrEmpty(n))
            return false;
        return n.IndexOf("_f", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("_h_", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("_bh", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("_ah", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool TryFindBoneAlias(Dictionary<string, Transform> skeleton, string name, out Transform donor)
    {
        donor = null;
        if (string.IsNullOrEmpty(name))
            return false;
        if (name.EndsWith("_end", StringComparison.OrdinalIgnoreCase))
        {
            string trimmed = name.Substring(0, name.Length - 4);
            if (TryFindBone(skeleton, trimmed, out donor))
                return true;
        }
        string alt = name.IndexOf(' ') >= 0
            ? name.Replace(' ', '_')
            : name.Replace('_', ' ');
        return !string.Equals(alt, name, StringComparison.Ordinal)
            && TryFindBone(skeleton, alt, out donor);
    }

    /// <summary>
    /// Blender renames a colliding right-thumb bone to Bip01_L_Finger01.001.
    /// It stays parented under Bip01_R_Finger0, so mirror the side from the parent.
    /// </summary>
    /// <summary>Name-only duplicate resolution for parent aliases (no structural check, no recursion).</summary>
    static bool TryFindDuplicateBoneByName(Dictionary<string, Transform> skeleton, Transform src, out Transform donor)
    {
        donor = null;
        if (src == null)
            return false;

        string parent = src.parent != null ? src.parent.name : string.Empty;
        if (SkinnedMeshBoneResolver.TryResolveDuplicateBoneName(src.name, parent, out string candidate)
            && TryFindMappedBone(skeleton, candidate, out donor))
            return true;

        if (SkinnedMeshBoneResolver.TryResolveThumbFromFinger0Parent(src.name, parent, out string thumb)
            && TryFindMappedBone(skeleton, thumb, out donor))
            return true;

        donor = null;
        return false;
    }

    static bool TryFindDuplicateBone(
        Dictionary<string, Transform> skeleton,
        Transform animRoot,
        SkinnedMeshRenderer renderer,
        Transform src,
        out Transform donor)
    {
        donor = null;
        if (src == null)
            return false;

        string parent = src.parent != null ? src.parent.name : string.Empty;
        if (SkinnedMeshBoneResolver.TryResolveDuplicateBoneName(src.name, parent, out string candidate)
            && TryFindMappedBone(skeleton, candidate, out Transform dup)
            && IsParentCompatible(skeleton, animRoot, renderer, src, dup))
        {
            donor = dup;
            return true;
        }

        if (SkinnedMeshBoneResolver.TryResolveThumbFromFinger0Parent(src.name, parent, out string thumb)
            && TryFindMappedBone(skeleton, thumb, out Transform thumbBone)
            && IsParentCompatible(skeleton, animRoot, renderer, src, thumbBone))
        {
            donor = thumbBone;
            return true;
        }

        return false;
    }

    /// <summary>
    /// P1.2: Strict structural <c>(Name, Parent)</c> matching onto the master skeleton.
    /// Never returns a candidate whose parent disagrees with <paramref name="src"/>'s parent.
    /// </summary>
    static bool TryFindBoneByNameAndParent(
        Dictionary<string, Transform> skeleton,
        Transform animRoot,
        SkinnedMeshRenderer renderer,
        Transform src,
        out Transform donor)
    {
        donor = null;
        if (skeleton == null || src == null)
            return false;

        // Duplicate-name candidates are parent-checked inside TryFindDuplicateBone; a rejected
        // duplicate falls through to exact (Name, Parent) matching below.
        if (TryFindDuplicateBone(skeleton, animRoot, renderer, src, out donor))
            return true;

        if (!TryFindMappedBone(skeleton, src.name, out Transform candidate))
            return false;

        if (!IsParentCompatible(skeleton, animRoot, renderer, src, candidate))
            return false;

        donor = candidate;
        return true;
    }

    static bool IsParentCompatible(
        Dictionary<string, Transform> skeleton,
        Transform animRoot,
        SkinnedMeshRenderer renderer,
        Transform src,
        Transform candidate)
    {
        bool srcIsRoot = IsSourceRootBone(src, renderer, skeleton);
        bool candIsRoot = IsMasterRootBone(candidate, animRoot);

        if (srcIsRoot && candIsRoot)
            return true;
        if (srcIsRoot != candIsRoot)
            return false;

        Transform srcParent = src.parent;
        Transform candParent = candidate.parent;
        if (srcParent == null || candParent == null)
            return false;

        string srcParentNorm = NormalizeBoneKey(srcParent.name);
        string candParentNorm = NormalizeBoneKey(candParent.name);
        if (string.Equals(srcParentNorm, candParentNorm, StringComparison.Ordinal))
            return true;

        // Explicit alias resolution on parent (e.g. "Bip01 Head" vs "Bip01_head", Blender duplicate thumb parent).
        if (TryFindDuplicateBoneByName(skeleton, srcParent, out Transform dupParent) && dupParent == candParent)
            return true;
        if (TryFindMappedBone(skeleton, srcParent.name, out Transform mappedParent) && mappedParent == candParent)
            return true;

        return false;
    }

    static bool IsSourceRootBone(
        Transform src,
        SkinnedMeshRenderer renderer,
        Dictionary<string, Transform> skeleton)
    {
        if (IsSkeletonRootName(src.name))
            return true;
        Transform p = src.parent;
        if (p == null || p == renderer.transform)
            return true;
        if (p.name.EndsWith(".ao", StringComparison.OrdinalIgnoreCase))
            return true;
        // If src's parent is an armature/prefab container (neither a bind bone of this SMR nor in master skeleton), src is a root.
        return !IsSkinnedBindBone(p, renderer) && !TryFindMappedBone(skeleton, p.name, out _);
    }

    static bool IsMasterRootBone(Transform candidate, Transform animRoot)
    {
        if (IsSkeletonRootName(candidate.name))
            return true;
        Transform p = candidate.parent;
        return p == null || p == animRoot || p.name.EndsWith(".ao", StringComparison.OrdinalIgnoreCase);
    }

    static bool TryFindMappedBone(Dictionary<string, Transform> skeleton, string boneName, out Transform donor)
    {
        if (TryFindBone(skeleton, boneName, out donor))
            return true;
        if (TryFindBoneAlias(skeleton, boneName, out donor))
            return true;
        string normalized = SkinnedMeshBoneResolver.NormalizeBoneName(boneName);
        if (!string.Equals(normalized, boneName, StringComparison.Ordinal))
        {
            if (TryFindBone(skeleton, normalized, out donor))
                return true;
            if (TryFindBoneAlias(skeleton, normalized, out donor))
                return true;
        }
        return false;
    }

    static string NormalizeBoneKey(string name)
    {
        if (string.IsNullOrEmpty(name))
            return string.Empty;
        return SkinnedMeshBoneResolver.NormalizeBoneName(name).Replace(' ', '_').ToLowerInvariant();
    }

    static bool IsSkeletonRootName(string boneName)
    {
        return !string.IsNullOrEmpty(boneName)
            && boneName.Equals("Bip01", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Exact bind-space relative transform from <paramref name="parentBone"/> to <paramref name="childBone"/>
    /// within the same <see cref="SkinnedMeshRenderer"/>:
    /// <c>inv(PartBind[parent]) * PartBind[child] = bindpose[parent] * inv(bindpose[child])</c>.
    /// Readable even when <c>ModelImporter.isReadable == false</c>.
    /// Strictly validates <c>bones.Length == bindposes.Length</c>.
    /// </summary>
    static bool TryRelativeBindMatrix(
        SkinnedMeshRenderer smr,
        Transform parentBone,
        Transform childBone,
        out Matrix4x4 relative)
    {
        relative = Matrix4x4.identity;
        if (smr == null || parentBone == null || childBone == null)
            return false;
        Transform[] bones = smr.bones;
        if (bones == null)
            return false;

        int parentIdx = -1;
        int childIdx = -1;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == parentBone)
                parentIdx = i;
            if (bones[i] == childBone)
                childIdx = i;
        }

        return parentIdx >= 0 && childIdx >= 0 && TryRelativeBindMatrix(smr, parentIdx, childIdx, out relative);
    }

    static bool TryRelativeBindMatrix(
        SkinnedMeshRenderer smr,
        int parentIndex,
        int childIndex,
        out Matrix4x4 relative)
    {
        relative = Matrix4x4.identity;
        if (smr == null)
            return false;
        Transform[] bones = smr.bones;
        Mesh mesh = smr.sharedMesh;
        if (bones == null || mesh == null)
            return false;
        Matrix4x4[] poses = mesh.bindposes;
        if (poses == null || bones.Length != poses.Length)
            return false;
        if (parentIndex < 0 || childIndex < 0 || parentIndex >= poses.Length || childIndex >= poses.Length)
            return false;

        relative = poses[parentIndex] * poses[childIndex].inverse;
        return true;
    }

    /// <summary>
    /// P1.7: Strict TRS decomposition with orthogonality and right-handed determinant (<c>det(R) == +1</c>) checks.
    /// Rejects shear, reflection, NaN, and degenerate scales.
    /// </summary>
    static bool TryDecomposeLocalMatrix(
        Matrix4x4 local,
        out Vector3 pos,
        out Quaternion rot,
        out Vector3 scale,
        out string errorReason)
    {
        pos = local.GetColumn(3);
        rot = Quaternion.identity;
        scale = Vector3.one;
        errorReason = null;

        if (!IsFinite(pos))
        {
            errorReason = "non-finite translation";
            return false;
        }
        if (pos.sqrMagnitude > 16f)
        {
            errorReason = "translation magnitude exceeds 4m bound (" + pos.magnitude.ToString("F3") + "m)";
            return false;
        }

        Vector3 x = local.GetColumn(0);
        Vector3 y = local.GetColumn(1);
        Vector3 z = local.GetColumn(2);
        if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z))
        {
            errorReason = "non-finite basis vectors";
            return false;
        }

        scale = new Vector3(x.magnitude, y.magnitude, z.magnitude);
        if (scale.x < 1e-5f || scale.y < 1e-5f || scale.z < 1e-5f)
        {
            errorReason = "degenerate scale " + scale.ToString("F6");
            return false;
        }

        x /= scale.x;
        y /= scale.y;
        z /= scale.z;

        float dxy = Mathf.Abs(Vector3.Dot(x, y));
        float dxz = Mathf.Abs(Vector3.Dot(x, z));
        float dyz = Mathf.Abs(Vector3.Dot(y, z));
        if (dxy > BasisOrthoTolerance || dxz > BasisOrthoTolerance || dyz > BasisOrthoTolerance)
        {
            errorReason = "sheared basis (dots=" + dxy.ToString("F4") + "," + dxz.ToString("F4") + "," + dyz.ToString("F4") + ")";
            return false;
        }

        float det = Vector3.Dot(Vector3.Cross(x, y), z);
        if (Mathf.Abs(det - 1f) > BasisDetTolerance)
        {
            errorReason = "reflected or non-orthonormal basis (det=" + det.ToString("F4") + ")";
            return false;
        }

        Matrix4x4 ortho = Matrix4x4.identity;
        ortho.SetColumn(0, new Vector4(x.x, x.y, x.z, 0f));
        ortho.SetColumn(1, new Vector4(y.x, y.y, y.z, 0f));
        ortho.SetColumn(2, new Vector4(z.x, z.y, z.z, 0f));
        rot = ortho.rotation;
        if (float.IsNaN(rot.x) || float.IsNaN(rot.y) || float.IsNaN(rot.z) || float.IsNaN(rot.w))
        {
            errorReason = "NaN rotation";
            return false;
        }
        return true;
    }

    static bool IsFinite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
            && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }

    static Vector3 SanitizeBoneScale(Vector3 scale)
    {
        return new Vector3(SanitizeBoneAxis(scale.x), SanitizeBoneAxis(scale.y), SanitizeBoneAxis(scale.z));
    }

    static float SanitizeBoneAxis(float value)
    {
        float magnitude = Mathf.Abs(value);
        if (magnitude < 0.25f || magnitude > 4f)
            magnitude = 1f;
        return magnitude;
    }

    static bool TryBindWorld(SkinnedMeshRenderer smr, Transform bone, out Matrix4x4 world)
    {
        world = Matrix4x4.identity;
        Mesh mesh = smr != null ? smr.sharedMesh : null;
        if (mesh == null || bone == null)
            return false;

        Transform[] bones = smr.bones;
        Matrix4x4[] poses = mesh.bindposes;
        if (bones == null || poses == null || bones.Length != poses.Length)
            return false;

        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] != bone)
                continue;
            world = smr.transform.localToWorldMatrix * poses[i].inverse;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Rest pose of an anim-hierarchy bone, captured once in <see cref="CaptureRestLocal"/> before gameplay animation.
    /// </summary>
    static bool TryAnimBoneRestWorld(
        Transform animRoot,
        Dictionary<Transform, Matrix4x4> animRestLocal,
        Transform bone,
        out Matrix4x4 world)
    {
        world = Matrix4x4.identity;
        if (animRoot == null || bone == null || animRestLocal == null)
            return false;
        if (!animRestLocal.TryGetValue(bone, out Matrix4x4 localInRoot))
            return false;
        world = animRoot.localToWorldMatrix * localInRoot;
        return true;
    }
}
