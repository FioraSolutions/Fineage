using UnityEngine;

/// <summary>
/// Applies per-npcgrp skin materials on pooled or instantiated NPC instances at spawn time (#3117).
/// Uses shared material assets only; clears fade overrides before binding.
/// </summary>
public static class NpcSpawnSkinMaterials
{
    static readonly int ActorAlphaId = Shader.PropertyToID("_ActorAlpha");

    public static void Apply(GameObject instance, int npcId, Npcgrp grp, ModelTable models)
    {
        if (instance == null || grp == null || models == null)
            return;

        ClearFadeAndMaterialOverrides(instance);

        Material[] materials = models.ResolveNpcSpawnMaterials(npcId, grp);
        L2ActorMaterialSetup.BindSpawnActorCull(materials, grp.Materials);
        ApplyToRenderers(instance, npcId, grp, materials);

        PooledInstance pooled = instance.GetComponent<PooledInstance>();
        if (pooled != null)
            pooled.RecaptureSharedMaterials();

        L2ActorMeshPolicy.DisableSkeletonPlaceholders(instance.transform);
        L2ActorMeshPolicy.DisableAlphaOverlays(instance.transform);
    }

    static void ClearFadeAndMaterialOverrides(GameObject instance)
    {
        PooledInstance pooled = instance.GetComponent<PooledInstance>();
        if (pooled != null)
            pooled.RestoreSharedMaterials();

        ResetSharedActorAlpha(instance);
    }

    static void ResetSharedActorAlpha(GameObject instance)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            Renderer renderer = renderers[r];
            if (renderer == null || !IsBodyRenderer(renderer))
                continue;

            Material[] shared = renderer.sharedMaterials;
            if (shared == null)
                continue;

            for (int m = 0; m < shared.Length; m++)
            {
                Material mat = shared[m];
                if (mat != null && mat.HasProperty(ActorAlphaId))
                    mat.SetFloat(ActorAlphaId, 1f);
            }
        }
    }

    static bool IsBodyRenderer(Renderer renderer)
    {
        if (renderer == null || !renderer.enabled)
            return false;
        if (renderer is ParticleSystemRenderer)
            return false;
        if (renderer.gameObject.name == "click_area")
            return false;
        return renderer is SkinnedMeshRenderer || renderer is MeshRenderer;
    }

    static void ApplyToRenderers(GameObject instance, int npcId, Npcgrp grp, Material[] materials)
    {
        if (materials == null)
            materials = System.Array.Empty<Material>();

        SkinnedMeshRenderer[] renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SkinnedMeshRenderer fallback = null;
        int fallbackSlots = -1;
        bool assigned = false;
        int emptyCount = 0;
        for (int r = 0; r < renderers.Length; r++)
        {
            if (renderers[r] == null)
                continue;
            int slots = renderers[r].sharedMaterials != null ? renderers[r].sharedMaterials.Length : 0;
            if (slots == 0)
                emptyCount++;
        }

        int filledEmpty = 0;
        for (int r = 0; r < renderers.Length; r++)
        {
            SkinnedMeshRenderer renderer = renderers[r];
            if (renderer == null)
                continue;
            int slotCount = renderer.sharedMaterials != null ? renderer.sharedMaterials.Length : 0;
            if (slotCount > fallbackSlots)
            {
                fallback = renderer;
                fallbackSlots = slotCount;
            }

            if (slotCount == 0)
            {
                if (emptyCount <= 1)
                    renderer.sharedMaterials = materials;
                else if (filledEmpty < materials.Length && materials[filledEmpty] != null)
                {
                    renderer.sharedMaterial = materials[filledEmpty];
                    filledEmpty++;
                }
                else
                    continue;
                renderer.enabled = true;
                assigned = true;
                continue;
            }

            if (slotCount != materials.Length)
            {
                Debug.LogError(
                    "[NpcSpawnSkin] npcId=" + npcId
                    + " renderer '" + renderer.name + "' has " + slotCount
                    + " material slot(s) but npcgrp resolves " + materials.Length
                    + "; binding per-slot where possible.");
            }

            if (ApplyNpcMaterials(renderer, npcId, grp, materials))
                assigned = true;
        }

        if (!assigned && fallback != null)
            ApplyNpcMaterials(fallback, npcId, grp, materials);
    }

    static bool ApplyNpcMaterials(SkinnedMeshRenderer renderer, int npcId, Npcgrp grp, Material[] materials)
    {
        if (renderer == null || materials == null)
            return false;

        Material[] slots = renderer.sharedMaterials;
        if (slots == null || slots.Length == 0)
        {
            if (materials.Length == 0)
                return false;
            renderer.sharedMaterials = materials;
            renderer.enabled = true;
            return true;
        }

        Material[] next = new Material[slots.Length];
        bool changed = false;
        for (int i = 0; i < slots.Length; i++)
            next[i] = slots[i];

        int bindCount = slots.Length < materials.Length ? slots.Length : materials.Length;
        for (int i = 0; i < bindCount; i++)
        {
            if (materials[i] == null)
            {
                LogMissingTexture(npcId, grp, i);
                continue;
            }

            if (next[i] == materials[i])
                continue;
            next[i] = materials[i];
            changed = true;
        }

        if (changed)
            renderer.sharedMaterials = next;
        renderer.enabled = true;
        return changed || bindCount > 0;
    }

    static void LogMissingTexture(int npcId, Npcgrp grp, int slotIndex)
    {
        if (grp?.Materials == null || slotIndex < 0 || slotIndex >= grp.Materials.Length)
            return;
        string texture = grp.Materials[slotIndex];
        if (ArmorMaterialSlots.IsEmpty(texture))
            return;
        Debug.LogError(
            "[NpcSpawnSkin] npcId=" + npcId
            + " texture '" + texture
            + "' has no material; keeping the renderer slot material.");
    }
}