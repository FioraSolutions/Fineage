using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Imported L2 rigs have an Animator controller and no Avatar. The shared motion graph
/// binds stream handles, which need a valid generic avatar. Building that avatar is part
/// of binding the graph.
/// </summary>
public sealed class MotionGraphAvatar : MonoBehaviour
{
    static readonly string[] EquipmentMountBoneNames =
    {
        "Weapon_R_Bone",
        "Weapon_L_Bone",
        "Shield_L_Bone",
    };

    Avatar _owned;
    Transform[] _rig;
    string[] _rigPaths;

    /// <summary>
    /// Records avatar and rig on every <see cref="Animator"/> under a bare pawn right after
    /// <c>Instantiate</c>, before weapons, shields, or other gear attach to mount bones.
    /// </summary>
    public static void EnsureForBarePawn(GameObject pawnRoot)
    {
        if (pawnRoot == null)
            return;

        Animator[] animators = pawnRoot.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null)
                continue;
            try
            {
                EnsureAnimNotifyPlayback(animator);
                Ensure(animator);
            }
            catch (InvalidOperationException ex)
            {
                Debug.LogError(ex.Message);
            }
        }
    }

    /// <summary>Every animator on a bare pawn gets <see cref="AnimNotifyPlayback"/> before gear or <c>Start()</c>.</summary>
    public static void EnsureAnimNotifyPlayback(Animator animator)
    {
        if (animator == null)
            return;
        if (animator.GetComponent<AnimNotifyPlayback>() == null)
            animator.gameObject.AddComponent<AnimNotifyPlayback>();
    }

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
            built = TryBuildGenericAvatar(animator);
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

    static Avatar TryBuildGenericAvatar(Animator animator)
    {
        Avatar built = AvatarBuilder.BuildGenericAvatar(animator.gameObject, "");
        if (built != null && built.isValid)
            return built;

        DestroyAvatar(built);
        GameObject root = animator.gameObject;
        bool wasActiveSelf = root.activeSelf;
        bool hierarchyWasActive = root.activeInHierarchy;
        if (hierarchyWasActive)
            return AvatarBuilder.BuildGenericAvatar(animator.gameObject, "");

        Transform parent = root.transform.parent;
        if (parent != null && !parent.gameObject.activeInHierarchy)
        {
            Debug.LogError(
                "[MotionPipeline] TryBuildGenericAvatar on '" + root.name
                + "': parent '" + parent.name + "' is inactive — cannot activate child for AvatarBuilder.");
            return null;
        }

        bool restored = false;
        try
        {
            root.SetActive(true);
            restored = true;
            built = AvatarBuilder.BuildGenericAvatar(animator.gameObject, "");
        }
        finally
        {
            if (restored)
                root.SetActive(wasActiveSelf);
        }

        return built;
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

        ValidateBodyBonesInRig(animator, host);
        ValidateNoGearOnEquipmentMounts(animator);
    }

    static void ValidateBodyBonesInRig(Animator animator, MotionGraphAvatar host)
    {
        if (host._rig == null || host._rig.Length == 0)
            return;

        var rigSet = new HashSet<Transform>(host._rig);
        SkinnedMeshRenderer[] skinned = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int s = 0; s < skinned.Length; s++)
        {
            SkinnedMeshRenderer smr = skinned[s];
            if (smr == null || smr.bones == null)
                continue;
            Transform[] bones = smr.bones;
            for (int b = 0; b < bones.Length; b++)
            {
                Transform bone = bones[b];
                if (bone == null || rigSet.Contains(bone))
                    continue;
                Debug.LogError(
                    "[MotionPipeline] RecordRig on '" + animator.name
                    + "': body bone '" + PathOf(bone, animator.transform)
                    + "' from mesh '" + smr.name + "' is missing from the recorded avatar rig.");
            }
        }
    }

    static void ValidateNoGearOnEquipmentMounts(Animator animator)
    {
        for (int m = 0; m < EquipmentMountBoneNames.Length; m++)
        {
            string mountName = EquipmentMountBoneNames[m];
            Transform mount = FindChildRecursive(animator.transform, mountName);
            if (mount == null)
                continue;
            for (int c = 0; c < mount.childCount; c++)
            {
                Transform child = mount.GetChild(c);
                if (child == null)
                    continue;
                if (child.GetComponentInChildren<Renderer>(true) == null)
                    continue;
                Debug.LogError(
                    "[MotionPipeline] RecordRig on '" + animator.name
                    + "': gear already attached at equipment mount — child path '"
                    + PathOf(child, animator.transform) + "'. Record the bare rig before equipping.");
            }
        }
    }

    static Transform FindChildRecursive(Transform root, string name)
    {
        if (root == null || string.IsNullOrEmpty(name))
            return null;
        if (root.name == name)
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), name);
            if (found != null)
                return found;
        }
        return null;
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

    /// <summary>Whether a non-empty rig was recorded for this animator.</summary>
    public static bool HasRecordedRig(Animator animator)
    {
        Transform[] rig = RigOf(animator);
        return rig != null && rig.Length > 0;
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