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

    static readonly HashSet<string> _loggedMissingPrefabs = new HashSet<string>();

    /// <summary>Spawns resolved skill VFX; missing prefabs log once and are skipped (fail-soft).</summary>
    public static GameObject Play(Entity entity, SkillVisualResolution resolution, MagicCastData cast, int targetId) =>
        Play(entity, resolution, cast, targetId, default(SkillCastId?));

    /// <summary>
    /// Spawns resolved skill VFX; when <paramref name="pipelineCastId"/> is set, stamps the visual root before playback (#2975).
    /// </summary>
    public static GameObject Play(
        Entity entity,
        SkillVisualResolution resolution,
        MagicCastData cast,
        int targetId,
        SkillCastId? pipelineCastId)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "[SkillVisual] no caster for the visual");
        if (resolution == null)
            throw new ArgumentNullException(nameof(resolution), "[SkillVisual] no resolution for the visual");

        // A skill with no unique effect of its own plays ani_char and sound only: the catalog's explicit None.
        if (resolution.Status == SkillVisualStatus.None)
            return null;

        // Step 3 table row binding=unresolved (#2253): H5 binds effects that no single IL skill.usk visual carries and
        // their IL placement is not extracted, so the skill plays ani_char and sound only, like None. Explicit status.
        if (resolution.Status == SkillVisualStatus.Unresolved)
            return null;

        if (!TryBuildParts(entity, resolution, targetId, out CompositePart[] parts))
            return null;

        EffectManager effects = ServicePacketServices.Effects;
        if (effects == null)
        {
            Debug.LogError(
                "[SkillVisual] skillId=" + resolution.SkillId + " level=" + resolution.Level +
                " EffectManager is missing; cannot play VFX for this cast");
            return null;
        }

        var go = new GameObject("skill-visual-" + resolution.SkillId);
        go.transform.SetParent(entity.transform, false);
        CompositeEffectV2 composite = go.AddComponent<CompositeEffectV2>();
        composite.AssignResolvedParts(parts);

        if (pipelineCastId.HasValue)
        {
            SkillCastId castId = pipelineCastId.Value;
            SkillCastVisualTag.Stamp(go, castId.CasterObjectId, castId.Generation);
        }

        EffectParticle settings = ScriptableObject.CreateInstance<EffectParticle>();
        settings.defaultLifeTime = ResolveDefaultLifeTime(resolution, cast);
        settings.hideTime = 0.5f;
        effects.PlayResolvedVisual(composite, settings, cast, entity.transform);
        return go;
    }

    /// <summary>
    /// Resolves catalog parts for one cast without spawning effects (EditMode tests).
    /// </summary>
    internal static bool TryBuildParts(
        Entity entity,
        SkillVisualResolution resolution,
        int targetId,
        out CompositePart[] parts)
    {
        parts = null;
        if (entity == null || resolution == null)
            return false;

        if (resolution.Status == SkillVisualStatus.None ||
            resolution.Status == SkillVisualStatus.Unresolved)
        {
            return false;
        }

        for (int i = 0; i < resolution.MissingAssets.Count; i++)
        {
            LogMissingPrefabOnce(
                resolution.SkillId,
                resolution.Level,
                resolution.MissingAssets[i],
                "catalog resolution marked missing");
        }

        // Missing catalog rows may still list placement actions; never instantiate them (fail-soft, log only above).
        if (resolution.Status == SkillVisualStatus.Missing)
            return false;

        var built = new List<CompositePart>(resolution.Actions.Count);
        var seenHomeOrbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Entity target = ResolveTarget(targetId);
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            SkillVisualAction action = resolution.Actions[i];
            if (SkillVisualPlaybackOverrides.ShouldSkipDuplicate(resolution, action, seenHomeOrbs))
                continue;

            if (!SkillVisualRuntime.TryLoadPrefab(action.AssetKey, out BaseEffect prefab, out string resourcePath))
            {
                LogMissingPrefabOnce(
                    resolution.SkillId,
                    resolution.Level,
                    action.AssetKey,
                    resourcePath != null ? "Resources path=" + resourcePath : "not in effect-prefabs index");
                continue;
            }

            if (SkillVisualPlaybackOverrides.RequiresTarget(resolution, action) && target == null)
            {
                Debug.LogError(
                    "[SkillVisual] skill=" + resolution.SkillId +
                    " level=" + resolution.Level +
                    " part=" + (action.AssetKey ?? action.EffectClass ?? string.Empty) +
                    " phase=" + (action.Phase ?? string.Empty) +
                    " field=spawn_on_target: target entity missing objectId=" + targetId);
                if (CombatTrace.Enabled)
                    CombatTrace.Write("skill.visual.target-gone",
                        "caster=" + (entity.Identity != null ? entity.Identity.Id : 0) + " skill=" + resolution.SkillId +
                        " tgt=" + targetId + " part=" + action.AssetKey);
                continue;
            }

            CompositePart part = BuildPart(action, prefab, resolution, entity, target);
            part = SkillVisualPlaybackOverrides.Apply(part, resolution, action);
            if (part != null)
                built.Add(part);
        }

        if (built.Count == 0)
            return false;

        parts = built.ToArray();
        return true;
    }

    internal static void LogMissingPrefabOnce(int skillId, int level, string assetKey, string reason)
    {
        string key = skillId + "@" + level + "@" + (assetKey ?? string.Empty);
        if (!_loggedMissingPrefabs.Add(key))
            return;

        Debug.LogError(
            "[SkillVisualDirector] skillId=" + skillId + " level=" + level + " prefab=" +
            (assetKey ?? string.Empty) + " missing: " + reason);
    }

    static float ResolveDefaultLifeTime(SkillVisualResolution resolution, MagicCastData cast)
    {
        if (cast != null && cast.HitTime > 0f)
            return ResolveCastPresentationLifeSeconds(cast.HitTime, resolution);

        if (HasChanneling(resolution))
            throw new InvalidOperationException(
                "[SkillVisual] skill=" + resolution.SkillId +
                " level=" + resolution.Level +
                " phase=channeling missing field=HitTime");

        return 3f;
    }

    internal static float ResolveCastPresentationLifeSeconds(float serverHitSeconds, SkillVisualResolution resolution)
    {
        float maxEmitterEnd = 0f;
        if (resolution != null)
        {
            for (int i = 0; i < resolution.Actions.Count; i++)
            {
                SkillVisualAction action = resolution.Actions[i];
                if (action == null || !IsCastPhase(action.Phase))
                {
                    continue;
                }

                if (!SkillVisualRuntime.TryLoadPrefab(action.AssetKey, out BaseEffect prefab, out _))
                {
                    continue;
                }

                maxEmitterEnd = Mathf.Max(
                    maxEmitterEnd,
                    CastEmitterPlaybackWindow.MaxCastPresentationSeconds(serverHitSeconds, prefab));
            }
        }

        if (maxEmitterEnd <= 0f)
        {
            return serverHitSeconds;
        }

        return maxEmitterEnd;
    }

    static bool IsCastPhase(string phase)
    {
        if (string.IsNullOrEmpty(phase))
        {
            return false;
        }

        return string.Equals(phase, "casting", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(phase, "cast", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(phase, "channeling", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(phase, "channel", System.StringComparison.OrdinalIgnoreCase);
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
        if (action == null || prefab == null || resolution == null)
            return null;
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

        Entity attachEntity = SkillVisualPlaybackOverrides.ResolveAttachEntity(resolution, action, caster, target);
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
        part.boneName = action.NamedBone || action.EffectBoneAlias ? action.Bone : null;
        part.requireNamedBone = action.NamedBone;
        part.requireEffectBoneAlias = action.EffectBoneAlias;
        part.boneOnTarget = action.OnTarget && (action.NamedBone || action.EffectBoneAlias);
        part.weaponSocketOnTarget = action.OnTarget &&
                                    (action.AttachOn == 2 || action.AttachOn == 3);
        if (!TryResolveOffset(action, attachEntity, resolution.SkillId, out Vector3 resolvedOffset))
            return null;
        part.spawnOffset = resolvedOffset;
        part.spawnOffsetLocal = action.RelativeToCylinder;
        part.skillWorldHitAtRetailCylinderCenter =
            action.Attachment == EffectAttachmentPoint.WorldHitPoint;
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

    internal static Vector3 ResolveOffset(SkillVisualAction action, Entity attachEntity, int skillId)
    {
        if (!TryResolveOffset(action, attachEntity, skillId, out Vector3 offset))
            return Vector3.zero;
        return offset;
    }

    /// <summary>
    /// Resolves a relative-to-cylinder offset. Returns false when the part must be skipped (non-zero offset, missing cylinder data).
    /// </summary>
    internal static bool TryResolveOffset(
        SkillVisualAction action, Entity attachEntity, int skillId, out Vector3 offset)
    {
        offset = Vector3.zero;
        if (action == null)
            return false;

        var ue = new Vector3(action.OffsetX, action.OffsetY, action.OffsetZ);
        bool zeroOffset = ue == Vector3.zero;
        if (zeroOffset && !ZeroOffsetStartsAtCylinderCenter(action))
            return true;

        if (!action.RelativeToCylinder)
        {
            offset = zeroOffset ? Vector3.zero : VectorUtils.ConvertPosToUnity(ue);
            return true;
        }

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
            offset = VectorUtils.ConvertPosToUnity(ue);
            return true;
        }

        // Cylinder size from the one retail source (meters); the CharacterController is a physics copy and is half as
        // tall as the retail cylinder on the local player.
        Transform root = attachEntity != null ? attachEntity.transform : null;
        string failure = null;
        if (root == null ||
            !RetailPawnCylinder.TryGet(attachEntity, root, out float radiusWorld, out float halfHeightWorld, out failure))
        {
            string partName = action.AssetKey ?? action.EffectClass ?? string.Empty;
            Debug.LogError(
                "[SkillVisual] skill=" + skillId +
                " part=" + partName +
                " phase=" + (action.Phase ?? string.Empty) +
                " entity=" + (attachEntity != null ? attachEntity.name : "<null>") +
                " objectId=" + (attachEntity != null && attachEntity.Identity != null ? attachEntity.Identity.Id : 0) +
                " field=b_relative_to_cylinder: retail collision cylinder unavailable: " +
                (root == null ? "no attach entity" : failure));
            return zeroOffset;
        }

        // Retail sizes are world meters; the offset is applied in the follow transform's local space, so convert once.
        if (radiusWorld <= 0f && (Mathf.Abs(ue.x) > 0f || Mathf.Abs(ue.y) > 0f))
        {
            Debug.LogError(
                "[SkillVisual] skill=" + skillId +
                " part=" + (action.AssetKey ?? string.Empty) +
                " entity=" + attachEntity.name +
                " field=collision_radius: retail collision radius unavailable");
            return false;
        }

        float radius = WorldToLocalLength(root, radiusWorld, 0);
        float halfHeight = WorldToLocalLength(root, halfHeightWorld, 1);

        // Notify() is packed in Engine.dll and was not dumped. Offsets with
        // max |component| <= 5 are treated as cylinder units from the attach
        // point (from the cylinder center, see the anchor delta below): Unity X = UE Y * radius,
        // Unity Y = UE Z * half-height, Unity Z = UE X * radius, so (0,0,-1)
        // lands at the feet. This is an inferred convention, not a dumped formula.
        Vector3 cylinderUnits = new Vector3(ue.y * radius, ue.z * halfHeight, ue.x * radius);

        // Cylinder units start at the cylinder center (the Unreal pawn Location), whatever the part is anchored at:
        // add the shared resolver's anchor -> cylinder-center delta (pawn-local, offsets are applied in the follow
        // transform's space). Missing cylinder origin: zero offset keeps the attachment point; non-zero skips the part.
        Vector3 worldDelta;
        if (!DefaultEffectAttachmentResolver.TryGetCylinderCenterDelta(attachEntity, root, action.Attachment, out worldDelta))
        {
            Debug.LogError(
                "[SkillVisual] skill=" + skillId +
                " part=" + (action.AssetKey ?? action.EffectClass ?? string.Empty) +
                " phase=" + (action.Phase ?? string.Empty) +
                " attach=" + action.Attachment +
                " entity=" + (attachEntity != null ? attachEntity.name : "<null>") +
                " field=cylinder_center_delta: attachment has no cylinder origin");
            return zeroOffset;
        }
        cylinderUnits += root.InverseTransformVector(worldDelta);

        offset = cylinderUnits;
        return true;
    }

    /// <summary>
    /// A zero offset relative to the cylinder is the cylinder center only for attach_on none (0) and trail (9) on the
    /// pawn body. Parts on a hand (rh/lh), a bone or an alias stay on their attachment point.
    /// </summary>
    static bool ZeroOffsetStartsAtCylinderCenter(SkillVisualAction action)
    {
        if (action.NamedBone)
            return false;
        if (action.AttachOn != 0 && action.AttachOn != 9)
            return false;
        switch (action.Attachment)
        {
            case EffectAttachmentPoint.CasterRoot:
            case EffectAttachmentPoint.TargetRoot:
            case EffectAttachmentPoint.CasterPosition:
            case EffectAttachmentPoint.TargetPosition:
            case EffectAttachmentPoint.CasterCenter:
            case EffectAttachmentPoint.TargetCenter:
            case EffectAttachmentPoint.WorldHitPoint:
                return true;
            default:
                return false;
        }
    }

    static float WorldToLocalLength(Transform root, float worldLength, int axis)
    {
        Vector3 scale = root.lossyScale;
        float s = Mathf.Abs(axis == 0 ? scale.x : scale.y);
        return s > 0.0001f ? worldLength / s : worldLength;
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
