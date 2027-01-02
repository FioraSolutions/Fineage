using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    public void HandleHitBody(GameObject source, Transform target, Vector3 hitPointCollider, Vector3 hitDirection)
    {
        string sourceNameLower = source.name.ToLower();
        string etcNameLower = ETC_NAME.ToLower();

        if (sourceNameLower.IndexOf(etcNameLower) > -1)
        {
            HandleArrowHit(source, target, hitPointCollider, hitDirection);
        }
        else
        {
            // Debug.LogWarning("HitManager> HandleHit Errors no detected hit type");
        }
    }

    public void HandleHitCollider(
        Entity attaker,
        Transform attacker,
        Entity targetEntity,
        Vector3 hitCollider,
        Vector3 hitColliderDirection,
        bool shielded = false,
        bool soulshotThisHit = false)
    {
        string attackerName = attacker != null ? attacker.name : "null";
        // Debug.Log(
            // $"[HIT_FX] 6.HitManager.HandleHitCollider ENTER frame={Time.frameCount} t={Time.time:F3} " +
            // $"attacker={attackerName} target={(targetEntity != null ? targetEntity.name : "null")} " +
            // $"soulshot={(attaker != null && attaker.IsSoulshotCharged)} point={hitCollider}");

        if (targetEntity == null)
        {
            // Debug.LogWarning("[HIT_FX] 6.HitManager SKIP targetEntity=null");
            return;
        }

        int targetId = targetEntity.Identity != null ? targetEntity.Identity.Id : 0;
        Vector3 impactDir = ResolveSoulshotImpactDirection(attaker, targetEntity, hitCollider);
        Vector3 spawnPoint = ResolveSoulshotSpawnPoint(targetEntity, impactDir, hitCollider);

        EffectManager effects = GlobalEffectsPacketServices.Effects;
        if (effects == null)
        {
            // Debug.LogWarning("[HIT_FX] 6.HitManager SKIP effects=null");
            return;
        }

        if (soulshotThisHit)
        {
            LogSoulshotImpactOrientation(attaker, targetEntity, hitCollider, spawnPoint, impactDir);
            RecordPlayerImpactForEditMode(SoulshotImpactEffectId);
            effects.PlayerImpactEffect(SoulshotImpactEffectId, spawnPoint, impactDir, targetId);
            if (attaker != null)
                attaker.IsSoulshotCharged = false;
            return;
        }

        // Spiritshot only charges the weapon cast; never show melee SoulshotImpact on the mob.
        if (attaker != null && attaker.IsSpiritshotCharged)
            attaker.IsSpiritshotCharged = false;

        if (shielded)
        {
            spawnPoint = CombatShieldBlockPresentation.ResolveShieldImpactPoint(targetEntity, spawnPoint);
            RecordPlayerImpactForEditMode(CombatShieldBlockPresentation.ShieldBlockImpactEffectId);
            effects.PlayerImpactEffect(CombatShieldBlockPresentation.ShieldBlockImpactEffectId, spawnPoint, impactDir, targetId);
            return;
        }

        RecordPlayerImpactForEditMode(NormalImpactEffectId);
        effects.PlayerImpactEffect(NormalImpactEffectId, spawnPoint, impactDir, targetId);
    }

#if UNITY_EDITOR
    internal static readonly List<int> EditModePlayerImpactEffectIds = new List<int>();

    static void RecordPlayerImpactForEditMode(int effectId) => EditModePlayerImpactEffectIds.Add(effectId);
#else
    static void RecordPlayerImpactForEditMode(int _) { }
#endif

    private Entity ResolveEntityFromWorld(int entityId)
    {
        World world = GameWorld;
        if (entityId <= 0 || world == null)
            return null;

        return world.GetEntityNoLockSync(entityId);
    }

    private void HandleArrowHit(GameObject arrow, Transform target, Vector3 hitPointCollider, Vector3 hitDirection)
    {
        if (!target.CompareTag("Npc"))
        {
            return;
        }

        MonsterEntity entity = target.GetComponentInParent<MonsterEntity>();
        if (entity == null)
        {
            return;
        }

        entity.AttachArrowToNearestBone(arrow, hitPointCollider, target, hitDirection);

        Collider arrowCollider = arrow.GetComponent<Collider>();
        if (arrowCollider != null)
        {
            arrowCollider.enabled = false;
        }
    }
}
