using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PetStatusWindow : L2Window
{
    /// <summary>
    /// PetStatusWnd.uc <c>HandlePetStatusShow</c> + <c>HandlePetInfoUpdate</c>: a new summon clears the window,
    /// shows it, takes focus, and fills name / HP / MP / fatigue.
    /// </summary>
    public void ApplyInfo(SummonInfoNetMsg msg)
    {
        if (msg == null || msg.ObjectId <= 0)
            return;

        if (!IsWindowBuilt)
        {
            // Window tree not cloned yet: keep it and paint on the first frame after BuildWindow.
            _pendingInfo = msg;
            return;
        }

        bool isNewSummon = msg.ObjectId != _summonObjectId;
        bool kindChanged = msg.Kind != _summonKind;
        _summonObjectId = msg.ObjectId;
        _summonKind = msg.Kind;

        if (isNewSummon || kindChanged)
        {
            // PetStatusShow starts from Clear(): stale bars and the previous summon's buffs must not survive.
            _effects.Clear();
            _effectsSignature = 0;
            _showBuffs = false;
            ResetPlates();
            ApplyPlateVisibility();
            ShowWindow();
        }

        SetName(msg.Name);
        SetBar(_hpBar, _hpBarBg, msg.Hp, msg.MaxHp);
        SetBar(_mpBar, _mpBarBg, msg.Mp, msg.MaxMp);
        // Mobius PetStatusUpdate: a pet sends current_feed / max_meal (0..100 %), a servitor its remaining /
        // total lifetime in seconds. Both are the window's third gauge, so the bar is a plain ratio.
        SetBar(_fatigueBar, _fatigueBarBg, msg.Feed, msg.MaxFeed);

        if (msg.Dead)
        {
            // Retail keeps the window up for a dead summon until PetDelete removes it (bars at 0).
            SetBar(_hpBar, _hpBarBg, 0, msg.MaxHp);
        }
    }

    /// <summary>PetStatusWnd.uc <c>HandlePetStatusClose</c>: the summon is gone (dismissed, expired, died).</summary>
    public void ApplyGone(SummonGoneNetMsg msg)
    {
        if (msg == null)
            return;
        if (msg.ObjectId != 0 && _summonObjectId != 0 && msg.ObjectId != _summonObjectId)
            return;

        _summonObjectId = 0;
        _summonKind = SummonKindNet.None;
        _effects.Clear();
        _effectsSignature = 0;
        _showBuffs = false;
        ResetPlates();
        ApplyPlateVisibility();

        if (IsWindowBuilt)
            HideWindow();
    }

    /// <summary>
    /// PetStatusWnd.uc <c>HandlePetStatusSpelledList</c>: the AbnormalStatusUpdate of the summon object id replaces
    /// the tray (one 16 px icon per abnormal, 10 per row). Buffs and debuffs both come through here.
    /// </summary>
    public void ApplyAbnormals(int objectId, IReadOnlyList<EffectHolder> effects)
    {
        if (objectId == 0 || objectId != _summonObjectId)
            return;

        int signature = EffectsSignature(effects);
        if (signature == _effectsSignature && SameCount(effects, _effects.Count))
            return;

        _effectsSignature = signature;
        _effects.Clear();
        if (effects != null)
        {
            for (int i = 0; i < effects.Count; i++)
                _effects.Add(effects[i]);
        }

        RebuildStatusIcons();
    }

    private void SetName(string name)
    {
        if (_petName == null)
            return;
        _petName.text = string.IsNullOrEmpty(name) ? "" : name;
    }

    /// <summary>
    /// The Clear() a show does before filling: every plate returns to empty bars and hidden tray, whichever
    /// one the next SummonInfo makes active.
    /// </summary>
    private void ResetPlates()
    {
        foreach (var pair in _boundPlates)
        {
            BoundPlate plate = pair.Value;
            if (plate.Name != null)
                plate.Name.text = "";
            SetBar(plate.HpBar, plate.HpBarBg, 0, 0);
            SetBar(plate.MpBar, plate.MpBarBg, 0, 0);
            SetBar(plate.FatigueBar, plate.FatigueBarBg, 0, 0);
            if (plate.StatusIcon != null)
            {
                plate.StatusIcon.Clear();
                plate.StatusIcon.style.display = DisplayStyle.None;
            }
        }
    }

    private void SetBar(VisualElement bar, VisualElement background, int value, int maxValue)
    {
        if (bar == null || background == null)
            return;

        float ratio = maxValue > 0 ? Mathf.Clamp01((float)value / maxValue) : 0f;
        L2ResourceBarView.SetFill(bar, background, ratio);
    }

    /// <summary>Rebuilds the StatusIconCtrl grid from <see cref="_effects"/> (16 px faces, 10 columns).</summary>
    private void RebuildStatusIcons()
    {
        if (_statusIcon == null)
            return;

        _statusIcon.Clear();
        for (int i = 0; i < _effects.Count; i++)
        {
            EffectHolder effect = _effects[i];
            if (effect == null || effect.Id <= 0)
                continue;

            int column = i % StatusIconMaxColumns;
            int row = i / StatusIconMaxColumns;

            var icon = new VisualElement();
            icon.name = "status-icon-" + effect.Id;
            icon.AddToClassList("l2-abnormal-icon");
            icon.AddToClassList("pet-status-icon");
            icon.pickingMode = PickingMode.Ignore;
            icon.style.position = Position.Absolute;
            icon.style.left = column * StatusIconStepX;
            icon.style.top = row * StatusIconStepY;
            icon.style.width = StatusIconSize;
            icon.style.height = StatusIconSize;
            // PetStatusWnd.uc Info.Size = 16; .l2-abnormal-icon is 24px — pin the retail face (PartyWnd.uc same).
            icon.style.minWidth = StatusIconSize;
            icon.style.minHeight = StatusIconSize;
            icon.style.maxWidth = StatusIconSize;
            icon.style.maxHeight = StatusIconSize;

            if (!TryPaintSkillIcon(icon, effect.Id))
            {
                Debug.LogError(
                    "[Pet] PetStatusWnd.StatusIcon: no icon for abnormal skill id " + effect.Id +
                    " (skillgrp/named icon missing) — the summon tray would show an empty slot.");
                continue;
            }

            _statusIcon.Add(icon);
        }
    }

    /// <summary>Same icon resolution the target abnormal strip uses: skillgrp icon first, then the named slots.</summary>
    private static bool TryPaintSkillIcon(VisualElement icon, int skillId)
    {
        int value = 1;
        int level = AbnormalEffectTooltipBuilder.ResolveSkillLevel(skillId, value);
        Skillgrp skill = TablePacketServices.SkillGrps != null
            ? TablePacketServices.SkillGrps.GetSkill(skillId, level)
            : null;

        if (skill != null && L2SlotIconView.TrySetNamedIcon(icon, skill.Icon))
            return true;
        if (L2SlotIconView.TrySetNamedIcon(icon, "icon.skill" + skillId))
            return true;
        if (L2SlotIconView.TrySetNamedIcon(icon, "skill" + skillId))
            return true;
        return false;
    }

    private static bool SameCount(IReadOnlyList<EffectHolder> effects, int count)
    {
        int actual = effects?.Count ?? 0;
        return actual == count;
    }

    private static int EffectsSignature(IReadOnlyList<EffectHolder> effects)
    {
        if (effects == null || effects.Count == 0)
            return 0;
        unchecked
        {
            int hash = effects.Count;
            for (int i = 0; i < effects.Count; i++)
            {
                EffectHolder effect = effects[i];
                if (effect == null)
                    continue;
                hash = (hash * 397) ^ effect.Id;
                hash = (hash * 397) ^ effect.Value;
                hash = (hash * 397) ^ effect.Duration;
            }
            return hash;
        }
    }
}
