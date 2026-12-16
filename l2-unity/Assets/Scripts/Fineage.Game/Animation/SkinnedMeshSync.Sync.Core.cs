using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    static void RemapToSkeleton(
        SkinnedMeshRenderer renderer,
        Dictionary<string, Transform> skeleton,
        SkinnedMeshRenderer skeletonMesh,
        Transform animRoot,
        string raceContext)
    {
        if (renderer == null)
            return;

        Transform[] srcBones = renderer.bones;
        if (srcBones == null || srcBones.Length == 0)
            return;

        Transform sourceRoot = renderer.rootBone;

        bool faceOrHair = IsFaceOrHairRenderer(renderer);
        Transform bodyHead = null;
        if (faceOrHair)
        {
            if (!TryFindBone(skeleton, "Bip01_head", out bodyHead))
                TryFindBone(skeleton, "Bip01 Head", out bodyHead);
        }

        Transform[] mapped = new Transform[srcBones.Length];
        int hits = 0;
        for (int b = 0; b < srcBones.Length; b++)
        {
            Transform src = srcBones[b];
            if (src == null)
                ThrowUnresolvedBone(raceContext, renderer, "(null)", null, "null bind bone in mesh");

            string parentName = src.parent != null ? src.parent.name : null;
            if (TryFindDuplicateBone(skeleton, src, out Transform donor)
                || TryFindMappedBone(skeleton, src.name, out donor)
                || (donor = EnsurePartBoneOnAnimSkeleton(skeleton, animRoot, src, renderer)) != null)
            {
                mapped[b] = donor;
                hits++;
                continue;
            }

            ThrowUnresolvedBone(raceContext, renderer, src.name, parentName, "no matching body skeleton bone");
        }

        if (hits == 0)
        {
            if (faceOrHair && bodyHead != null)
            {
                AttachForeignHairChain(renderer, bodyHead, skeletonMesh);
                return;
            }

            ThrowZeroBoneHits(raceContext, renderer);
        }

        if (faceOrHair && bodyHead != null
            && TryDriveRootWeightedFaceFromHead(renderer, srcBones, mapped, bodyHead))
            return;

        renderer.bones = mapped;
        if (sourceRoot != null)
        {
            if (TryFindMappedBone(skeleton, sourceRoot.name, out Transform mappedRoot)
                || (mappedRoot = EnsurePartBoneOnAnimSkeleton(skeleton, animRoot, sourceRoot, renderer)) != null)
                renderer.rootBone = mappedRoot;
            else
                ThrowUnresolvedRootBone(raceContext, renderer, sourceRoot.name);
        }

        renderer.updateWhenOffscreen = true;
    }
}