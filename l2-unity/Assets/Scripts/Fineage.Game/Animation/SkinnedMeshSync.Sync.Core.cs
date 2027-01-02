using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    static void RemapToSkeleton(
        SkinnedMeshRenderer renderer,
        Dictionary<string, Transform> skeleton,
        HashSet<Transform> masterBoneSet,
        SkinnedMeshRenderer skeletonMesh,
        Transform animRoot,
        Transform gearContainer,
        string raceContext,
        Dictionary<Transform, Matrix4x4> animRestLocal,
        List<Transform> ownedProxies)
    {
        if (renderer == null)
            return;

        Transform[] srcBones = renderer.bones;
        if (srcBones == null || srcBones.Length == 0)
            return;

        // P1.1: Strict Transform-identity idempotency guard against real master skeleton + owned proxies.
        var ownedSet = ownedProxies != null && ownedProxies.Count > 0
            ? new HashSet<Transform>(ownedProxies)
            : null;
        if (AreAllBonesBound(srcBones, masterBoneSet, ownedSet))
            return;

        Transform sourceRoot = renderer.rootBone;
        bool faceOrHair = IsFaceOrHairRenderer(renderer);
        Transform bodyHead = null;
        if (faceOrHair)
        {
            if (!TryFindBone(skeleton, "Bip01_head", out bodyHead))
                TryFindBone(skeleton, "Bip01 Head", out bodyHead);
        }

        string partKey = PartRigMetadata.CanonicalPartKey(renderer.name);
        PartRigMetadata.TryGetPart(partKey, out PartRigEntry rigMeta);

        // Rig Class 1: IndependentAttachedSkeleton (explicit metadata + attachmentTarget required).
        if (!TryClassifyRig(renderer, srcBones, rigMeta, out bool isIndependent))
            return;
        if (isIndependent)
        {
            AttachIndependentSkeleton(
                renderer, srcBones, skeleton, rigMeta, partKey, raceContext, ownedProxies);
            return;
        }

        // Rig Class 2: SharedBodySkeleton — strict (Name, Parent) bone matching.
        bool rootWeightedToHead = rigMeta != null && rigMeta.rootWeightedToHead;
        int partHeadIndex = -1;
        if (rootWeightedToHead)
        {
            if (bodyHead == null)
            {
                throw new InvalidOperationException(
                    "[SkinnedMeshSync] rootWeightedToHead mesh='" + renderer.name
                    + "' requires Bip01_head on master skeleton (race=" + raceContext + ")");
            }
            partHeadIndex = FindHeadBoneIndex(srcBones);
            if (partHeadIndex < 0)
            {
                throw new InvalidOperationException(
                    "[SkinnedMeshSync] rootWeightedToHead mesh='" + renderer.name
                    + "' is missing Bip01_head in its own bones[] (race=" + raceContext + ")");
            }
        }

        Transform[] mapped = new Transform[srcBones.Length];
        int hits = 0;
        for (int b = 0; b < srcBones.Length; b++)
        {
            Transform src = srcBones[b];
            if (src == null)
                throw UnresolvedBoneException(raceContext, renderer, "(null)", string.Empty, "null bind bone in mesh");

            if (IsBoundBone(src, masterBoneSet, ownedSet))
            {
                mapped[b] = src;
                hits++;
                continue;
            }

            // P1.3: Strict rootWeightedToHead — never silently fall through to regular Bip01 mapping.
            if (rootWeightedToHead && IsSkeletonRootName(src.name))
            {
                if (!TryRelativeBindMatrix(renderer, partHeadIndex, b, out Matrix4x4 headToRoot))
                {
                    throw new InvalidOperationException(
                        "[SkinnedMeshSync] rootWeightedToHead mesh='" + renderer.name
                        + "' bone='" + src.name
                        + "' failed TryRelativeBindMatrix(partHeadIndex=" + partHeadIndex + ", bip01Index=" + b + ")");
                }
                mapped[b] = EnsureBindOffsetProxy(
                    bodyHead,
                    HeadProxyPrefix + partKey + "_" + src.name,
                    headToRoot,
                    ownedProxies);
                hits++;
                continue;
            }

            if (TryFindBoneByNameAndParent(skeleton, animRoot, renderer, src, out Transform donor))
            {
                if (rigMeta != null && rigMeta.TryGetBoneRebase(src.name, out PartBoneRebaseEntry rebase))
                {
                    mapped[b] = EnsureBindOffsetProxy(
                        donor,
                        RebaseProxyPrefix + partKey + "_" + src.name,
                        rebase.Position,
                        rebase.Rotation,
                        ownedProxies);
                }
                else
                {
                    mapped[b] = donor;
                }
                hits++;
                continue;
            }

            if (AllowsSynthesizedPartBones(renderer, animRoot, gearContainer) && IsPartMeshBone(src, renderer))
            {
                donor = EnsurePartBoneOnAnimSkeleton(
                    skeleton, masterBoneSet, animRoot, src, renderer, raceContext, faceOrHair, bodyHead, animRestLocal);
                mapped[b] = donor;
                hits++;
                continue;
            }

            throw UnresolvedBoneException(
                raceContext,
                renderer,
                src.name,
                src.parent != null ? src.parent.name : string.Empty,
                "bone not on body skeleton (or parent mismatch)");
        }

        if (hits == 0)
            throw ZeroBoneHitsException(raceContext, renderer);

        renderer.bones = mapped;
        if (rootWeightedToHead)
        {
            renderer.rootBone = bodyHead;
            renderer.updateWhenOffscreen = true;
            return;
        }

        if (sourceRoot != null)
        {
            if (IsBoundBone(sourceRoot, masterBoneSet, ownedSet))
            {
                renderer.rootBone = sourceRoot;
            }
            else if (TryFindBoneByNameAndParent(skeleton, animRoot, renderer, sourceRoot, out Transform mappedRoot))
            {
                renderer.rootBone = mappedRoot;
            }
            else if (AllowsSynthesizedPartBones(renderer, animRoot, gearContainer) && IsPartMeshBone(sourceRoot, renderer))
            {
                renderer.rootBone = EnsurePartBoneOnAnimSkeleton(
                    skeleton, masterBoneSet, animRoot, sourceRoot, renderer, raceContext, faceOrHair, bodyHead, animRestLocal);
            }
            else
            {
                throw UnresolvedBoneException(
                    raceContext,
                    renderer,
                    sourceRoot.name,
                    sourceRoot.parent != null ? sourceRoot.parent.name : string.Empty,
                    "rootBone not on body skeleton");
            }
        }
        else if (mapped.Length > 0 && mapped[0] != null)
        {
            renderer.rootBone = ResolveRootBone(skeleton, skeletonMesh);
        }
    }

    static bool IsBoundBone(
        Transform bone,
        HashSet<Transform> masterBoneSet,
        HashSet<Transform> ownedSet)
    {
        if (bone == null)
            return false;
        return masterBoneSet.Contains(bone) || (ownedSet != null && ownedSet.Contains(bone));
    }

    static bool AreAllBonesBound(
        Transform[] bones,
        HashSet<Transform> masterBoneSet,
        HashSet<Transform> ownedSet)
    {
        if (bones == null || bones.Length == 0)
            return false;
        for (int i = 0; i < bones.Length; i++)
        {
            if (!IsBoundBone(bones[i], masterBoneSet, ownedSet))
                return false;
        }
        return true;
    }

    static bool TryClassifyRig(
        SkinnedMeshRenderer renderer,
        Transform[] srcBones,
        PartRigEntry rigMeta,
        out bool isIndependent)
    {
        if (rigMeta != null)
        {
            isIndependent = rigMeta.RigClass == PartRigClass.IndependentAttachedSkeleton;
            return true;
        }

        // If a mesh has zero Bip01* bones and no metadata entry, log loudly and skip this part rather than aborting spawn.
        bool hasAnyBip = false;
        for (int i = 0; i < srcBones.Length; i++)
        {
            Transform b = srcBones[i];
            if (b != null && b.name.StartsWith("Bip01", StringComparison.OrdinalIgnoreCase))
            {
                hasAnyBip = true;
                break;
            }
        }
        if (!hasAnyBip)
        {
            Debug.LogError(
                "[SkinnedMeshSync] mesh='" + renderer.name
                + "' has no Bip01* bones and no IndependentAttachedSkeleton entry in PartRigMetadata");
            isIndependent = false;
            return false;
        }
        isIndependent = false;
        return true;
    }

    /// <summary>
    /// Attaches an <see cref="PartRigClass.IndependentAttachedSkeleton"/> (e.g. FElf <c>hair01..13</c>)
    /// under its explicit metadata <c>attachParentBone</c> using the exact bind-space offset
    /// <c>inv(bodyAttachBind) * chainRootBind</c> and preserves child bind locals directly from
    /// <c>sharedMesh.bindposes</c>. Scoped per part key and tracked in <paramref name="ownedProxies"/>.
    /// </summary>
    static void AttachIndependentSkeleton(
        SkinnedMeshRenderer renderer,
        Transform[] srcBones,
        Dictionary<string, Transform> skeleton,
        PartRigEntry rigMeta,
        string partKey,
        string raceContext,
        List<Transform> ownedProxies)
    {
        if (rigMeta == null
            || rigMeta.AttachmentTarget == PartAttachmentTarget.None
            || string.IsNullOrEmpty(rigMeta.attachParentBone))
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] IndependentAttachedSkeleton mesh='" + renderer.name
                + "' is missing explicit attachmentTarget / attachParentBone in PartRigMetadata");
        }

        if (!TryFindMappedBone(skeleton, rigMeta.attachParentBone, out Transform attachParent))
        {
            throw UnresolvedBoneException(
                raceContext,
                renderer,
                rigMeta.attachParentBone,
                string.Empty,
                "independent rig attachParentBone not found on body skeleton");
        }

        var indexBySrc = new Dictionary<Transform, int>(srcBones.Length);
        for (int i = 0; i < srcBones.Length; i++)
        {
            if (srcBones[i] != null && !indexBySrc.ContainsKey(srcBones[i]))
                indexBySrc[srcBones[i]] = i;
        }

        Transform[] mapped = new Transform[srcBones.Length];
        Transform firstRoot = null;
        string prefix = ChainProxyPrefix + partKey + "_";

        for (int i = 0; i < srcBones.Length; i++)
        {
            mapped[i] = EnsureIndependentChainNode(
                i, srcBones, indexBySrc, mapped, renderer, attachParent, rigMeta, partKey, prefix, ownedProxies, ref firstRoot);
        }

        renderer.bones = mapped;
        renderer.rootBone = firstRoot != null ? firstRoot : attachParent;
        renderer.updateWhenOffscreen = true;
    }

    static Transform EnsureIndependentChainNode(
        int index,
        Transform[] srcBones,
        Dictionary<Transform, int> indexBySrc,
        Transform[] mapped,
        SkinnedMeshRenderer renderer,
        Transform attachParent,
        PartRigEntry rigMeta,
        string partKey,
        string prefix,
        List<Transform> ownedProxies,
        ref Transform firstRoot)
    {
        if (mapped[index] != null)
            return mapped[index];

        Transform src = srcBones[index];
        if (src == null)
            throw new InvalidOperationException("[SkinnedMeshSync] null bone at index " + index + " on independent mesh='" + partKey + "'");

        int parentIdx = -1;
        bool hasSkinnedParent = src.parent != null && indexBySrc.TryGetValue(src.parent, out parentIdx);
        if (!hasSkinnedParent)
        {
            Transform rootNode = EnsureBindOffsetProxy(
                attachParent, prefix + src.name, rigMeta.AttachPosition, rigMeta.AttachRotation, ownedProxies);
            mapped[index] = rootNode;
            if (firstRoot == null)
                firstRoot = rootNode;
            return rootNode;
        }

        Transform parentNode = EnsureIndependentChainNode(
            parentIdx, srcBones, indexBySrc, mapped, renderer, attachParent, rigMeta, partKey, prefix, ownedProxies, ref firstRoot);

        if (!TryRelativeBindMatrix(renderer, parentIdx, index, out Matrix4x4 relBind))
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] failed TryRelativeBindMatrix for independent part='" + partKey
                + "' parent='" + src.parent.name + "' child='" + src.name + "'");
        }
        if (!TryDecomposeLocalMatrix(relBind, out Vector3 pos, out Quaternion rot, out Vector3 scale, out string reason))
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] invalid relative bind transform for independent part='" + partKey
                + "' parent='" + src.parent.name + "' child='" + src.name + "': " + reason);
        }

        Transform node = FindLiveChild(parentNode, src.name);
        if (node == null)
        {
            node = ownedProxies is OwnedProxyList chainList
                ? chainList.Owner.CreateOwnedProxy(parentNode, src.name)
                : new GameObject(src.name).transform;
            if (!(ownedProxies is OwnedProxyList))
                node.SetParent(parentNode, false);
        }
        if (ownedProxies != null && !ownedProxies.Contains(node))
            ownedProxies.Add(node);

        node.localPosition = pos;
        node.localRotation = rot;
        node.localScale = SanitizeBoneScale(scale);

        mapped[index] = node;
        return node;
    }

    static int FindHeadBoneIndex(Transform[] bones)
    {
        if (bones == null)
            return -1;
        for (int i = 0; i < bones.Length; i++)
        {
            Transform b = bones[i];
            if (b == null || string.IsNullOrEmpty(b.name))
                continue;
            string n = b.name.Replace(' ', '_');
            if (n.Equals("Bip01_head", StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }
}
