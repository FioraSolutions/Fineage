using UnityEngine;

/// <summary>
/// EditMode skill/cast fixtures must record a bare-pawn motion rig the same way production spawn does via
/// <see cref="MotionGraphAvatar.EnsureForBarePawn"/> (see <see cref="EditModeMotionPipelineSpawnPathEditModeTests"/>).
/// </summary>
public static class EditModeMotionPipelineHarness
{
    /// <summary>
    /// Ensures a minimal bone hierarchy and calls <see cref="MotionGraphAvatar.Ensure"/> so cast-graph and
    /// motion-pipeline code sees a recorded rig (parity with <see cref="SharedMotionPipelineEditModeTests"/>).
    /// </summary>
    public static void EnsureBarePawnRig(BaseAnimationController body)
    {
        if (body == null)
            throw new System.ArgumentNullException(nameof(body));
        EnsureBarePawnRig(body.GetComponent<Animator>());
    }

    /// <summary>
    /// Ensures a minimal bone hierarchy and calls <see cref="MotionGraphAvatar.Ensure"/>.
    /// </summary>
    public static void EnsureBarePawnRig(Animator animator)
    {
        if (animator == null)
            throw new System.ArgumentNullException(nameof(animator));

        Transform root = animator.transform;
        if (root.Find("Bone") == null)
        {
            var bone = new GameObject("Bone");
            bone.transform.SetParent(root, false);
        }

        MotionGraphAvatar.Ensure(animator);
    }
}