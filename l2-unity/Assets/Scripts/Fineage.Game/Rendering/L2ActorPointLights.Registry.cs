using UnityEngine;

public static partial class L2ActorPointLights
{
    static bool _sceneActorBootstrapLogged;
    static Transform _globalOriginTransform;

    /// <summary>
    /// Sets the world-space anchor used for global fallback actor point-light uniforms
    /// (typically the local player transform) so camera zoom/orbit never shifts actor lighting.
    /// </summary>
    public static void SetGlobalOriginTransform(Transform origin)
    {
        _globalOriginTransform = origin;
    }

    public static void RegisterLocalLight(L2ActorLocalLight light)
    {
        if (light == null || Lights.Contains(light))
            return;

        Lights.Add(light);
        _rewriteActors = true;
    }

    public static void UnregisterLocalLight(L2ActorLocalLight light)
    {
        if (light == null)
            return;

        if (Lights.Remove(light))
            _rewriteActors = true;
    }

    public static void TryRegisterActorRoot(Transform root)
    {
        if (root == null)
            return;

        if (!TryAdoptAnimatorRoot(root))
            return;

        _rewriteActors = true;
    }

    public static void UnregisterActorRoot(Transform root)
    {
        if (root == null)
            return;

        if (_globalOriginTransform == root)
            _globalOriginTransform = null;

        int rootId = root.GetInstanceID();
        if (!GroupsByRoot.TryGetValue(rootId, out ActorGroup group))
        {
            Animator animator = root.GetComponentInChildren<Animator>(false);
            if (animator != null)
            {
                rootId = animator.transform.GetInstanceID();
                GroupsByRoot.TryGetValue(rootId, out group);
            }
        }

        if (group == null)
            return;

        GroupsByRoot.Remove(rootId);
        Groups.Remove(group);
        _rewriteActors = true;
    }
}