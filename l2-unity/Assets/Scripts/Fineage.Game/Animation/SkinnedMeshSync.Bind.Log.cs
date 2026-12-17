using System;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    const string BoneBindingSource = "SkinnedMeshSync.Sync.Core.cs";

    static string MeshLabel(SkinnedMeshRenderer renderer)
    {
        if (renderer == null)
            throw new ArgumentNullException(nameof(renderer));
        Mesh mesh = renderer.sharedMesh;
        return mesh != null ? mesh.name : renderer.name;
    }

    static SkinnedMeshBoneBindingException UnresolvedBoneException(
        string raceContext,
        SkinnedMeshRenderer renderer,
        string boneName,
        string parentBoneName,
        string reason)
    {
        if (raceContext == null)
            throw new ArgumentNullException(nameof(raceContext));
        if (renderer == null)
            throw new ArgumentNullException(nameof(renderer));
        if (boneName == null)
            throw new ArgumentNullException(nameof(boneName));
        if (reason == null)
            throw new ArgumentNullException(nameof(reason));
        string mesh = MeshLabel(renderer);
        return new SkinnedMeshBoneBindingException(
            raceContext,
            mesh,
            renderer.name,
            boneName,
            parentBoneName,
            BoneBindingSource,
            "[SkinnedMeshSync] unresolved bone race=" + raceContext +
            " mesh=" + mesh +
            " smr=" + renderer.name +
            " bone=" + boneName +
            " parent=" + parentBoneName +
            " reason=" + reason);
    }

    static SkinnedMeshBoneBindingException UnresolvedRootBoneException(
        string raceContext,
        SkinnedMeshRenderer renderer,
        string rootBoneName)
    {
        if (raceContext == null)
            throw new ArgumentNullException(nameof(raceContext));
        if (renderer == null)
            throw new ArgumentNullException(nameof(renderer));
        if (rootBoneName == null)
            throw new ArgumentNullException(nameof(rootBoneName));
        string mesh = MeshLabel(renderer);
        return new SkinnedMeshBoneBindingException(
            raceContext,
            mesh,
            renderer.name,
            rootBoneName,
            null,
            BoneBindingSource,
            "[SkinnedMeshSync] unresolved rootBone race=" + raceContext +
            " mesh=" + mesh +
            " smr=" + renderer.name +
            " rootBone=" + rootBoneName);
    }

    static SkinnedMeshBoneBindingException ZeroBoneHitsException(
        string raceContext,
        SkinnedMeshRenderer renderer)
    {
        if (raceContext == null)
            throw new ArgumentNullException(nameof(raceContext));
        if (renderer == null)
            throw new ArgumentNullException(nameof(renderer));
        string mesh = MeshLabel(renderer);
        return new SkinnedMeshBoneBindingException(
            raceContext,
            mesh,
            renderer.name,
            string.Empty,
            string.Empty,
            BoneBindingSource,
            "[SkinnedMeshSync] no skeleton bones matched race=" + raceContext +
            " mesh=" + mesh +
            " smr=" + renderer.name);
    }

    static SkinnedMeshBoneBindingException AnimBoneRestPoseMissingException(
        string raceContext,
        Transform bone,
        string sourcePath)
    {
        if (raceContext == null)
            throw new ArgumentNullException(nameof(raceContext));
        if (sourcePath == null)
            throw new ArgumentNullException(nameof(sourcePath));
        string boneName = bone != null ? bone.name : "(null)";
        return new SkinnedMeshBoneBindingException(
            raceContext,
            string.Empty,
            string.Empty,
            boneName,
            string.Empty,
            sourcePath,
            "[SkinnedMeshSync] anim skeleton rest pose missing race=" + raceContext +
            " bone=" + boneName +
            " path=" + sourcePath);
    }

    static SkinnedMeshBoneBindingException AnimRestCacheAlreadyCapturedException(Transform animRoot, string sourcePath)
    {
        if (sourcePath == null)
            throw new ArgumentNullException(nameof(sourcePath));
        string race = animRoot != null ? animRoot.name : "(null)";
        string objectPath = DescribeHierarchyPath(animRoot);
        return new SkinnedMeshBoneBindingException(
            race,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            sourcePath,
            "[SkinnedMeshSync] anim rest cache already captured race=" + race +
            " object=" + objectPath +
            " path=" + sourcePath);
    }

    static SkinnedMeshBoneBindingException AnimRestCacheMissingException(Transform animRoot, string sourcePath)
    {
        if (sourcePath == null)
            throw new ArgumentNullException(nameof(sourcePath));
        string race = animRoot != null ? animRoot.name : "(null)";
        string objectPath = DescribeHierarchyPath(animRoot);
        return new SkinnedMeshBoneBindingException(
            race,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            sourcePath,
            "[SkinnedMeshSync] anim rest cache missing race=" + race +
            " object=" + objectPath +
            " path=" + sourcePath);
    }

    static string DescribeHierarchyPath(Transform node)
    {
        if (node == null)
            return "(null)";
        var parts = new System.Collections.Generic.List<string>(8);
        for (Transform walk = node; walk != null; walk = walk.parent)
            parts.Add(walk.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}