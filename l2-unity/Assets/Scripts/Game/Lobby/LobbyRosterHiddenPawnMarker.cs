using System;
using System.Collections.Generic;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Keeps a lobby roster pawn visually hidden during async batch build and prepares wait-pose before reveal.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyRosterHiddenPawnMarker : MonoBehaviour
{
    readonly Dictionary<Animator, AnimatorCullingMode> _savedCulling =
        new Dictionary<Animator, AnimatorCullingMode>();

    bool _hiddenActive = true;

    public static LobbyRosterHiddenPawnMarker Attach(GameObject pawn, bool interactionEnabled)
    {
        if (pawn == null)
            return null;
        var marker = pawn.GetComponent<LobbyRosterHiddenPawnMarker>();
        if (marker == null)
            marker = pawn.AddComponent<LobbyRosterHiddenPawnMarker>();
        marker._hiddenActive = true;
        marker.SetPickInteractionEnabled(interactionEnabled);
        marker.RefreshHiddenVisuals();
        return marker;
    }

    void LateUpdate()
    {
        if (!_hiddenActive)
            return;
        RefreshHiddenVisuals();
        WarmHiddenAnimatorPose();
        SetPickInteractionEnabled(false);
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

    public void WarmHiddenAnimatorPose() => ApplyAnimatorPoseEvaluation(forceAlwaysAnimate: true);

    public void PrepareRevealPose() => ApplyAnimatorPoseEvaluation(forceAlwaysAnimate: true);

    void ApplyAnimatorPoseEvaluation(bool forceAlwaysAnimate)
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null || !animator.isActiveAndEnabled)
                continue;
            if (forceAlwaysAnimate)
            {
                if (!_savedCulling.ContainsKey(animator))
                    _savedCulling[animator] = animator.cullingMode;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            animator.Update(0f);
        }
    }

    public void Reveal()
    {
        _hiddenActive = false;
        try
        {
            PrepareRevealPose();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || IsPickVolumeRenderer(renderer))
                continue;
            renderer.forceRenderingOff = false;
        }

        try
        {
            PrepareRevealPose();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }

        foreach (KeyValuePair<Animator, AnimatorCullingMode> pair in _savedCulling)
        {
            if (pair.Key != null)
                pair.Key.cullingMode = pair.Value;
        }

        _savedCulling.Clear();
        SetPickInteractionEnabled(true);
        if (Application.isPlaying)
            Destroy(this);
        else
            DestroyImmediate(this);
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