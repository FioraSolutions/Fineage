using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    static void RegisterSkeletonBone(Dictionary<string, Transform> skeleton, Transform bone)
    {
        if (skeleton == null)
            throw new ArgumentNullException(nameof(skeleton));
        if (bone == null)
            throw new ArgumentNullException(nameof(bone));
        if (string.IsNullOrEmpty(bone.name))
            throw new ArgumentException("skeleton bone transform has no name", nameof(bone));

        if (!skeleton.ContainsKey(bone.name))
            skeleton[bone.name] = bone;

        string lower = bone.name.ToLowerInvariant();
        if (!string.Equals(lower, bone.name, StringComparison.Ordinal)
            && !skeleton.ContainsKey(lower))
            skeleton[lower] = bone;
    }

    static bool TryFindExactBone(Dictionary<string, Transform> skeleton, string boneName, out Transform donor)
    {
        donor = null;
        if (skeleton == null || string.IsNullOrEmpty(boneName))
            return false;
        return skeleton.TryGetValue(boneName, out donor);
    }

    static bool IsPartMeshBone(Transform bone, SkinnedMeshRenderer renderer)
    {
        if (bone == null || renderer == null)
            return false;
        if (bone.IsChildOf(renderer.transform))
            return true;
        // Skinned bones often sit under the FBX armature root, not under the SMR node (.mo).
        return bone.IsChildOf(renderer.transform.root);
    }

    static bool IsSkinnedBindBone(Transform bone, SkinnedMeshRenderer renderer)
    {
        if (bone == null || renderer == null)
            return false;
        Transform[] bones = renderer.bones;
        if (bones == null)
            return false;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == bone)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Interlude armor and hair meshes may list cosmetic bones (MOrc <c>Sword Bone</c> / <c>Dummy*</c>
    /// chains) that are not on the anim FBX but are parented under bones that are. Retail keeps those
    /// joints on the actor skeleton; replicate bind-pose locals under the mapped body parent.
    /// </summary>
    static Transform EnsurePartBoneOnAnimSkeleton(
        Dictionary<string, Transform> skeleton,
        Transform animRoot,
        Transform srcBone,
        SkinnedMeshRenderer renderer,
        SkinnedMeshRenderer skeletonMesh,
        string raceContext,
        bool faceOrHair,
        Transform bodyHead)
    {
        if (skeleton == null)
            throw new ArgumentNullException(nameof(skeleton));
        if (animRoot == null)
            throw new ArgumentNullException(nameof(animRoot));
        if (srcBone == null)
            throw new ArgumentNullException(nameof(srcBone));
        if (renderer == null)
            throw new ArgumentNullException(nameof(renderer));
        if (raceContext == null)
            throw new ArgumentNullException(nameof(raceContext));
        if (string.IsNullOrEmpty(srcBone.name))
        {
            throw new SkinnedMeshBoneBindingException(
                raceContext,
                MeshLabel(renderer),
                renderer.name,
                string.Empty,
                srcBone.parent != null ? srcBone.parent.name : string.Empty,
                "SkinnedMeshSync.PartSkeleton.cs",
                "[SkinnedMeshSync] part mesh bone has empty name race=" + raceContext
                + " mesh=" + MeshLabel(renderer));
        }

        if (TryFindDuplicateBone(skeleton, srcBone, out Transform mapped))
            return mapped;

        if (TryFindMappedBone(skeleton, srcBone.name, out mapped))
            return mapped;

        if (TryFindExactBone(skeleton, srcBone.name, out mapped))
            return mapped;

        Transform donorParent = ResolvePartBoneDonorParent(
            skeleton,
            animRoot,
            srcBone,
            renderer,
            skeletonMesh,
            raceContext,
            faceOrHair,
            bodyHead,
            out bool useHeadBindPose);

        var joint = new GameObject(srcBone.name);
        joint.transform.SetParent(donorParent, false);
        if (useHeadBindPose)
        {
            if (!TryPlacePartBoneOnHeadBind(renderer, srcBone, joint.transform, bodyHead, skeletonMesh))
            {
                ThrowUnresolvedBone(
                    raceContext,
                    renderer,
                    srcBone.name,
                    srcBone.parent != null ? srcBone.parent.name : string.Empty,
                    "part bone head bind placement failed");
            }
        }
        else if (srcBone.parent == donorParent)
        {
            joint.transform.localPosition = srcBone.localPosition;
            joint.transform.localRotation = srcBone.localRotation;
            joint.transform.localScale = srcBone.localScale;
        }
        else
        {
            joint.transform.SetPositionAndRotation(srcBone.position, srcBone.rotation);
            joint.transform.localScale = srcBone.localScale;
        }

        RegisterSkeletonBone(skeleton, joint.transform);
        return joint.transform;
    }

    static Transform ResolvePartBoneDonorParent(
        Dictionary<string, Transform> skeleton,
        Transform animRoot,
        Transform srcBone,
        SkinnedMeshRenderer renderer,
        SkinnedMeshRenderer skeletonMesh,
        string raceContext,
        bool faceOrHair,
        Transform bodyHead,
        out bool useHeadBindPose)
    {
        useHeadBindPose = false;

        Transform walk = srcBone.parent;
        while (walk != null && IsPartMeshBone(walk, renderer) && !IsSkinnedBindBone(walk, renderer))
            walk = walk.parent;

        if (walk != null)
        {
            if (TryFindDuplicateBone(skeleton, walk, out Transform mappedParent))
                return mappedParent;
            if (TryFindMappedBone(skeleton, walk.name, out mappedParent))
                return mappedParent;
            if (IsSkinnedBindBone(walk, renderer))
            {
                return EnsurePartBoneOnAnimSkeleton(
                    skeleton,
                    animRoot,
                    walk,
                    renderer,
                    skeletonMesh,
                    raceContext,
                    faceOrHair,
                    bodyHead);
            }
        }

        if (faceOrHair && bodyHead != null)
        {
            useHeadBindPose = true;
            return bodyHead;
        }

        ThrowUnresolvedBone(
            raceContext,
            renderer,
            srcBone.name,
            srcBone.parent != null ? srcBone.parent.name : string.Empty,
            "part bone parent not on body skeleton");
        return animRoot;
    }

  static bool TryPlacePartBoneOnHeadBind(
        SkinnedMeshRenderer renderer,
        Transform srcBindBone,
        Transform dstJoint,
        Transform bodyHead,
        SkinnedMeshRenderer skeletonMesh)
    {
        if (renderer == null || srcBindBone == null || dstJoint == null || bodyHead == null)
            return false;
        if (!TryBindWorld(renderer, srcBindBone, out Matrix4x4 hairWorld))
            return false;
        if (!TrySkeletonBoneRestWorld(skeletonMesh, bodyHead, out Matrix4x4 headWorld))
            return false;
        if (!TryDecomposeHairLocal(headWorld.inverse * hairWorld, out Vector3 pos, out Quaternion rot, out Vector3 scale))
            return false;
        dstJoint.localPosition = pos;
        dstJoint.localRotation = rot;
        dstJoint.localScale = SanitizeHairScale(scale);
        return true;
    }
}