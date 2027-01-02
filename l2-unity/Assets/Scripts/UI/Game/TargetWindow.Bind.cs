using UnityEngine;
using UnityEngine.UIElements;

public partial class TargetWindow
{
    void BindTarget(TargetData targetData)
    {
        _lastTargetData = targetData;
        TargetKind nextKind = TargetKindResolver.Resolve(targetData?.Identity);
        TargetKind previousKind = _targetKind;
        _targetKind = nextKind;

        if (nextKind == TargetKind.None)
        {
            ClearEffects();
            ClearProperties();
            _pledgeClanId = 0;
            _expanded = false;
            ApplyLayout(TargetWindowLayoutResolver.Resolve(TargetKind.None, null, false, false));
            RefreshPlateHeight();
            return;
        }

        if (previousKind != nextKind)
            OnTargetKindChanged(previousKind, nextKind);

        bool isCharacter = nextKind == TargetKind.Self || nextKind == TargetKind.Player;
        bool isMobLike = nextKind == TargetKind.Mob || nextKind == TargetKind.Npc || nextKind == TargetKind.Summon;

        if (isCharacter)
        {
            _pledgeClanId = targetData.Identity.ClanId;
            BindPledgeCrestIds(targetData);
        }

        bool paintedMobPropertyIcons = false;
        if (isMobLike)
        {
            BindProperties(targetData);
            paintedMobPropertyIcons = _propertiesRow != null && _propertiesRow.childCount > 0;
            // Retail keeps m_bExpand across target changes; the expanded frame stays 76 px even when
            // the new target has no extra info to show.
        }

        TargetWindowLayout layout = TargetWindowLayoutResolver.Resolve(
            nextKind,
            targetData,
            _expanded,
            isMobLike && paintedMobPropertyIcons);
        ApplyLayout(layout);

        if (layout.ShowPledge)
        {
            RefreshPledgeLabels();
            RefreshPledgeCrests();
        }

        if (layout.ShowMobEffectIcons)
            BindEffects(targetData);
        else
            ClearEffects();

        RefreshPlateHeight();
    }

    void OnTargetKindChanged(TargetKind previousKind, TargetKind nextKind)
    {
        bool wasCharacter = previousKind == TargetKind.Self || previousKind == TargetKind.Player;
        bool isCharacter = nextKind == TargetKind.Self || nextKind == TargetKind.Player;
        bool wasMobLike = previousKind == TargetKind.Mob || previousKind == TargetKind.Npc || previousKind == TargetKind.Summon;
        bool isMobLike = nextKind == TargetKind.Mob || nextKind == TargetKind.Npc || nextKind == TargetKind.Summon;

        if (wasCharacter && isMobLike)
        {
            _boundObjectId = -1;
            _boundNpcId = -1;
        }
        else if (wasMobLike && isCharacter)
        {
            _boundObjectId = -1;
            _boundNpcId = -1;
            if (_propertiesRow != null)
            {
                _propertiesRow.Clear();
                _propertiesRow.style.display = DisplayStyle.None;
            }
        }
    }

    void ReapplyTargetPresentation()
    {
        if (_lastTargetData?.Identity == null && _targetKind == TargetKind.None)
        {
            ApplyLayout(TargetWindowLayoutResolver.Resolve(TargetKind.None, null, false, false));
            RefreshPlateHeight();
            return;
        }

        BindTarget(_lastTargetData);
    }

    public static bool HasMobPropertyIcons(TargetData targetData)
    {
        if (targetData?.Identity == null)
            return false;
        int npcId = targetData.Identity.NpcId;
        Npcgrp npcgrp = TablePacketServices.GetNpcgrpIfInjected(npcId);
        if (npcgrp == null)
            return false;
        int[] skillIds = npcgrp != null ? npcgrp.PropertySkillIds : null;
        int[] skillLevels = npcgrp != null ? npcgrp.PropertySkillLevels : null;
        return skillIds != null && skillLevels != null
            && skillIds.Length > 0 && skillIds.Length == skillLevels.Length;
    }
}