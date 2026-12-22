using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static UnityEngine.Rendering.DebugUI;
using System.Collections;
using UnityEngine.UIElements;
using VContainer;

public partial class BufferPanel
{
    public void RefreshPenalty(EtcStatusUpdateDto etcStatusUpdatePacket)
    {
        _deathPenalty = etcStatusUpdatePacket.DeathPenalty;
        _weightPenalty = etcStatusUpdatePacket.WeightPenalty;
        _weaponPenalty = etcStatusUpdatePacket.WeaponPenalty;
        int[] forceCharge = etcStatusUpdatePacket.ForceCharge;

        if (forceCharge != null)
            UpsertPenaltyTrayCell(forceCharge[0], forceCharge[1]);

        UpsertPenaltyTrayCell(_deathPenalty[0], _deathPenalty[1]);
        UpsertPenaltyTrayCell(_weightPenalty[0], _weightPenalty[1]);
        UpsertPenaltyTrayCell(_weaponPenalty[0], _weaponPenalty[1]);
    }

    void UpsertPenaltyTrayCell(int skillId, int skillLevel)
    {
        if (skillLevel == 0)
        {
            DeleteDataCell(skillId, 0);
            return;
        }

        if (_filterData.IsContain(skillId))
        {
            DataCell existing = _filterData.FilterBySkillId(skillId);
            if (existing != null)
            {
                existing.RefreshData(skillId, true, skillLevel);
                existing.ShowCell(true);
            }
            return;
        }

        AddDataCell(skillId, skillLevel);
    }

    public void AddDataCell(int skillId, int skillLevel)
    {
        if (skillLevel == 0) return;
        SyncVisibility();
        if (_filterData.IsContain(skillId)) return;

        DataCell data = _filterData.GetEmptyCell();
        data.RefreshData(skillId, true, skillLevel);
        data.ShowCell(true);
        SyncVisibility();
    }

    public void AddDataCellToTime(int skillId, int skillLevel, int time)
    {
        // Live abnormals must appear even when the wire level is 0 (toggles use abnormalTime = -1
        // and may carry only an abnormal level). skillgrp lookup falls back to level 1.
        if (skillLevel <= 0)
            skillLevel = 1;

        Skillgrp skill = SkillGrps.GetSkill(skillId, skillLevel);
        if (skill == null)
            Debug.LogWarning($"BufferPanel.AddDataCellToTime: skillgrp missing skillId={skillId} level={skillLevel} — still showing tray cell");

        SyncVisibility();
        if (_filterData.IsContain(skillId))
        {
            DataCell existing = _filterData.FilterBySkillId(skillId);
            if (existing != null && time > 0)
            {
                existing.SetActiveTime(time);
                _bLink.StartBlinking(existing);
            }

            return;
        }

        RebindCellElseOnlyPenalty();
        DataCell data = _filterData.GetEmptyCell();
        data.RefreshData(skillId, true, skillLevel);
        data.ShowCell(true);
        data.SetActiveTime(time);
        _bLink.StartBlinking(data);
        SyncVisibility();
    }

    public void RemoveAllEffects()
    {
        List<DataCell> list = _filterData.GetListActiveAndBusy();
        ResetList(list);
        // Stale blink entries must go too — otherwise the next FullEffectSnapshot
        // re-adds into the same slots and the blink dict throws / aborts the rebuild.
        _bLink?.ClearAllBlinking();
        HideContentElseNoElements();
    }

    /// <summary>
    /// Interlude AbnormalStatusWnd.uc UpdateWindowSize: show the entire window (including the
    /// shared 12 px left drag rail) when at least one abnormal/penalty icon is active, and hide
    /// the entire window when 0 icons are active (#2460).
    /// </summary>
    public void SyncVisibility()
    {
        bool hasElements = _filterData != null && _filterData.HasElements();
        if (hasElements)
        {
            if (_windowEle != null)
                ShowWindow();
            if (_content != null)
                _content.style.opacity = 1;
        }
        else
        {
            if (_content != null)
                _content.style.opacity = 0;
            if (_windowEle != null)
                HideWindow();
        }
    }

    private void HideContentElseNoElements()
    {
        SyncVisibility();
    }

    private void ResetList(List<DataCell> list)
    {
        if (list != null && list.Count > 0)
        {
            foreach (DataCell cell in list)
            {
                _bLink?.StopBlinking(cell.GetPosition());
                cell.ResetData();
                cell.ShowCell(false);
            }
        }
    }
}
