using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Data-driven NPC / monster locomotion + weapon overrides via AnimTween + InterludeAnimationClipResolver.
/// </summary>
public static class NpcAnimationClipBinder
{
    static readonly string[] Slots =
    {
        "atk01", "atkwait", "wait", "walk", "run",
        "spatk01", "spatk02", "spatk03", "spatk04", "spatk05", "spatk06", "spatk04_2hs",
        "social01", "social02", "spwait",
        "atk02", "atk01_1hs", "magic02_1hs", "magic_1hs",
    };

    public static void Bind(NetworkAnimationController controller, Entity entity)
    {
        if (controller == null || entity == null)
            return;

        Animator animator = controller.GetAnimator();
        if (animator == null)
            return;

        AnimatorOverrideController oc = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (oc == null)
            return;

        string meshStem = ResolveMeshStem(entity, oc);
        if (string.IsNullOrEmpty(meshStem))
            return;

        // empty weapon is correct for fox/wolf/keltir — AnimTween unarmed rows, not a missing item.
        string weaponSuffix = WeaponSuffix(entity);
        AnimatorOverrideController built = GetOrBuildLocomotionOverride(oc, meshStem, weaponSuffix);
        if (built == null)
            return;
        controller.SwapOverrideController(built);
    }

    /// <summary>Immutable locomotion override for tests/editor (never mutates <paramref name="source"/>).</summary>
    public static AnimatorOverrideController BuildLocomotionOverride(
        AnimatorOverrideController source,
        string meshStem,
        string weaponSuffix)
    {
        if (source == null || string.IsNullOrEmpty(meshStem))
            return null;
        return GetOrBuildLocomotionOverride(source, meshStem, weaponSuffix);
    }

    [Obsolete("Use BuildLocomotionOverride; this API mutated controllers in place (#2618).")]
    public static void Bind(AnimatorOverrideController oc, string meshStem, string weaponSuffix)
    {
        AnimatorOverrideController built = BuildLocomotionOverride(oc, meshStem, weaponSuffix);
        if (built == null || built == oc)
            return;
        throw new InvalidOperationException(
            "[NpcAnimationClipBinder] Bind(oc, ...) no longer mutates in place; use BuildLocomotionOverride and assign the returned controller.");
    }

    static AnimatorOverrideController GetOrBuildLocomotionOverride(
        AnimatorOverrideController source,
        string meshStem,
        string weaponSuffix)
    {
        return AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
            source,
            meshStem,
            weaponSuffix,
            draft => PopulateLocomotionOverrides(draft, meshStem, weaponSuffix, source));
    }

    /// <summary>Writes locomotion slots onto a draft override that is not yet bound to an animator.</summary>
    public static void PopulateLocomotionOverrides(
        AnimatorOverrideController draft,
        string meshStem,
        string weaponSuffix,
        AnimatorOverrideController templateSource)
    {
        ApplyLocomotionBindings(draft, meshStem, weaponSuffix, templateSource ?? draft);
    }

    static void ApplyLocomotionBindings(
        AnimatorOverrideController oc,
        string meshStem,
        string weaponSuffix,
        AnimatorOverrideController template)
    {
        if (oc == null || string.IsNullOrEmpty(meshStem))
            return;

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
        oc.GetOverrides(overrides);
        string clipHint = ClipNameHintForMeshStem(meshStem, overrides, template);
        string meshAnim = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation(meshStem, clipHint);
        AnimTweenTable table = TablePacketServices.AnimTweens;
        string waitStance = ResolveWeaponSuffixForLocomotionSlot(meshStem, meshAnim, weaponSuffix, table, "wait");
        bool hasKnownWeaponStance = table != null
            && table.HasMeshAnimation(meshAnim)
            && table.HasLocomotionForWeapon(meshAnim, waitStance);

        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (original == null)
                continue;

            // The base controller's original clip defines the Animator state slot (wait / atkwait / atk01 / walk / run).
            // Never infer the slot from overrides[i].Value: a misbaked AtkWait clip in the wait slot would be
            // misclassified as atkwait and rebound to AtkWait_<weapon> instead of Wait_<weapon> (#2497).
            string slot = DetectSlot(original.name);
            if (slot == null)
                continue;

            string stanceForSlot = ResolveWeaponSuffixForLocomotionSlot(meshStem, meshAnim, weaponSuffix, table, slot);
            string slotClipStem = ResolveClipFileStem(
                meshStem,
                overrides[i].Value != null ? overrides[i].Value.name : null,
                original.name);
            AnimationClip resolved = TryLoadSlotClip(
                table, meshStem, slotClipStem, meshAnim, slot, stanceForSlot, hasKnownWeaponStance);
            if (resolved != null)
                oc[original] = resolved;
        }
    }

    /// <summary>
    /// Locomotion .anim files live under the npcgrp mesh folder (<paramref name="meshStem"/>).
    /// Override-controller bake order must not pick another slot's clip (e.g. SpWait01) as the global on-disk stem.
    /// </summary>
    static string ResolveClipFileStem(string meshStem, string overrideClipName, string slotOriginalName)
    {
        string hint = !string.IsNullOrEmpty(overrideClipName) ? overrideClipName : slotOriginalName;
        string fromHint = PrefixBeforeAo(hint);
        if (fromHint != null
            && string.Equals(fromHint, meshStem, StringComparison.OrdinalIgnoreCase))
            return fromHint;

        return meshStem;
    }

    static string ClipNameHintForMeshStem(
        string meshStem,
        List<KeyValuePair<AnimationClip, AnimationClip>> overrides,
        AnimatorOverrideController template)
    {
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip value = overrides[i].Value;
            if (value != null && ClipNameMatchesMeshStem(meshStem, value.name))
                return value.name;
            AnimationClip key = overrides[i].Key;
            if (key != null && ClipNameMatchesMeshStem(meshStem, key.name))
                return key.name;
        }

        if (template != null && ClipNameMatchesMeshStem(meshStem, template.name))
            return template.name;
        return null;
    }

    static bool ClipNameMatchesMeshStem(string meshStem, string clipName)
    {
        string prefix = PrefixBeforeAo(clipName);
        return prefix != null
            && string.Equals(prefix, meshStem, StringComparison.OrdinalIgnoreCase);
    }

    static string ResolveMeshStem(Entity entity, AnimatorOverrideController oc)
    {
        if (entity?.Identity != null)
        {
            Npcgrp grp = TablePacketServices.NpcGrps?.GetNpcgrp(entity.Identity.NpcId);
            if (grp != null && !string.IsNullOrEmpty(grp.Mesh))
            {
                string mesh = grp.Mesh;
                int dot = mesh.LastIndexOf('.');
                if (dot > 0)
                    mesh = mesh.Substring(dot + 1);
                int slash = Math.Max(mesh.LastIndexOf('/'), mesh.LastIndexOf('\\'));
                if (slash >= 0 && slash < mesh.Length - 1)
                    mesh = mesh.Substring(slash + 1);
                if (!string.IsNullOrEmpty(mesh))
                    return mesh.ToLowerInvariant();
            }
        }

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
        oc.GetOverrides(overrides);
        for (int i = 0; i < overrides.Count; i++)
        {
            string name = overrides[i].Value != null ? overrides[i].Value.name : overrides[i].Key?.name;
            string prefix = PrefixBeforeAo(name);
            if (prefix != null)
                return prefix;
        }

        return PrefixBeforeAo(oc.name);
    }

    static string PrefixBeforeAo(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        int ao = clipName.IndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (ao > 0)
            return clipName.Substring(0, ao).ToLowerInvariant();
        return null;
    }

    /// <summary>
    /// Resolves the effective AnimTween weapon stance for an NPC/monster mesh:
    /// 1. Requested non-empty stance exists in AnimTween -> keep it.
    /// 2. Bare / *_Hand unarmed stance exists -> null (covers monsters with bogus "hand" suffix like wolf_anim / gremlin_anim).
    /// 3. Unarmed request (null / "" / "hand") on a weapon-only town NPC mesh that has no bare or *_Hand rows in AnimTween
    ///    (e.g. a_fighterguild_master_MHuman_anim, a_common_peopleA_MHuman_anim, a_teleporter_FElf_anim) -> "1hs"
    ///    when 1hs locomotion exists (or the sole stance if only one exists).
    /// </summary>
    public static string NormalizeWeaponSuffixForMesh(string meshAnim, string weaponSuffix, AnimTweenTable table) =>
        NormalizeWeaponSuffixForMesh(null, meshAnim, weaponSuffix, table);

    public static string NormalizeWeaponSuffixForMesh(
        string meshStem,
        string meshAnim,
        string weaponSuffix,
        AnimTweenTable table)
    {
        if (table == null || string.IsNullOrEmpty(meshAnim))
            return weaponSuffix;

        bool isUnarmedRequest = string.IsNullOrEmpty(weaponSuffix)
            || string.Equals(weaponSuffix, "hand", StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(weaponSuffix) && table.HasLocomotionForWeapon(meshAnim, weaponSuffix))
            return weaponSuffix;

        if (isUnarmedRequest
            && InterludeAnimResourceTakeTable.MeshStemHasWaitPoleCatalogRow(meshStem, meshAnim)
            && table.HasLocomotionForWeapon(meshAnim, "pole"))
            return "pole";

        if (table.HasLocomotionForWeapon(meshAnim, null))
            return null;

        if (isUnarmedRequest)
        {
            if (table.HasLocomotionForWeapon(meshAnim, "1hs"))
                return "1hs";

            string[] stances = table.LocomotionWeaponSuffixes(meshAnim);
            if (stances != null && stances.Length == 1)
                return stances[0];
        }

        return weaponSuffix;
    }

    /// <summary>
    /// Per AnimTween slot: idle rows (wait/walk/run/atkwait) may fall back to <c>hand</c> when the equipped
    /// stance has no idle rows; <c>atk01</c> keeps the normalized combat stance so attack-only rows (e.g.
    /// <c>Atk01_1HS</c> without <c>wait_1HS</c>) are not dropped (#3546).
    /// </summary>
    public static string ResolveWeaponSuffixForLocomotionSlot(
        string meshStem,
        string meshAnim,
        string weaponSuffix,
        AnimTweenTable table,
        string slotFamily)
    {
        if (table == null || string.IsNullOrEmpty(meshAnim))
            return weaponSuffix;

        string normalized = NormalizeWeaponSuffixForMesh(meshStem, meshAnim, weaponSuffix, table);
        if (string.Equals(slotFamily, "atk01", StringComparison.OrdinalIgnoreCase))
            return normalized;

        if (!string.IsNullOrEmpty(normalized) && table.HasIdleLocomotionForWeapon(meshAnim, normalized))
            return normalized;

        if (!string.IsNullOrEmpty(weaponSuffix)
            && table.HasIdleLocomotionForWeapon(meshAnim, "hand"))
            return "hand";

        return normalized;
    }

    static string WeaponSuffix(Entity entity)
    {
        if (entity.Gear != null && !string.IsNullOrEmpty(entity.Gear.WeaponAnim))
            return entity.Gear.WeaponAnim;

        int rhand = entity.Appearance != null ? entity.Appearance.RHand : 0;
        if (rhand <= 0)
            return null;
        CombatStyleProfile style = CombatStyleEntity.ResolveFromItemId(rhand);
        return style.IsResolved ? style.AnimSuffix : null;
    }

    static AnimationClip TryLoadSlotClip(
        AnimTweenTable table,
        string meshStem,
        string slotClipStem,
        string meshAnim,
        string slot,
        string effectiveWeapon,
        bool hasKnownWeaponStance)
    {
        if (IsMobSkillSlot(slot))
        {
            return InterludeAnimationClipResolver.TryLoadCreatureSkillSequence(
                meshStem, slotClipStem, meshAnim, slot, effectiveWeapon);
        }

        // Stationary Interlude town NPCs (e.g. e_trader_MOrc: wait_Hand only) legitimately have no walk/run/atk01/atkwait
        // rows in AnimTween. Skip absent optional slots when the mesh & stance exist in AnimTween; wait remains mandatory.
        if (hasKnownWeaponStance
            && slot != "wait"
            && !table.TryResolveLocomotionSequence(meshAnim, slot, effectiveWeapon, out _))
            return null;

        return InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            meshStem, slotClipStem, meshAnim, slot, effectiveWeapon);
    }

    static bool IsMobSkillSlot(string slot)
    {
        for (int i = 0; i < MobSkillAnimgrpSequenceCatalog.SkillOverrideSlots.Length; i++)
        {
            if (string.Equals(slot, MobSkillAnimgrpSequenceCatalog.SkillOverrideSlots[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    static string DetectSlot(string clipName) => CreatureWeaponAnimApplyDetectSlot(clipName);

    // Reuse slot detection rules without duplicating heuristic clip folders.
    static string CreatureWeaponAnimApplyDetectSlot(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        string n = clipName.ToLowerInvariant();
        for (int i = 0; i < Slots.Length; i++)
        {
            string slot = Slots[i];
            if (n.Equals(slot, StringComparison.Ordinal)
                || n.Contains("_" + slot)
                || n.Contains(".ao_" + slot))
                return slot;
        }
        return null;
    }
}
