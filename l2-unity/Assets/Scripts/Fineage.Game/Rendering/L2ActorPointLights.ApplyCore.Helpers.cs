using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

public static partial class L2ActorPointLights
{
    static void PruneActorGroups()
    {
        for (int i = Groups.Count - 1; i >= 0; i--)
        {
            ActorGroup group = Groups[i];
            if (group.Root != null)
                continue;
            GroupsByRoot.Remove(group.RootId);
            Groups.RemoveAt(i);
        }
    }

    static bool TryAdoptAnimatorRoot(Transform root)
    {
        if (root == null)
            return false;

        Animator animator = null;
        Animator[] animators = root.GetComponentsInChildren<Animator>(false);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null || candidate.GetComponentInParent<Animator>() != candidate)
                continue;
            animator = candidate;
            break;
        }

        if (animator == null)
            return false;

        Transform actorRoot = animator.transform;
        int rootId = actorRoot.GetInstanceID();
        GroupsByRoot.TryGetValue(rootId, out ActorGroup existing);

        Renderer[] renderers = animator.GetComponentsInChildren<Renderer>(false);
        ActorGroup group = existing;
        if (group != null)
            group.Renderers.Clear();

        for (int s = 0; s < renderers.Length; s++)
        {
            Renderer renderer = renderers[s];
            if (renderer == null || !IsActor(renderer))
                continue;
            if (group == null)
            {
                group = new ActorGroup();
                group.Root = actorRoot;
                group.RootId = rootId;
            }

            group.Renderers.Add(renderer);
        }

        if (group == null)
            return false;

        if (group.Renderers.Count == 0)
        {
            if (existing != null)
            {
                GroupsByRoot.Remove(rootId);
                Groups.Remove(existing);
            }
            return false;
        }

        group.Applied = false;
        if (existing == null)
        {
            GroupsByRoot.Add(rootId, group);
            Groups.Add(group);
        }
        return true;
    }

    static void BootstrapSceneActorsIfNeeded()
    {
        if (Groups.Count > 0)
            return;

        Animator[] animators = Object.FindObjectsByType<Animator>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null || animator.GetComponentInParent<Animator>() != animator)
                continue;
            TryAdoptAnimatorRoot(animator.transform.root);
        }

        if (!_sceneActorBootstrapLogged && Groups.Count > 0)
        {
            _sceneActorBootstrapLogged = true;
            Debug.LogWarning(
                "[L2ActorPointLights] Bootstrapped actor groups from a one-time scene scan because no spawn registry entries exist yet.");
        }
    }

    static bool IsActor(Renderer renderer)
    {
        Material[] materials = renderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];
            if (material == null || material.shader == null)
                continue;
            string name = material.shader.name;
            if (name == "L2/World/ActorModulate2X" || name == "L2/World/ActorEnvSpecular" || name == "L2/World/ActorEnvAdd")
                return true;
        }
        return false;
    }
}
