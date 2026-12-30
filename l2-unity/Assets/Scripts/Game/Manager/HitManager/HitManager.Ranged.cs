using System.Collections.Generic;
using UnityEngine;

public partial class HitManager
{
    /// <summary>
    /// [agent 1] A bow swing whose arrow has left the hand at AnimNotify_AttackShot. Its booked Attack rows are shown
    /// when the arrow arrives (ProjectileManager ArrowStick end of flight), through the same
    /// <see cref="TryPresentMeleeHitFromAttackPacket"/> → CombatEventPipeline.OnHit path as a melee row.
    /// </summary>
    sealed class ArrowInFlight
    {
        public GameObject Arrow;
        public RemoteMeleeHit Swing;
    }

    // Keyed by the arrow GameObject instance id (the projectile prefab handed back by OnHitMonster).
    readonly Dictionary<int, ArrowInFlight> _arrowsInFlight = new Dictionary<int, ArrowInFlight>();
    readonly List<int> _arrowScratch = new List<int>();
    readonly HashSet<string> _arrowErrorsLogged = new HashSet<string>();

    /// <summary>
    /// AnimNotify_AttackPreShot (Engine.u, native): the bow clip nocks the arrow. Only for a booked bow swing, so a
    /// skill clip that is not on the Attack packet does not nock here.
    /// </summary>
    public void NockArrowAtPreShot(Entity attacker)
    {
        if (attacker == null || attacker.Identity == null)
            return;
        RemoteMeleeHit pending;
        if (!_remoteHits.TryGetValue(attacker.Identity.Id, out pending) || pending == null || !pending.Ranged)
            return;
        NockEquippedArrow(attacker, "AttackPreShot");
    }

    /// <summary>
    /// Puts the arrow the attacker actually has equipped (paperdoll lhand item, Mobius
    /// Player.checkAndEquipArrows) on the bow hand and returns it. No arrow item, an item that is not an EtcItem, or
    /// a missing mesh is an error with the ids; nothing is substituted.
    /// </summary>
    public GameObject NockEquippedArrow(Entity attacker, string reason)
    {
        if (attacker == null)
            return null;
        Gear gear = attacker.Gear;
        if (gear == null)
        {
            LogArrowError(attacker, 0, "attacker has no Gear, the arrow cannot be nocked (" + reason + ")");
            return null;
        }

        GameObject inHand = gear.GetGoEtcItem();
        if (inHand != null)
            return inHand;

        int arrowId = attacker.Appearance != null ? attacker.Appearance.LHand : 0;
        if (arrowId <= 0)
        {
            LogArrowError(attacker, arrowId, "bow shot with no arrow in the paperdoll lhand (" + reason + ")");
            return null;
        }

        if (TablePacketServices.Items == null || TablePacketServices.Items.GetEtcItem(arrowId) == null)
        {
            LogArrowError(attacker, arrowId, "paperdoll lhand item is not an EtcItem in the item tables (" + reason + ")");
            return null;
        }

        attacker.ClearEtcRelease();
        attacker.EquipArrow(arrowId);
        inHand = gear.GetGoEtcItem();
        if (inHand == null)
            LogArrowError(attacker, arrowId, "arrow EtcItem mesh could not be attached (" + reason + ")");
        return inHand;
    }

    /// <summary>
    /// AnimNotify_AttackShot of a booked bow swing: the arrow leaves the right hand toward the row's target. The rows
    /// stay booked on the arrow. False when the arrow could not be launched (the reason is logged with ids).
    /// </summary>
    bool ReleaseBookedArrow(RemoteMeleeHit pending)
    {
        int rowIndex = AttackHitPresentation.LeadRowIndexForAttackerEffects(
            pending.ShotPlan, pending.Packet, pending.NextShotIndex);
        if (rowIndex < 0)
            rowIndex = 0;
        Hit row = AttackHitPresentation.ResolveHit(pending.Packet, rowIndex);
        Entity target = ResolveAttackHitTarget(pending.Target, row, pending.Packet.TargetId);
        if (target == null)
        {
            LogArrowError(pending.Attacker, 0, "bow shot target entity not found targetId=" + (row != null ? row.TargetId : 0));
            return false;
        }
        return ReleaseArrow(pending.Attacker, target, pending);
    }

    /// <summary>
    /// The equipped arrow leaves the right hand toward <paramref name="target"/>. <paramref name="carries"/> is the swing
    /// whose rows ride it (null: an extra arrow of a multi-shot skill clip, it only sticks).
    /// </summary>
    bool ReleaseArrow(Entity attacker, Entity target, RemoteMeleeHit carries)
    {
        GameObject arrow = NockEquippedArrow(attacker, "AttackShot");
        if (arrow == null)
            return false;

        IProjectileManager projectiles = ProjectilePacketServices.Projectiles;
        if (projectiles == null)
        {
            LogArrowError(attacker, 0, "no ProjectileManager to fly the arrow");
            return false;
        }

        Vector3 startPos = attacker.GetPositionRightHand();
        Transform aim = target.transform;
        // ArrowStick flight = ANProjectile accel (dirMul 3000 uu/s², fly = sqrt(2·d/3000)), computed in LaunchProjectile.
        ProjectileData settings = new ProjectileData(arrow, aim, startPos, aim);
        settings.impactType = ProjectileImpactType.ArrowStick;
        int attackerId = attacker.Identity != null ? attacker.Identity.Id : 0;
        int projectileId = projectiles.LaunchProjectile(attackerId, 0UL, arrow, startPos, aim, settings);
        if (projectileId < 0)
        {
            LogArrowError(attacker, 0, "ProjectileManager refused the arrow");
            return false;
        }

        attacker.ReleaseEtcItem();
        _arrowsInFlight[arrow.GetInstanceID()] = new ArrowInFlight { Arrow = arrow, Swing = carries };
        if (CombatTrace.Enabled)
            CombatTrace.Write("hit.arrow.release",
                "atk=" + (attacker.Identity != null ? attacker.Identity.Id : 0) +
                " tgt=" + (target.Identity != null ? target.Identity.Id : 0) + " projectile=" + projectileId +
                " rows=" + (carries == null ? "none" : carries.Packet == null ? "awaiting"
                    : ((carries.ShotPlan.ShotCount > 0 ? carries.ShotPlan.ShotCount : 1) - carries.NextShotIndex).ToString()));
        return true;
    }

    /// <summary>
    /// The arrow reached its target. True when it was one of ours: its rows are shown here, or, for a skill arrow whose
    /// rows have not arrived yet, the swing is marked so they show the moment MagicSkillLaunched brings them.
    /// </summary>
    bool TryPresentArrowArrival(GameObject arrow, Transform target, Vector3 hitPoint, Vector3 hitDirection)
    {
        if (arrow == null)
            return false;
        ArrowInFlight flight;
        int key = arrow.GetInstanceID();
        if (!_arrowsInFlight.TryGetValue(key, out flight) || flight == null)
            return false;
        _arrowsInFlight.Remove(key);

        if (target != null)
            HandleHitBody(arrow, target, hitPoint, hitDirection);
        if (flight.Swing == null)
            return true;
        if (flight.Swing.Packet == null)
        {
            flight.Swing.ArrowArrived = true;
            return true;
        }
        PresentAllRows(flight.Swing, "arrow-arrived");
        return true;
    }

    /// <summary>An arrow object destroyed in flight never arrives: its rows are shown now and that is logged.</summary>
    void TickArrowsInFlight()
    {
        if (_arrowsInFlight.Count == 0)
            return;
        _arrowScratch.Clear();
        foreach (KeyValuePair<int, ArrowInFlight> kv in _arrowsInFlight)
        {
            if (kv.Value == null || kv.Value.Arrow == null)
                _arrowScratch.Add(kv.Key);
        }

        for (int i = 0; i < _arrowScratch.Count; i++)
        {
            ArrowInFlight flight = _arrowsInFlight[_arrowScratch[i]];
            _arrowsInFlight.Remove(_arrowScratch[i]);
            if (flight == null || flight.Swing == null)
                continue;
            if (flight.Swing.Packet == null)
            {
                flight.Swing.ArrowArrived = true;
                continue;
            }
            Debug.LogError("[Attack] arrow destroyed before arrival attackerId=" + flight.Swing.AttackerId
                + "; its booked hit rows are shown now.");
            PresentAllRows(flight.Swing, "arrow-destroyed");
        }
        _arrowScratch.Clear();
    }

    void ClearArrowsInFlight()
    {
        _arrowsInFlight.Clear();
        _arrowScratch.Clear();
    }

    void LogArrowError(Entity attacker, int arrowItemId, string detail)
    {
        int attackerId = attacker != null && attacker.Identity != null ? attacker.Identity.Id : 0;
        string key = attackerId + ":" + arrowItemId + ":" + detail;
        if (!_arrowErrorsLogged.Add(key))
            return;
        Debug.LogError("[Attack] " + detail + " attackerId=" + attackerId
            + " attacker=" + (attacker != null ? attacker.GetType().Name : "null")
            + " lhandItemId=" + arrowItemId + "; booked hit rows are shown without an arrow.");
    }
}
