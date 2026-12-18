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
        Transform gearContainer,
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
                donor = CoerceHairDummyDonorOntoSkull(
                    renderer, src, donor, faceOrHair, bodyHead, animRoot, animRestLocal, raceContext);
                mapped[b] = donor;
                hits++;
                continue;
            }

            if (AllowsSynthesizedPartBones(renderer, animRoot, gearContainer) && IsPartMeshBone(src, renderer))
            {
                donor = EnsurePartBoneOnAnimSkeleton(
                    skeleton, animRoot, src, renderer, raceContext, faceOrHair, bodyHead, animRestLocal);
                mapped[b] = donor;
                hits++;
                continue;
            }

            throw UnresolvedBoneException(
                raceContext,
                renderer,
                src.name,
                src.parent != null ? src.parent.name : string.Empty,
                "bone not on body skeleton");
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

        // Hair (_ah/_bh) with a duplicate Bip01 armature must fully remap; head-bind shortcut is for face only.
        if (faceOrHair && bodyHead != null && !IsHairRenderer(renderer)
            && TryDriveRootWeightedFaceFromHead(renderer, srcBones, mapped, bodyHead))
            return;

        renderer.bones = mapped;
        if (sourceRoot != null)
        {
            if (TryFindMappedBone(skeleton, sourceRoot.name, out Transform mappedRoot))
            {
                renderer.rootBone = mappedRoot;
            }
            else if (AllowsSynthesizedPartBones(renderer, animRoot, gearContainer) && IsPartMeshBone(sourceRoot, renderer))
            {
                renderer.rootBone = EnsurePartBoneOnAnimSkeleton(
                    skeleton, animRoot, sourceRoot, renderer, raceContext, faceOrHair, bodyHead, animRestLocal);
            }
            else
            {
                throw UnresolvedBoneException(
                    raceContext,
                    renderer,
                    sourceRoot.name,
                    sourceRoot.parent != null ? sourceRoot.parent.name : string.Empty,
                    "root bone not on body skeleton");
            }
        }

        renderer.updateWhenOffscreen = true;
    }
}