using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Loads MobSkillAnimgrp body clips and resolves template override slots (shared for coverage tests and cast prep).</summary>
public static class CreatureSkillBodyClipResolver
{
    public static bool TryLoadMobSkillClip(Entity entity, string mobSkillSeqName, out AnimationClip clip)
    {
        clip = null;
        if (entity?.Identity == null)
            return false;
        string meshStem = MeshStem(entity);
        if (string.IsNullOrEmpty(meshStem))
            return false;
        string meshAnim = InterludeAnimationClipResolver.OwnerMeshAnimation(entity);
        if (string.IsNullOrEmpty(meshAnim))
            return false;
        string weaponSuffix = entity.Gear != null && !string.IsNullOrEmpty(entity.Gear.WeaponAnim)
            ? entity.Gear.WeaponAnim
            : null;
        clip = InterludeAnimationClipResolver.TryLoadCreatureSkillSequence(
            meshStem, meshStem, meshAnim, mobSkillSeqName, weaponSuffix);
        return clip != null;
    }

    public static string MeshStem(Entity entity)
    {
        if (entity?.Identity == null)
            return null;
        Npcgrp grp = TablePacketServices.NpcGrps?.GetNpcgrp(entity.Identity.NpcId);
        if (grp == null || string.IsNullOrEmpty(grp.Mesh))
            return null;
        string mesh = grp.Mesh;
        int dot = mesh.LastIndexOf('.');
        if (dot > 0)
            mesh = mesh.Substring(dot + 1);
        int slash = Math.Max(mesh.LastIndexOf('/'), mesh.LastIndexOf('\\'));
        if (slash >= 0 && slash < mesh.Length - 1)
            mesh = mesh.Substring(slash + 1);
        return string.IsNullOrEmpty(mesh) ? null : mesh.ToLowerInvariant();
    }

    public static AnimationClip TemplateClipForState(AnimatorOverrideController source, string stateName)
    {
        if (source == null || string.IsNullOrEmpty(stateName))
            return null;
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(source.overridesCount);
        source.GetOverrides(overrides);
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip key = overrides[i].Key;
            if (key == null)
                continue;
            if (string.Equals(key.name, stateName, StringComparison.OrdinalIgnoreCase)
                || SlotName(key.name) == stateName)
                return key;
        }

        return null;
    }

    static string SlotName(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        string n = clipName.ToLowerInvariant();
        for (int i = 0; i < MobSkillAnimgrpSequenceCatalog.SkillOverrideSlots.Length; i++)
        {
            string slot = MobSkillAnimgrpSequenceCatalog.SkillOverrideSlots[i];
            if (n.Equals(slot, StringComparison.Ordinal) || n.Contains("_" + slot) || n.Contains(".ao_" + slot))
                return slot;
        }

        return null;
    }
}