using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    static void RegisterSkeletonBone(Dictionary<string, Transform> skeleton, Transform bone)
    {
        if (skeleton == null || bone == null || string.IsNullOrEmpty(bone.name))
            return;
        if (!skeleton.ContainsKey(bone.name))
            skeleton[bone.name] = bone;
        string lower = bone.name.ToLowerInvariant();
        if (!skeleton.ContainsKey(lower))
            skeleton[lower] = bone;
    }

    static Transform FindBoneOnAnim(Transform animRoot, string boneName)
    {
        if (animRoot == null || string.IsNullOrEmpty(boneName))
            return null;
        Transform[] all = animRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t != null && string.Equals(t.name, boneName, System.StringComparison.Ordinal))
                return t;
        }
        return null;
    }

    static bool IsBoneUnderRenderer(Transform bone, SkinnedMeshRenderer renderer)
    {
        return bone != null && renderer != null && bone.IsChildOf(renderer.transform);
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
        SkinnedMeshRenderer renderer)
    {
        if (srcBone == null || animRoot == null)
            return null;

        if (TryFindMappedBone(skeleton, srcBone.name, out Transform mapped))
            return mapped;

        Transform onAnim = FindBoneOnAnim(animRoot, srcBone.name);
        if (onAnim != null)
        {
            RegisterSkeletonBone(skeleton, onAnim);
            return onAnim;
        }

        Transform srcParent = srcBone.parent;
        Transform donorParent = animRoot;
        if (srcParent != null)
        {
            if (TryFindMappedBone(skeleton, srcParent.name, out Transform mappedParent))
                donorParent = mappedParent;
            else if (IsBoneUnderRenderer(srcParent, renderer))
                donorParent = EnsurePartBoneOnAnimSkeleton(skeleton, animRoot, srcParent, renderer);
            else
                return null;
        }

        if (donorParent == null)
            return null;

        var joint = new GameObject(srcBone.name);
        joint.transform.SetParent(donorParent, false);
        joint.transform.localPosition = srcBone.localPosition;
        joint.transform.localRotation = srcBone.localRotation;
        joint.transform.localScale = srcBone.localScale;
        RegisterSkeletonBone(skeleton, joint.transform);
        return joint.transform;
    }
}