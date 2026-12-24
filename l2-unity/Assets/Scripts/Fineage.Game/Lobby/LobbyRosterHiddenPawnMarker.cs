using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps a lobby roster pawn visually hidden during async batch build and prepares wait-pose before reveal.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyRosterHiddenPawnMarker : MonoBehaviour
{
    readonly Dictionary<Animator, AnimatorCullingMode> _savedCulling =
        new Dictionary<Animator, AnimatorCullingMode>();

    public static LobbyRosterHiddenPawnMarker Attach(GameObject pawn, bool interactionEnabled)
    {
        if (pawn == null)
            return null;
        var marker = pawn.GetComponent<LobbyRosterHiddenPawnMarker>();
        if (marker == null)
            marker = pawn.AddComponent<LobbyRosterHiddenPawnMarker>();
        marker.SetPickInteractionEnabled(interactionEnabled);
        marker.RefreshHiddenVisuals();
        return marker;
    }

    public void RefreshHiddenVisuals()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || IsPickVolumeRenderer(renderer))
                continue;
            renderer.forceRenderingOff = true;
        }
    }

    public void EnterHiddenAnimationMode()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null)
                continue;
            if (!_savedCulling.ContainsKey(animator))
                _savedCulling[animator] = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    public void PrepareRevealPose()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null)
                continue;
            animator.Update(0f);
        }
    }

    public void Reveal()
    {
        PrepareRevealPose();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || IsPickVolumeRenderer(renderer))
                continue;
            renderer.forceRenderingOff = false;
        }

        foreach (KeyValuePair<Animator, AnimatorCullingMode> pair in _savedCulling)
        {
            if (pair.Key != null)
                pair.Key.cullingMode = pair.Value;
        }

        _savedCulling.Clear();
        SetPickInteractionEnabled(true);
        Destroy(this);
    }

    public void SetPickInteractionEnabled(bool enabled)
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (collider == null || !IsPickVolumeCollider(collider))
                continue;
            collider.enabled = enabled;
        }
    }

    static bool IsPickVolumeRenderer(Renderer renderer) =>
        renderer.GetComponentInParent<EntityPickVolumeRoot>(true) != null;

    static bool IsPickVolumeCollider(Collider collider) =>
        collider.GetComponentInParent<EntityPickVolumeRoot>(true) != null;
}