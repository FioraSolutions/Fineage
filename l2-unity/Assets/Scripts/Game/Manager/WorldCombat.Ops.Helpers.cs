using System;

using System.Collections;
using System.Collections.Generic;
using System.Xml;
using UnityEngine;
using static StatusUpdate;
using static UnityEngine.EventSystems.EventTrigger;

public partial class WorldCombat : MonoBehaviour
{
    public void StatusUpdate(Entity entity,  PlayerStats pis , PlayerStatus psi , int id)
    {
        PlayerStatus status = (PlayerStatus)entity.Status;
        PlayerStats stats = (PlayerStats) entity.Stats;

        stats.Exp = pis.Exp;
        stats.Str = pis.Str;
        stats.Dex = pis.Dex;
        stats.Con = pis.Con;
        stats.Int = pis.Int;
        stats.Wit = pis.Wit;
        stats.Men = pis.Men;


        status.SetHp(psi.GetHp());
        stats.MaxHp = pis.MaxHp;
        status.SetMp(psi.GetMp());
        stats.MaxMp = pis.MaxMp;
        stats.Sp = pis.Sp;

        PlayerResourceCaps.ReconcilePlayerVitals(stats, status);

        stats.Karma = pis.Karma;
        status.PvpFlag = psi.PvpFlag;

        stats.CurrWeight = pis.CurrWeight;
        stats.MaxWeight = pis.MaxWeight;

        stats.PAtk = pis.PAtk;
        //Debug.Log(" StatusUpdate " + pis.PAtkSpd);
        stats.PAtkSpd = pis.PAtkSpd;
    }

    public void StatusUpdate(Entity entity, List<StatusUpdate.Attribute> attributes , int id, bool hpIsSkillCost = false, bool suppressCombatPresentation = false) {
       // Debug.Log("Word combat: Status update");
        Status status = entity.Status;
        Stats stats = entity.Stats;
        float hpBefore = status != null ? (float)status.GetHp() : 0f;
        bool loadGaugeDirty = false;

        foreach (StatusUpdate.Attribute attribute in attributes) {
            //Debug.Log("World Combat Update Status UPDATE +++++++ Iteration ID " + attribute.id + " VALUE " + attribute.value + " NPC " + id);
            switch((AttributeType) attribute.id) {
                case AttributeType.LEVEL:
                    stats.Level = attribute.value;
                    break;
                case AttributeType.EXP:
                    ((PlayerStats) stats).Exp = attribute.value;
                    break;
                case AttributeType.STR:
                    ((PlayerStats) stats).Str = (byte)attribute.value;
                    break;
                case AttributeType.DEX:
                    ((PlayerStats) stats).Dex = (byte)attribute.value;
                    break;
                case AttributeType.CON:
                    ((PlayerStats) stats).Con = (byte)attribute.value;
                    break;
                case AttributeType.INT:
                    ((PlayerStats) stats).Int = (byte)attribute.value;
                    break;
                case AttributeType.WIT:
                    ((PlayerStats) stats).Wit = (byte)attribute.value;
                    break;
                case AttributeType.MEN:
                    ((PlayerStats) stats).Men = (byte)attribute.value;
                    break;
                case AttributeType.CUR_HP:
                    // #2457: hold the target's HP decrease until its booked hit row is presented (AttackShot).
                    if (!hpIsSkillCost && DeferredTargetHp.TryHoldHpDrop(entity, id, attribute.value, Time.unscaledTime))
                        break;
                    StatusUpdateVitalAttributes.TryApply(status, stats, attribute.id, attribute.value);
                    break;
                case AttributeType.MAX_HP:
                case AttributeType.CUR_MP:
                case AttributeType.MAX_MP:
                case AttributeType.CUR_CP:
                case AttributeType.MAX_CP:
                    StatusUpdateVitalAttributes.TryApply(status, stats, attribute.id, attribute.value);
                    break;
                case AttributeType.SP:
                    ((PlayerStats) stats).Sp = attribute.value;
                    break;
                case AttributeType.CUR_LOAD:
                case AttributeType.MAX_LOAD:
                    if (StatusUpdateLoadAttributes.TryApply(stats, attribute.id, attribute.value))
                        loadGaugeDirty = true;
                    break;
                case AttributeType.P_ATK:
                    ((PlayerStats) stats).PAtk = attribute.value;
                    break;
                case AttributeType.ATK_SPD:
                    StatusUpdateSpeedAttributes.TryApply(entity, attribute.id, attribute.value);
                    break;
                case AttributeType.P_DEF:
                    ((PlayerStats) stats).PDef = attribute.value;
                    break;
                case AttributeType.P_EVASION:
                    ((PlayerStats)stats).PEvasion = attribute.value;
                    break;
                case AttributeType.P_ACCURACY:
                    ((PlayerStats)stats).PAccuracy = attribute.value;
                    break;
                case AttributeType.P_CRITICAL:
                    ((PlayerStats)stats).PCritical = attribute.value;
                    break;
                case AttributeType.M_EVASION:
                    ((PlayerStats)stats).MEvasion = attribute.value;
                    break;
                case AttributeType.M_ACCURACY:
                    ((PlayerStats)stats).MAccuracy = attribute.value;
                    break;
                case AttributeType.M_CRITICAL:
                    ((PlayerStats)stats).MCritical = attribute.value;
                    break;
                case AttributeType.M_ATK:
                    ((PlayerStats) stats).MAtk = attribute.value;
                    break;
                case AttributeType.CAST_SPD:
                    StatusUpdateSpeedAttributes.TryApply(entity, attribute.id, attribute.value);
                    break;
                case AttributeType.M_DEF:
                    ((PlayerStats) stats).MDef = attribute.value;
                    break;
                case AttributeType.PVP_FLAG:
                case AttributeType.KARMA:
                    StatusUpdateSocialAttributes.TryApply(status, stats, attribute.id, attribute.value);
                    break;
            }
        }

        StatusUpdateVitalAttributes.ReconcilePlayerCaps(entity.Status, entity.Stats);

        if (loadGaugeDirty)
            PlayerLoadGaugeUiRefresh.RefreshIfLocalPlayer(entity);

        // Mobius DamOverTime notifyDamageReceived: StatusUpdate HP drops (poison/bleed)
        // still play the hit reaction even without an Attack packet.
        // Select/AOI StatusUpdate is a no-op when EntitySpawn already carried CurHp.
        // A skill's own hpConsume (Mobius reduceHp isHPConsumption) is NOT damage: the server flags the packet and the
        // client must show no hurt voice / flinch for it (Body To Mind, Zealot, Sacrifice …).
        float hpAfter = status != null ? (float)status.GetHp() : 0f;
        if (!suppressCombatPresentation && !hpIsSkillCost && hpAfter + 0.5f < hpBefore)
            CombatPipelineRuntime.OnHpDrop(entity, hpBefore - hpAfter);
    }
}
