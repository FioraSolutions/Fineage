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
        string raceContext,
        Dictionary<Transform, Matrix4x4> animRestLocal)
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
                throw UnresolvedBoneException(raceContext, renderer, "(null)", string.Empty, "null bind bone in mesh");

            Transform donor;
            if (TryFindDuplicateBone(skeleton, src, out donor)
                || TryFindMappedBone(skeleton, src.name, out donor))
            {
                mapped[b] = donor;
                hits++;
                continue;
            }

            donor = EnsurePartBoneOnAnimSkeleton(
                skeleton, animRoot, src, renderer, raceContext, faceOrHair, bodyHead, animRestLocal);
            mapped[b] = donor;
            hits++;
        }

        if (hits == 0)
        {
            if (faceOrHair && bodyHead != null)
            {
                AttachForeignHairChain(renderer, bodyHead, skeletonMesh);
                return;
            }

            throw ZeroBoneHitsException(raceContext, renderer);
        }

        if (faceOrHair && bodyHead != null
            && TryDriveRootWeightedFaceFromHead(renderer, srcBones, mapped, bodyHead))
            return;

        renderer.bones = mapped;
        if (sourceRoot != null)
        {
            if (TryFindMappedBone(skeleton, sourceRoot.name, out Transform mappedRoot))
                renderer.rootBone = mappedRoot;
            else
                renderer.rootBone = EnsurePartBoneOnAnimSkeleton(
                    skeleton, animRoot, sourceRoot, renderer, raceContext, faceOrHair, bodyHead, animRestLocal);
        }

        renderer.updateWhenOffscreen = true;
    }
}