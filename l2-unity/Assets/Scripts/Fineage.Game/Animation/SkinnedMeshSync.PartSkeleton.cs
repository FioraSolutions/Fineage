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
        string raceContext)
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

        Transform srcParent = srcBone.parent;
        Transform donorParent = animRoot;
        if (srcParent != null)
        {
            if (TryFindDuplicateBone(skeleton, srcParent, out Transform mappedParent))
                donorParent = mappedParent;
            else if (TryFindMappedBone(skeleton, srcParent.name, out mappedParent))
                donorParent = mappedParent;
            else if (IsPartMeshBone(srcParent, renderer))
                donorParent = EnsurePartBoneOnAnimSkeleton(skeleton, animRoot, srcParent, renderer, raceContext);
            else
            {
                ThrowUnresolvedBone(
                    raceContext,
                    renderer,
                    srcBone.name,
                    srcParent.name,
                    "part bone parent not on body skeleton");
            }
        }

        var joint = new GameObject(srcBone.name);
        joint.transform.SetParent(donorParent, false);
        joint.transform.localPosition = srcBone.localPosition;
        joint.transform.localRotation = srcBone.localRotation;
        joint.transform.localScale = srcBone.localScale;
        RegisterSkeletonBone(skeleton, joint.transform);
        return joint.transform;
    }
}