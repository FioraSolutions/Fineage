using UnityEngine;
using System;

public static partial class AttackTimingHelper
{
    public static void RotateFaceToMonster(Entity entity)
    {
        // Transform monster = DomainPacketServices.LocalPlayer.Target;
        // if (monster == null || entity == null) return;
        //
        // RotationService.Instance.RotateTowards(entity.transform, monster.position, () =>
        // {
        //     Entity monsterEntity = monster.GetComponent<Entity>();
        //     if (monsterEntity == null) return;
        //
        //     float monsterHeight = monsterEntity.Appearance.CollisionHeight;
        //     Vector3 monsterFacePosition = monster.position + Vector3.up * (monsterHeight * 0.8f);
        //
        //     Vector3 startPoint = entity.transform.position + Vector3.up * 1.5f;
        //     Vector3 lookDir = (monsterFacePosition - startPoint).normalized;
        //     float verticalAngle = Mathf.Asin(lookDir.y) * Mathf.Rad2Deg;
        //
        //     float spineAngle = Mathf.Clamp(verticalAngle * 0.4f, -15f, 10f);
        //     Vector3 spineRotation = new Vector3(0, 0, spineAngle);
        //
        //     float armAngle = Mathf.Clamp(verticalAngle * 0.3f, -20f, 10f);
        //     Vector3 armRotation = new Vector3(0, 0, armAngle);
        //
        //     if (entity is PlayerEntity playerEntity)
        //     {
        //         playerEntity.SetProceduralSpinePose(spineRotation);
        //         playerEntity.SetProceduralRightUpperArmPose(armRotation);
        //     }
        // });
    }

    public static float ResolveServerLikeAttackDurationMs(PlayerEntity player)
    {
        return ResolveAttackCycleMs(player, null);
    }

    public static float ResolvePAtkSpd(Entity entity)
    {
        if (entity == null || entity.Stats == null)
            return 333f;

        return ResolvePAtkSpdValues(entity.Stats.PAtkSpd, entity.Stats.BasePAtkSpeed);
    }

    /// <summary>
    /// Resolves effective melee PAtkSpd for server-parity attack cycle math (<c>500000 / pAtkSpd</c>).
    /// Live <paramref name="pAtkSpd"/> (updated by Zone V2 <c>NetUserInfo</c>/<c>EntitySpawn</c> and legacy
    /// <c>UserInfo</c>) always wins over <paramref name="basePAtkSpeed"/>, which is seeded to 300 on char-select.
    /// </summary>
    public static float ResolvePAtkSpdValues(int pAtkSpd, float basePAtkSpeed)
    {
        if (pAtkSpd > 1)
            return pAtkSpd;

        if (basePAtkSpeed > 1f)
            return basePAtkSpeed;

        return 333f;
    }

    /// <summary>
    /// Mobius Formulas.calculateTimeBetweenAttacks (500000 / pAtkSpd) for every weapon, bow included: the whole clip
    /// plays over it, the bow's AnimNotify_AttackShot releases the arrow and the hit lands on arrival.
    /// </summary>
    public static float ResolveAttackCycleMs(Entity entity, string animName)
    {
        return CalcBaseParam.CalculateTimeL2j(ResolvePAtkSpd(entity));
    }
}
