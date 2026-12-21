using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns the prefabs <see cref="SkillVisualCatalog"/> resolved for one cast,
/// with that row's phase, attach, bone, offset, delay, scale, rotation, and flying time.
/// Placement comes only from the skill-effect-placement table.
/// </summary>
public static class SkillVisualPlayback
{
    // Relative-to-cylinder offsets with a component larger than this are stored
    // in Unreal units even when bRelativeToCylinder is set. The packed Engine.dll
    // Notify() formula was not dumped; those rows convert as UU and are logged.
    const float RelativeCylinderUnitMax = 5f;

    public static void Play(Entity entity, SkillVisualResolution resolution, MagicCastData cast, int targetId)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "[SkillVisual] no caster for the visual");
        if (resolution == null)
            throw new ArgumentNullException(nameof(resolution), "[SkillVisual] no resolution for the visual");

        // A skill with no unique effect of its own plays ani_char and sound only: the catalog's explicit None.
        if (resolution.Status == SkillVisualStatus.None)
            return;

        // Step 3 table row binding=unresolved (#2253): H5 binds effects that no single IL skill.usk visual carries and
        // their IL placement is not extracted, so the skill plays ani_char and sound only, like None. Explicit status.
        if (resolution.Status == SkillVisualStatus.Unresolved)
            return;

        // The catalog names every asset of the skill's effect that is not there (docs/interlude-ref/skills/
        // skill-visual-missing-assets.tsv): a skill with any is not played partially, it throws with the ids and keys.
        if (resolution.MissingAssets.Count > 0)
            throw new InvalidOperationException(
                "[SkillVisual] skill=" + resolution.SkillId + " level=" + resolution.Level +
                " missing asset=" + string.Join("; ", resolution.MissingAssets));

        EffectManager effects = ControllerPacketServices.Effects;
        if (effects == null)
            throw new InvalidOperationException("[SkillVisual] skill=" + resolution.SkillId + " EffectManager is missing");

        var parts = new List<CompositePart>(resolution.Actions.Count);
        Entity target = ResolveTarget(targetId);
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            SkillVisualAction action = resolution.Actions[i];
            // A part on the target needs the target in the world. A target that despawned (DeleteObject) before the effect
            // plays leaves that part nothing to attach to, so the part is not played; the caster's own parts still are.
            if (action.OnTarget && target == null)
            {
                if (CombatTrace.Enabled)
                    CombatTrace.Write("skill.visual.target-gone",
                        "caster=" + (entity.Identity != null ? entity.Identity.Id : 0) + " skill=" + resolution.SkillId +
                        " tgt=" + targetId + " part=" + action.AssetKey);
                continue;
            }
            BaseEffect prefab = SkillVisualRuntime.LoadPrefab(action.AssetKey, resolution.SkillId, resolution.Level);

            parts.Add(BuildPart(action, prefab, resolution, entity, target));
        }

        if (parts.Count == 0)
            return;

        var go = new GameObject("skill-visual-" + resolution.SkillId);
        go.transform.SetParent(entity.transform, false);
        CompositeEffectV2 composite = go.AddComponent<CompositeEffectV2>();
        composite.AssignResolvedParts(parts.ToArray());

        EffectParticle settings = ScriptableObject.CreateInstance<EffectParticle>();
        settings.defaultLifeTime = ResolveDefaultLifeTime(resolution, cast);
        settings.hideTime = 0.5f;
        effects.PlayResolvedVisual(composite, settings, cast, entity.transform);
    }

    static float ResolveDefaultLifeTime(SkillVisualResolution resolution, MagicCastData cast)
    {
        if (cast != null && cast.HitTime > 0f)
            return cast.HitTime;

        if (HasChanneling(resolution))
            throw new InvalidOperationException(
                "[SkillVisual] skill=" + resolution.SkillId +
                " level=" + resolution.Level +
                " phase=channeling missing field=HitTime");

        return 3f;
    }

    static bool HasChanneling(SkillVisualResolution resolution)
    {
        if (resolution == null)
            return false;
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            string phase = resolution.Actions[i].Phase;
            if (string.Equals(phase, "channeling", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(phase, "channel", System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    static CompositePart BuildPart(
        SkillVisualAction action,
        BaseEffect prefab,
        SkillVisualResolution resolution,
        Entity caster,
        Entity target)
    {
        CompositePart part;
        if (action.Kind == SkillVisualPartKind.Projectile)
        {
            float speed = ProjectileSpeed(action, resolution.FlyingTime, caster, target);
            part = new ShotProjectilePart
            {
                launchMode = ProjectileLaunchMode.OnAnimationShoot,
                showBeforeAnimationShoot = false,
                impactType = ProjectileImpactType.EffectOnly,
                speed = speed,
                acceleration = ProjectileAcceleration(action),
                authoredFlyingTimeSec = resolution.FlyingTime,
                catalogSpeedUuPerSec = action.Speed
            };
        }
        else if (action.Kind == SkillVisualPartKind.Impact)
        {
            part = new ImpactPart();
        }
        else
        {
            part = new StationaryPart();
        }

        Entity attachEntity = action.OnTarget ? target : caster;
        part.name = action.AssetKey;
        part.prefab = prefab;
        // Transform scale stays 1 for every skill part (phys and magic). The authored class DrawScale stays in
        // SkillVisualAction.DrawScale but is not multiplied here: L2_UC_TO_UNITY_AI_GUIDE.md says "Do not auto-apply
        // yet" (Actor-level scale, already approximated by the prefab), the prefabs carry UU emitter sizes with root
        // scale 1, and #1675 (b8bce75a6e) changing 1 -> DrawScale made Wind Strike pr (7 uu) x0.1 and fl x0.05 tiny.
        part.scale = 1f;
        part.spawnTiming = action.Timing;
        part.spawnDelaySeconds = action.Delay > 0f ? action.Delay : 0f;
        part.spawnAttachmentPoint = action.Attachment;
        part.follow = action.Follow;
        part.boneName = action.NamedBone ? action.Bone : null;
        part.requireNamedBone = action.NamedBone;
        part.boneOnTarget = action.OnTarget && action.NamedBone;
        part.spawnOffset = ResolveOffset(action, attachEntity, resolution.SkillId);
        part.spawnOffsetLocal = action.RelativeToCylinder;
        part.inheritRotation = action.UseCharacterRotation;
        part.spawnEuler = VectorUtils.ConvertRotToUnity(
            new Vector3(action.RotationPitch, action.RotationYaw, action.RotationRoll));
        part.rotPerSecondEuler = VectorUtils.ConvertRotToUnity(
            new Vector3(action.RotPerSecondPitch, action.RotPerSecondYaw, action.RotPerSecondRoll));
        part.rotEmitter = action.RotEmitter;
        part.selfRotation = action.SelfRotation;
        part.directional = action.Directional;
        return part;
    }

    static float ProjectileAcceleration(SkillVisualAction action)
    {
        if (action == null || action.AccSpeed <= 0f)
            return 0f;
        return VectorUtils.ConvertPosToUnity(new Vector3(action.AccSpeed, 0f, 0f)).magnitude;
    }

    static Vector3 ResolveOffset(SkillVisualAction action, Entity attachEntity, int skillId)
    {
        var ue = new Vector3(action.OffsetX, action.OffsetY, action.OffsetZ);
        if (ue == Vector3.zero)
            return Vector3.zero;

        if (!action.RelativeToCylinder)
            return VectorUtils.ConvertPosToUnity(ue);

        float maxAbs = Mathf.Max(Mathf.Abs(ue.x), Mathf.Abs(ue.y), Mathf.Abs(ue.z));
        if (maxAbs > RelativeCylinderUnitMax)
        {
            Debug.LogError(
                "[SkillVisual] skill=" + skillId +
                " phase=" + (action.Phase ?? string.Empty) +
                " field=offset relative-to-cylinder value (" +
                ue.x + "," + ue.y + "," + ue.z +
                ") is larger than " + RelativeCylinderUnitMax +
                "; converting as UU because the packed Notify() formula is not available");
            return VectorUtils.ConvertPosToUnity(ue);
        }

        // The collision cylinder is the pawn's retail collision (Appearance.CollisionRadius/CollisionHeight, from the spawn
        // packet / npcgrp). The CharacterController is only its Unity copy: a pawn without one still has its cylinder in the
        // appearance, so the size is read from there instead of failing.
        CharacterController controller = FindController(attachEntity);
        Appearance appearance = attachEntity.Appearance;
        float radius;
        float halfHeight;
        if (controller != null)
        {
            radius = controller.radius;
            halfHeight = controller.height * 0.5f;
        }
        else if (appearance != null && appearance.CollisionRadius > 0f && appearance.CollisionHeight > 0f)
        {
            radius = appearance.CollisionRadius;
            halfHeight = appearance.CollisionHeight * 0.5f;
        }
        else
        {
            throw new InvalidOperationException(
                "[SkillVisual] skill=" + skillId +
                " phase=" + (action.Phase ?? string.Empty) +
                " objectId=" + (attachEntity.Identity != null ? attachEntity.Identity.Id : 0) +
                " field=b_relative_to_cylinder: " + attachEntity.name +
                " has neither a CharacterController nor a collision cylinder in its Appearance");
        }

        // Notify() is packed in Engine.dll and was not dumped. Offsets with
        // max |component| <= 5 are treated as cylinder units from the attach
        // point (from the cylinder center, see the anchor delta below): Unity X = UE Y * radius,
        // Unity Y = UE Z * half-height, Unity Z = UE X * radius, so (0,0,-1)
        // lands at the feet. This is an inferred convention, not a dumped formula.
        Vector3 cylinderUnits = new Vector3(ue.y * radius, ue.z * halfHeight, ue.x * radius);

        // Cylinder units start at the cylinder center (the Unreal pawn Location), whatever the part is anchored at:
        // add the shared resolver's anchor -> cylinder-center delta (pawn-local, offsets are applied in the follow
        // transform's space). An attachment without a defined cylinder origin throws, it is not guessed.
        Transform root = attachEntity.transform;
        Vector3 worldDelta;
        if (!DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(attachEntity, root, action.Attachment, out worldDelta))
        {
            throw new InvalidOperationException(
                "[SkillVisual] skill=" + skillId +
                " phase=" + (action.Phase ?? string.Empty) +
                " attach=" + action.Attachment +
                " cylinder center delta unavailable for " + attachEntity.name +
                " (attachment has no cylinder origin)");
        }
        cylinderUnits += root.InverseTransformVector(worldDelta);

        return cylinderUnits;
    }

    static CharacterController FindController(Entity entity)
    {
        if (entity == null)
            return null;
        CharacterController controller = entity.GetComponent<CharacterController>();
        if (controller != null)
            return controller;
        return entity.GetComponentInChildren<CharacterController>(true);
    }

    static float ProjectileSpeed(SkillVisualAction action, float flyingTime, Entity caster, Entity target)
    {
        if (flyingTime > 0f && caster != null && target != null)
        {
            Vector3 start = caster.GetPositionRightHand();
            float distance = Vector3.Distance(start, target.transform.position);
            if (distance > 0.01f)
                return distance / flyingTime;
        }

        if (action.Speed > 0f)
            return VectorUtils.ConvertPosToUnity(new Vector3(action.Speed, 0f, 0f)).magnitude;

        return 0.01f;
    }

    static Entity ResolveTarget(int targetId)
    {
        if (targetId <= 0 || ControllerPacketServices.GameWorld == null)
            return null;
        return ControllerPacketServices.GameWorld.GetEntityNoLockSync(targetId);
    }
}
