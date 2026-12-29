using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    const string PartSkeletonSource = "SkinnedMeshSync.PartSkeleton.cs";

    static void RegisterSkeletonBone(
        Dictionary<string, Transform> skeleton,
        HashSet<Transform> masterBoneSet,
        Transform bone)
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

        masterBoneSet?.Add(bone);
    }

    static bool TryFindExactBone(Dictionary<string, Transform> skeleton, string boneName, out Transform donor)
    {
        donor = null;
        if (skeleton == null || string.IsNullOrEmpty(boneName))
            return false;
        return skeleton.TryGetValue(boneName, out donor);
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
    /// Interlude armor and hair meshes may list extra cosmetic bones (e.g. MOrc <c>Sword Bone</c>)
    /// that are not on the anim FBX but are parented under bones that are. Replicate bind-pose
    /// locals under the mapped body parent using part-mesh bindposes (never posed anim transforms).
    /// </summary>
    static Transform EnsurePartBoneOnAnimSkeleton(
        Dictionary<string, Transform> skeleton,
        HashSet<Transform> masterBoneSet,
        Transform animRoot,
        Transform srcBone,
        SkinnedMeshRenderer renderer,
        string raceContext,
        bool faceOrHair,
        Transform bodyHead,
        Dictionary<Transform, Matrix4x4> animRestLocal)
    {
        if (srcBone == null)
            throw UnresolvedBoneException(raceContext, renderer, "(null)", string.Empty, "null part bone");
        if (animRoot == null)
            throw UnresolvedBoneException(raceContext, renderer, srcBone.name, string.Empty, "missing anim root");

        if (TryFindBoneByNameAndParent(skeleton, animRoot, renderer, srcBone, out Transform mapped))
            return mapped;

        Transform donorParent = ResolvePartBoneDonorParent(
            skeleton,
            masterBoneSet,
            animRoot,
            srcBone,
            renderer,
            raceContext,
            faceOrHair,
            bodyHead,
            animRestLocal);

        var joint = new GameObject(srcBone.name);
        joint.transform.SetParent(donorParent, false);
        SkinnedMeshSync owningSync = animRoot.GetComponent<SkinnedMeshSync>();
        owningSync?.RegisterSynthesizedPartBone(joint.transform);
        if (!TryPlacePartBoneJointFromBind(
                renderer,
                srcBone,
                donorParent,
                joint.transform,
                animRoot,
                animRestLocal,
                faceOrHair,
                raceContext))
        {
            throw UnresolvedBoneException(
                raceContext,
                renderer,
                srcBone.name,
                srcBone.parent != null ? srcBone.parent.name : string.Empty,
                "part bone bind placement failed");
        }

        RegisterSkeletonBone(skeleton, masterBoneSet, joint.transform);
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
        HashSet<Transform> masterBoneSet,
        Transform animRoot,
        Transform srcBone,
        SkinnedMeshRenderer renderer,
        string raceContext,
        bool faceOrHair,
        Transform bodyHead,
        Dictionary<Transform, Matrix4x4> animRestLocal)
    {
        Transform walk = srcBone.parent;
        while (walk != null && IsPartMeshBone(walk, renderer) && !IsSkinnedBindBone(walk, renderer))
        {
            if (TryFindBoneByNameAndParent(skeleton, animRoot, renderer, walk, out Transform mappedParent))
                return mappedParent;
            walk = walk.parent;
        }

        if (walk != null)
        {
            if (TryFindBoneByNameAndParent(skeleton, animRoot, renderer, walk, out Transform mappedParent))
                return mappedParent;
            if (IsSkinnedBindBone(walk, renderer))
            {
                return EnsurePartBoneOnAnimSkeleton(
                    skeleton,
                    masterBoneSet,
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
    /// Places a synthesized cosmetic part joint under <paramref name="donorParent"/>.
    /// Uses exact part-mesh bindpose math (<c>bindpose[parent] * inv(bindpose[child])</c>).
    /// For face/hair parts, refuses posed <paramref name="animRestLocal"/> fallback and fails loudly.
    /// </summary>
    static bool TryPlacePartBoneJointFromBind(
        SkinnedMeshRenderer partRenderer,
        Transform srcBone,
        Transform donorParent,
        Transform dstJoint,
        Transform animRoot,
        Dictionary<Transform, Matrix4x4> animRestLocal,
        bool faceOrHair,
        string raceContext)
    {
        if (partRenderer == null || srcBone == null || donorParent == null || dstJoint == null || animRoot == null)
            return false;

        if (srcBone.parent != null
            && TryRelativeBindMatrix(partRenderer, srcBone.parent, srcBone, out Matrix4x4 bindLocal))
        {
            if (!TryDecomposeLocalMatrix(bindLocal, out Vector3 bPos, out Quaternion bRot, out Vector3 bScale, out string reason))
            {
                throw new InvalidOperationException(
                    "[SkinnedMeshSync] invalid relative bind matrix for part=" + partRenderer.name
                    + " bone=" + srcBone.name + " parent=" + srcBone.parent.name + ": " + reason);
            }
            dstJoint.localPosition = bPos;
            dstJoint.localRotation = bRot;
            dstJoint.localScale = SanitizeBoneScale(bScale);
            return true;
        }

        if (faceOrHair)
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] bind-critical face/hair bone '" + srcBone.name
                + "' on part='" + partRenderer.name
                + "' has no parent bindpose in sharedMesh (refusing posed animRestLocal fallback)");
        }

        if (!TryBindWorld(partRenderer, srcBone, out Matrix4x4 boneBindWorld))
            return false;
        if (!TryAnimBoneRestWorld(animRoot, animRestLocal, donorParent, out Matrix4x4 donorRestWorld))
        {
            if (raceContext != null)
                throw AnimBoneRestPoseMissingException(raceContext, donorParent, PartSkeletonSource);
            return false;
        }

        Matrix4x4 local = donorRestWorld.inverse * boneBindWorld;
        if (!TryDecomposeLocalMatrix(local, out Vector3 pos, out Quaternion rot, out Vector3 scale, out string fallbackReason))
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] invalid rest-world matrix for part=" + partRenderer.name
                + " bone=" + srcBone.name + ": " + fallbackReason);
        }
        dstJoint.localPosition = pos;
        dstJoint.localRotation = rot;
        dstJoint.localScale = SanitizeBoneScale(scale);
        return true;
    }

    /// <summary>
    /// Creates or reuses an owned lightweight child proxy Transform under <paramref name="donorBone"/>
    /// with the exact local matrix <paramref name="localMatrix"/>.
    /// Throws on invalid/sheared/reflected matrices instead of silently falling back to identity.
    /// </summary>
    static Transform EnsureBindOffsetProxy(
        Transform donorBone,
        string proxyName,
        Matrix4x4 localMatrix,
        List<Transform> ownedProxies)
    {
        if (!TryDecomposeLocalMatrix(localMatrix, out Vector3 pos, out Quaternion rot, out Vector3 scale, out string reason))
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] cannot decompose bind-offset proxy '" + proxyName
                + "' under donor='" + (donorBone != null ? donorBone.name : "(null)") + "': " + reason);
        }

        Transform proxy = EnsureOwnedProxyTransform(donorBone, proxyName, ownedProxies);
        proxy.localPosition = pos;
        proxy.localRotation = rot;
        proxy.localScale = SanitizeBoneScale(scale);
        return proxy;
    }

    static Transform EnsureBindOffsetProxy(
        Transform donorBone,
        string proxyName,
        Vector3 localPosition,
        Quaternion localRotation,
        List<Transform> ownedProxies)
    {
        if (float.IsNaN(localPosition.x) || float.IsNaN(localPosition.y) || float.IsNaN(localPosition.z)
            || float.IsNaN(localRotation.x) || float.IsNaN(localRotation.y)
            || float.IsNaN(localRotation.z) || float.IsNaN(localRotation.w))
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] NaN transform for proxy '" + proxyName
                + "' under donor='" + (donorBone != null ? donorBone.name : "(null)") + "'");
        }

        Transform proxy = EnsureOwnedProxyTransform(donorBone, proxyName, ownedProxies);
        proxy.localPosition = localPosition;
        proxy.localRotation = localRotation;
        proxy.localScale = Vector3.one;
        return proxy;
    }

    static Transform EnsureOwnedProxyTransform(
        Transform donorBone,
        string proxyName,
        List<Transform> ownedProxies)
    {
        Transform existing = FindLiveChild(donorBone, proxyName);
        if (existing != null && IsProxyOwnedByOtherLiveRenderer(existing, ownedProxies))
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] proxy '" + proxyName + "' under '" + donorBone.name
                + "' is still owned by another live renderer (previous owner was not pruned)");
        }

        Transform proxy = existing;
        if (proxy == null)
        {
            if (ownedProxies is OwnedProxyList list)
            {
                proxy = list.Owner.CreateOwnedProxy(donorBone, proxyName);
            }
            else
            {
                proxy = new GameObject(proxyName).transform;
                proxy.SetParent(donorBone, false);
            }
        }
        if (ownedProxies != null && !ownedProxies.Contains(proxy))
            ownedProxies.Add(proxy);
        return proxy;
    }
}
