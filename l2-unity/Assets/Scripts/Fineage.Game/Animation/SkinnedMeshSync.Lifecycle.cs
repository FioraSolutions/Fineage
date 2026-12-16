using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    // Bone bind, relative to this anim root. Captured before the Animator
    // leaves the imported pose. Face FBX rest poses (FOrc head) do not match
    // the body skeleton; retarget uses this instead of the live pose.
    Dictionary<Transform, Matrix4x4> _restLocal;

    public bool IsAnimRestPoseCaptured => _restLocal != null && _restLocal.Count > 0;

    void Start()
    {
        SyncMesh();
    }

    /// <summary>
    /// Capture anim-hierarchy rest pose once, before gameplay animation or gear bind remap.
    /// Called from <see cref="CaptureAnimRestPose(UnityEngine.GameObject)"/> at actor spawn.
    /// </summary>
    public void CaptureAnimRestPose()
    {
        if (_restLocal != null && _restLocal.Count > 0)
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] anim rest cache already captured object="
                + DescribeHierarchyPath(transform));
        }

        CaptureRestLocal();
    }

    /// <summary>Spawn entry: find <see cref="SkinnedMeshSync"/> under the actor and capture rest pose.</summary>
    public static void CaptureAnimRestPose(GameObject actorRoot)
    {
        RequireSkinnedMeshSync(actorRoot).CaptureAnimRestPose();
    }

    /// <summary>Capture once when <see cref="SkinnedMeshSync"/> is present; no-op when already captured or absent.</summary>
    public static void EnsureAnimRestPoseCaptured(GameObject actorRoot)
    {
        if (actorRoot == null)
            return;
        SkinnedMeshSync sync = actorRoot.GetComponentInChildren<SkinnedMeshSync>(true);
        if (sync == null || sync.IsAnimRestPoseCaptured)
            return;
        sync.CaptureAnimRestPose();
    }

    /// <summary>Capture rest (when missing) and remap gear SMRs — same contract as spawn + <see cref="SyncMesh"/>.</summary>
    public static void BindGearMeshes(GameObject actorRoot)
    {
        SkinnedMeshSync sync = RequireSkinnedMeshSync(actorRoot);
        if (!sync.IsAnimRestPoseCaptured)
            sync.CaptureAnimRestPose();
        sync.SyncMesh();
    }

    static SkinnedMeshSync RequireSkinnedMeshSync(GameObject actorRoot)
    {
        if (actorRoot == null)
            throw new ArgumentNullException(nameof(actorRoot));
        SkinnedMeshSync sync = actorRoot.GetComponentInChildren<SkinnedMeshSync>(true);
        if (sync == null)
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] actor has no SkinnedMeshSync component object="
                + DescribeHierarchyPath(actorRoot.transform));
        }

        return sync;
    }

    static string DescribeHierarchyPath(Transform node)
    {
        if (node == null)
            return "(null)";
        var parts = new List<string>(8);
        for (Transform walk = node; walk != null; walk = walk.parent)
            parts.Add(walk.name);
        parts.Reverse();
        var sb = new StringBuilder();
        for (int i = 0; i < parts.Count; i++)
        {
            if (i > 0)
                sb.Append('/');
            sb.Append(parts[i]);
        }

        return sb.ToString();
    }

    void CaptureRestLocal()
    {
        _restLocal = new Dictionary<Transform, Matrix4x4>(128);
        Matrix4x4 toRoot = transform.worldToLocalMatrix;
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform bone = all[i];
            if (bone != null)
                _restLocal[bone] = toRoot * bone.localToWorldMatrix;
        }
    }

    public void SyncMesh()
    {
        if (_restLocal == null || _restLocal.Count == 0)
        {
            throw new InvalidOperationException(
                "[SkinnedMeshSync] anim rest cache missing object="
                + DescribeHierarchyPath(transform)
                + " path=SkinnedMeshSync.Lifecycle.cs");
        }

        Transform gearContainer = transform.parent;
        if (gearContainer == null)
            return;

        // Skeleton = anim hierarchy transforms. Never copy bones[] from a placeholder SMR
        // (boots-only bone list → torso collapse / "gingerbread").
        Dictionary<string, Transform> skeleton = BuildSkeletonMap(transform);
        if (skeleton.Count == 0)
            return;

        if (_rootSkinnedRenderer == null)
            _rootSkinnedRenderer = FindRootBoneHint(transform);

        List<SkinnedMeshRenderer> destinations = CollectGearSkinnedMeshes(gearContainer, transform);
        _destSkinnedRenderer = destinations.ToArray();

        string raceContext = transform != null ? transform.name : "unknown";
        for (int i = 0; i < destinations.Count; i++)
            RemapToSkeleton(destinations[i], skeleton, _rootSkinnedRenderer, transform, raceContext);

        L2ActorMeshPolicy.DisableSkeletonPlaceholders(transform);
        L2ActorMeshPolicy.DisableAlphaOverlays(gearContainer);
    }

    static List<SkinnedMeshRenderer> CollectGearSkinnedMeshes(Transform gearContainer, Transform animRoot)
    {
        var dest = new List<SkinnedMeshRenderer>(16);
        for (int i = 0; i < gearContainer.childCount; i++)
        {
            Transform child = gearContainer.GetChild(i);
            if (child == animRoot)
                continue;

            SkinnedMeshRenderer[] renderers = child.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                SkinnedMeshRenderer smr = renderers[r];
                if (smr != null)
                    dest.Add(smr);
            }
        }
        return dest;
    }
}