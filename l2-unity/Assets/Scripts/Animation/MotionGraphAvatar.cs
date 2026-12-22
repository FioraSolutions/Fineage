using System;
using UnityEngine;

/// <summary>
/// Imported L2 rigs have an Animator controller and no Avatar. The shared motion graph
/// binds stream handles, which need a valid generic avatar. Building that avatar is part
/// of binding the graph.
/// </summary>
public sealed class MotionGraphAvatar : MonoBehaviour
{
    Avatar _owned;
    Transform[] _rig;
    string[] _rigPaths;

    public static void Ensure(Animator animator)
    {
        if (animator == null)
            return;
        if (animator.avatar != null && animator.avatar.isValid)
        {
            // The avatar already matches this hierarchy (built earlier by this component, or imported
            // with the model). Record the rig once, before later binds can see attached weapons.
            RecordRig(animator);
            return;
        }

        bool enabled = animator.enabled;
        animator.enabled = false;
        Avatar built;
        try
        {
            built = AvatarBuilder.BuildGenericAvatar(animator.gameObject, "");
        }
        finally
        {
            animator.enabled = enabled;
        }

        if (built == null || !built.isValid)
        {
            DestroyAvatar(built);
            throw new InvalidOperationException(
                "[MotionPipeline] Animator '" + animator.name +
                "' has no Avatar — AvatarBuilder.BuildGenericAvatar did not produce a valid avatar, so the shared motion graph was not bound.");
        }

        built.hideFlags = HideFlags.HideAndDontSave;
        animator.avatar = built;
        if (animator.isActiveAndEnabled)
            animator.Rebind();

        MotionGraphAvatar host = animator.GetComponent<MotionGraphAvatar>();
        if (host == null)
            host = animator.gameObject.AddComponent<MotionGraphAvatar>();
        host._owned = built;
        RecordRig(animator);
    }

    /// <summary>
    /// Transforms that belong to the avatar rig: everything under the Animator when its avatar was
    /// bound. Weapons, shields and FX attached to bones afterwards are not part of the rig; the
    /// generic avatar never streams them, so a stream handle bound to them cannot be resolved.
    /// </summary>
    static void RecordRig(Animator animator)
    {
        MotionGraphAvatar host = animator.GetComponent<MotionGraphAvatar>();
        if (host == null)
            host = animator.gameObject.AddComponent<MotionGraphAvatar>();
        if (host._rig != null)
            return;
        host._rig = animator.GetComponentsInChildren<Transform>(true);
        host._rigPaths = new string[host._rig.Length];
        for (int i = 0; i < host._rig.Length; i++)
            host._rigPaths[i] = PathOf(host._rig[i], animator.transform);
    }

    /// <summary>Paths (relative to the Animator) of <see cref="RigOf"/>, same order.</summary>
    public static string[] RigPathsOf(Animator animator)
    {
        if (animator == null)
            return null;
        MotionGraphAvatar host = animator.GetComponent<MotionGraphAvatar>();
        return host != null ? host._rigPaths : null;
    }

    static string PathOf(Transform t, Transform root)
    {
        if (t == root)
            return root.name;
        string path = t.name;
        Transform p = t.parent;
        while (p != null && p != root)
        {
            path = p.name + "/" + path;
            p = p.parent;
        }
        return path;
    }

    /// <summary>Rig transforms recorded when the avatar was bound, or null when none was recorded.</summary>
    public static Transform[] RigOf(Animator animator)
    {
        if (animator == null)
            return null;
        MotionGraphAvatar host = animator.GetComponent<MotionGraphAvatar>();
        return host != null ? host._rig : null;
    }

    void OnDestroy()
    {
        if (_owned == null)
            return;
        Avatar owned = _owned;
        _owned = null;
        DestroyAvatar(owned);
    }

    static void DestroyAvatar(Avatar avatar)
    {
        if (avatar == null)
            return;
        if (Application.isPlaying)
            UnityEngine.Object.Destroy(avatar);
        else
            UnityEngine.Object.DestroyImmediate(avatar);
    }
}
