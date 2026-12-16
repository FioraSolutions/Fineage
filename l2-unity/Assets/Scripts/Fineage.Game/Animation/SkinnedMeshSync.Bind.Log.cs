using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    const string BoneBindingSource = "SkinnedMeshSync.Sync.Core.cs";

    static string MeshLabel(SkinnedMeshRenderer renderer)
    {
        if (renderer == null)
            return "(null-renderer)";
        Mesh mesh = renderer.sharedMesh;
        return mesh != null ? mesh.name : renderer.name;
    }

    static void ThrowUnresolvedBone(
        string raceContext,
        SkinnedMeshRenderer renderer,
        string boneName,
        string parentBoneName,
        string reason)
    {
        string mesh = MeshLabel(renderer);
        string smr = renderer != null ? renderer.name : "(null)";
        throw new SkinnedMeshBoneBindingException(
            raceContext ?? "unknown",
            mesh,
            smr,
            boneName ?? "(null)",
            parentBoneName ?? "(null)",
            BoneBindingSource,
            "[SkinnedMeshSync] unresolved bone race=" + (raceContext ?? "unknown") +
            " mesh=" + mesh +
            " smr=" + smr +
            " bone=" + (boneName ?? "(null)") +
            " parent=" + (parentBoneName ?? "(null)") +
            " reason=" + reason);
    }

    static void ThrowUnresolvedRootBone(string raceContext, SkinnedMeshRenderer renderer, string rootBoneName)
    {
        string mesh = MeshLabel(renderer);
        string smr = renderer != null ? renderer.name : "(null)";
        throw new SkinnedMeshBoneBindingException(
            raceContext ?? "unknown",
            mesh,
            smr,
            rootBoneName ?? "(null)",
            null,
            BoneBindingSource,
            "[SkinnedMeshSync] unresolved rootBone race=" + (raceContext ?? "unknown") +
            " mesh=" + mesh +
            " smr=" + smr +
            " rootBone=" + (rootBoneName ?? "(null)"));
    }

    static void ThrowZeroBoneHits(string raceContext, SkinnedMeshRenderer renderer)
    {
        string mesh = MeshLabel(renderer);
        string smr = renderer != null ? renderer.name : "(null)";
        throw new SkinnedMeshBoneBindingException(
            raceContext ?? "unknown",
            mesh,
            smr,
            null,
            null,
            BoneBindingSource,
            "[SkinnedMeshSync] no skeleton bones matched race=" + (raceContext ?? "unknown") +
            " mesh=" + mesh +
            " smr=" + smr);
    }
}