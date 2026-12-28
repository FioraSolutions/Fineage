using System;
using UnityEngine;
using UnityEngine.ProBuilder;
using System.Collections.Generic;
using VContainer;

public partial class ProjectileManager : AbstractProjectile, IProjectileManager
{
    public int LaunchProjectile(
        int casterObjectId,
        ulong castGeneration,
        GameObject readyProjectile,
        Vector3 startPos,
        Transform target,
        ProjectileData settings = null,
        float offset = 0.3f)
    {
        if (readyProjectile == null)
        {
            // Debug.LogError("Ready projectile cannot be null!");
            return -1;
        }
        HIT_OFFSET = offset;
        SkillCastVisualTag tag = readyProjectile.GetComponentInParent<SkillCastVisualTag>(true);
        int castCaster = tag != null ? tag.CasterObjectId : 0;
        ulong castGen = tag != null ? tag.Generation : 0UL;
        SkillCastVisualTag.ValidateCastConsistency(readyProjectile, casterObjectId, castGeneration);

        int attackerEntityId = casterObjectId;
        if (attackerEntityId <= 0)
        {
            string impactLabel = settings != null ? settings.impactType.ToString() : "null";
            Debug.LogError(
                "[ProjectileManager] LaunchProjectile ownerless projectile prefab=" + readyProjectile.name +
                " impactType=" + impactLabel + " reason=callerCasterObjectId<=0");
        }

        ClearParentObject(readyProjectile);

        Vector3 adjustedTarget = VectorWorldUtils.GetCollision(startPos, target);

        float distance = Vector3.Distance(startPos, adjustedTarget);
        bool isArrowStick = settings != null && settings.impactType == ProjectileImpactType.ArrowStick;

        float flightTime;
        bool linearJourney = false;
        float authoredFlying = settings != null ? settings.authoredFlyingTimeSec : 0f;
        float catalogSpeedUu = settings != null ? settings.catalogSpeedUuPerSec : 0f;
        float accelUnity = settings != null && !isArrowStick ? settings.acceleration : 0f;
        if (!isArrowStick)
        {
            flightTime = ProjectileFlightTimeCalculator.ResolveSkillProjectileFlightTimeSeconds(
                distance, authoredFlying, catalogSpeedUu, accelUnity);
            linearJourney = ProjectileFlightTimeCalculator.UsesLinearJourney(authoredFlying, catalogSpeedUu);
        }
        else
        {
            flightTime = ProjectileFlightTimeCalculator.CalculateL2AccelFlightTimeSeconds(distance, accelUnity);
        }

        float requiredSpeed = distance / Mathf.Max(flightTime, 0.01f);
        int projectileId = nextId++;

        if (isArrowStick)
        {
            float settingsFly = settings != null ? settings.flytime : -1f;
            float flyIfDist1500 =
                ProjectileFlightTimeCalculator.CalculateL2ArrowFlightTimeIfConstantSpeed(distance);
            // Debug.Log(
                // $"[BOW_ARROW] LAUNCH id={projectileId} dist3d={distance:F3} " +
                // $"accel={speed:F3} avgSpeed={requiredSpeed:F3} flySec={flightTime:F3} " +
                // $"settingsFly={settingsFly:F3} flyIfDist1500={flyIfDist1500:F3} " +
                // $"start={startPos} aim={adjustedTarget} uuAccel=3000 path=(t/T)^2");
        }
        else
        {
            // Debug.Log(
                // $"[MAGIC_PROJ] LAUNCH id={projectileId} dist3d={distance:F3} " +
                // $"accel={speed:F3} avgSpeed={requiredSpeed:F3} flySec={flightTime:F3} " +
                // $"impact={(settings != null ? settings.impactType.ToString() : "null")} " +
                // $"uuAccel=3000 path=(t/T)^2 uu→unity=/52.5");
        }

        ProjectileData projectileData = CreateData(projectileId, distance, readyProjectile, startPos, target,
            adjustedTarget, requiredSpeed, settings, defaultSettings);
        projectileData.attackerEntityId = attackerEntityId;
        projectileData.castGeneration = castGeneration;

        AttachCastTimingSnapshot(projectileData);

        projectileData.flytime = flightTime;
        projectileData.lifetime = flightTime;
        projectileData.useLinearJourney = linearJourney;
        projectileData.lastPosition = Vector3.zero;
        LogReplayMagicShot(projectileData);
        SetPosition(readyProjectile, startPos);
        var rotation = GetRotation(adjustedTarget, startPos);
        SetRotation(readyProjectile, rotation);
 
        activeProjectiles[projectileId] = projectileData;

        int notifyCaster = castCaster > 0 ? castCaster : casterObjectId;
        ulong notifyGen = castGen != 0 ? castGen : castGeneration;
        if (notifyCaster > 0 && notifyGen != 0)
        {
            // Each skill shot calls LaunchProjectile once; presentation flush is idempotent after the first launch.
            SkillCastPipeline pipeline = SkillCastPipelinePacketServices.Pipeline;
            pipeline?.NotifyLocalProjectileLaunched(notifyCaster, notifyGen);
        }

        return projectileId;
    }
}
