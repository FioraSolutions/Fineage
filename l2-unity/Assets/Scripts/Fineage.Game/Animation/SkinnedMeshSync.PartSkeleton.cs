using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    const string PartSkeletonSource = "SkinnedMeshSync.PartSkeleton.cs";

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

    static bool IsCosmeticHairDummyBone(string boneName) =>
        !string.IsNullOrEmpty(boneName)
        && boneName.StartsWith("Dummy", StringComparison.OrdinalIgnoreCase);

    static bool HairDummyNeedsSkullReparent(
        SkinnedMeshRenderer renderer,
        Transform partBindBone,
        Transform donor,
        bool faceOrHair,
        Transform bodyHead) =>
        faceOrHair
        && bodyHead != null
        && partBindBone != null
        && donor != null
        && IsHairRenderer(renderer)
        && IsCosmeticHairDummyBone(partBindBone.name)
        && donor != bodyHead
        && !donor.IsChildOf(bodyHead);

    /// <summary>
    /// MOrc (and similar) anim FBX lists Dummy* under spine bones; back-hair part weights must follow
    /// <c>Bip01_head</c> after remap so posture clips do not leave hair on the chest map.
    /// </summary>
    static Transform CoerceHairDummyDonorOntoSkull(
        SkinnedMeshRenderer renderer,
        Transform partBindBone,
        Transform donor,
        bool faceOrHair,
        Transform bodyHead,
        Transform animRoot,
        Dictionary<Transform, Matrix4x4> animRestLocal,
        string raceContext)
    {
        if (!HairDummyNeedsSkullReparent(renderer, partBindBone, donor, faceOrHair, bodyHead))
            return donor;

        donor.SetParent(bodyHead, false);
        if (!TryPlacePartBoneJointFromBind(
                renderer,
                partBindBone,
                bodyHead,
                donor,
                animRoot,
                animRestLocal,
                raceContext))
        {
            throw UnresolvedBoneException(
                raceContext,
                renderer,
                partBindBone.name,
                partBindBone.parent != null ? partBindBone.parent.name : string.Empty,
                "hair Dummy skull reparent bind failed");
        }

        RegisterAnimBoneRestPose(animRestLocal, donor, raceContext);
        return donor;
    }

    static Transform PartMeshArmatureRoot(SkinnedMeshRenderer renderer)
    {
        if (renderer == null)
            return null;
        if (renderer.rootBone != null)
            return renderer.rootBone;
        return renderer.transform;
    }

    /// <summary>Bone belongs to this part FBX armature, not the reparented actor container root.</summary>
    static bool IsPartMeshBone(Transform bone, SkinnedMeshRenderer renderer)
    {
        if (bone == null || renderer == null)
            return false;
        if (bone == renderer.transform)
            return false;
        if (IsSkinnedBindBone(bone, renderer))
            return true;
        if (bone.IsChildOf(renderer.transform))
            return true;
        Transform armature = PartMeshArmatureRoot(renderer);
        return armature != null && bone != armature && bone.IsChildOf(armature);
    }

    /// <summary>
    /// Paperdoll SMRs parented under the gear container (siblings of <paramref name="animRoot"/>) may synthesize
    /// cosmetic chains. Meshes on the anim hierarchy or skeleton placeholders may not.
    /// </summary>
    static bool AllowsSynthesizedPartBones(
        SkinnedMeshRenderer renderer,
        Transform animRoot,
        Transform gearContainer)
    {
        if (renderer == null || animRoot == null)
            return false;
        if (L2ActorMeshPolicy.IsSkeletonPlaceholder(renderer.name))
            return false;
        if (renderer.transform.IsChildOf(animRoot))
            return false;
        if (gearContainer == null)
            return false;
        return renderer.transform.IsChildOf(gearContainer);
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
        string raceContext,
        bool faceOrHair,
        Transform bodyHead,
        Dictionary<Transform, Matrix4x4> animRestLocal)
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
                PartSkeletonSource,
                "[SkinnedMeshSync] part mesh bone has empty name race=" + raceContext
                + " mesh=" + MeshLabel(renderer));
        }

        if (TryFindDuplicateBone(skeleton, srcBone, out Transform mapped))
        {
            return CoerceHairDummyDonorOntoSkull(
                renderer, srcBone, mapped, faceOrHair, bodyHead, animRoot, animRestLocal, raceContext);
        }

        if (TryFindMappedBone(skeleton, srcBone.name, out mapped))
        {
            return CoerceHairDummyDonorOntoSkull(
                renderer, srcBone, mapped, faceOrHair, bodyHead, animRoot, animRestLocal, raceContext);
        }

        if (TryFindExactBone(skeleton, srcBone.name, out mapped))
        {
            return CoerceHairDummyDonorOntoSkull(
                renderer, srcBone, mapped, faceOrHair, bodyHead, animRoot, animRestLocal, raceContext);
        }

        Transform donorParent = ResolvePartBoneDonorParent(
            skeleton,
            animRoot,
            srcBone,
            renderer,
            raceContext,
            faceOrHair,
            bodyHead,
            animRestLocal);

        var joint = new GameObject(srcBone.name);
        joint.transform.SetParent(donorParent, false);
        if (!TryPlacePartBoneJointFromBind(
                renderer,
                srcBone,
                donorParent,
                joint.transform,
                animRoot,
                animRestLocal,
                raceContext))
        {
            throw UnresolvedBoneException(
                raceContext,
                renderer,
                srcBone.name,
                srcBone.parent != null ? srcBone.parent.name : string.Empty,
                "part bone bind placement failed");
        }

        RegisterSkeletonBone(skeleton, joint.transform);
        RegisterAnimBoneRestPose(animRestLocal, joint.transform, raceContext);
        return joint.transform;
    }

    static void RegisterAnimBoneRestPose(
        Dictionary<Transform, Matrix4x4> animRestLocal,
        Transform bone,
        string raceContext)
    {
        Transform parent = bone.parent;
        if (parent == null)
            throw AnimBoneRestPoseMissingException(raceContext, bone, PartSkeletonSource);
        if (!animRestLocal.TryGetValue(parent, out Matrix4x4 parentRest))
            throw AnimBoneRestPoseMissingException(raceContext, parent, PartSkeletonSource);
        Matrix4x4 local = Matrix4x4.TRS(bone.localPosition, bone.localRotation, bone.localScale);
        animRestLocal[bone] = parentRest * local;
    }

    static Transform ResolvePartBoneDonorParent(
        Dictionary<string, Transform> skeleton,
        Transform animRoot,
        Transform srcBone,
        SkinnedMeshRenderer renderer,
        string raceContext,
        bool faceOrHair,
        Transform bodyHead,
        Dictionary<Transform, Matrix4x4> animRestLocal)
    {
        Transform srcParent = srcBone.parent;
        // MOrc _bh (and similar) hang long Dummy* chains off part-joint parents like Bone13; drive
        // every cosmetic Dummy onto the anim skull so sit clips cannot leave hair on the spine map.
        if (IsHairRenderer(renderer)
            && faceOrHair
            && bodyHead != null
            && IsCosmeticHairDummyBone(srcBone.name))
            return bodyHead;

        Transform walk = srcBone.parent;
        while (walk != null && IsPartMeshBone(walk, renderer) && !IsSkinnedBindBone(walk, renderer))
        {
            if (TryFindDuplicateBone(skeleton, walk, out Transform mappedParent))
                return mappedParent;
            if (TryFindMappedBone(skeleton, walk.name, out mappedParent))
                return mappedParent;
            walk = walk.parent;
        }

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
                    raceContext,
                    faceOrHair,
                    bodyHead,
                    animRestLocal);
            }
        }

        if (faceOrHair && bodyHead != null)
            return bodyHead;

        throw UnresolvedBoneException(
            raceContext,
            renderer,
            srcBone.name,
            srcBone.parent != null ? srcBone.parent.name : string.Empty,
            "part bone parent not on body skeleton");
    }

    /// <summary>
    /// Part joint local under a body parent: donorRestWorld<sup>-1</sup> × partBoneBindWorld.
    /// Donor rest world comes only from <see cref="CaptureRestLocal"/> (anim prefab pose), never live bones.
    /// </summary>
    static bool TryPlacePartBoneJointFromBind(
        SkinnedMeshRenderer partRenderer,
        Transform srcBone,
        Transform donorParent,
        Transform dstJoint,
        Transform animRoot,
        Dictionary<Transform, Matrix4x4> animRestLocal,
        string raceContext)
    {
        if (partRenderer == null || srcBone == null || donorParent == null || dstJoint == null || animRoot == null)
            return false;
        if (!TryBindWorld(partRenderer, srcBone, out Matrix4x4 boneBindWorld))
            return false;
        if (!TryAnimBoneRestWorld(animRoot, animRestLocal, donorParent, out Matrix4x4 donorRestWorld))
        {
            if (raceContext != null)
                throw AnimBoneRestPoseMissingException(raceContext, donorParent, PartSkeletonSource);
            return false;
        }

        Matrix4x4 local = donorRestWorld.inverse * boneBindWorld;
        if (!TryDecomposeHairLocal(local, out Vector3 pos, out Quaternion rot, out Vector3 scale))
            return false;
        dstJoint.localPosition = pos;
        dstJoint.localRotation = rot;
        dstJoint.localScale = SanitizeHairScale(scale);
        return true;
    }
}