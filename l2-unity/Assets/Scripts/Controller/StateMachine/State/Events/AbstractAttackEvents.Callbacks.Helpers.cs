using UnityEngine;
using System;

public abstract partial class AbstractAttackEvents
{
    /// <summary>
    /// StartShoot clip event: the caster stops following its aim when the projectile leaves. The arrow itself (bow
    /// attack and bow skill alike) is HitManager's: nocked at AnimNotify_AttackPreShot, released at AnimNotify_AttackShot
    /// with the booked rows on it.
    /// </summary>
    private void CallBackStartShoot(string animName)
    {
        CombatPacketServices.Facing?.EndFollow(ResolveFacingObjectId(), "shoot");
    }

    private static bool IsMeleeAttackShotAnim(string animName, PlayerEntity player)
    {
        if (string.IsNullOrEmpty(animName))
        {
            return false;
        }

        if (player != null && CombatStyleEntity.IsRanged(player))
        {
            return false;
        }

        // SpAtk06 (AnimationCombo_Interlude "X": Ultimate Evasion, Dash, Focus Chance,
        // Escape Shackle) is a self-buff gesture in every race — hands up, no weapon
        // contact.
        if (animName.IndexOf("SpAtk06", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        bool isJatk = animName.IndexOf("jatk", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool isSpAtk = animName.IndexOf("SpAtk", System.StringComparison.OrdinalIgnoreCase) >= 0;
        return isJatk || isSpAtk;
    }
}
