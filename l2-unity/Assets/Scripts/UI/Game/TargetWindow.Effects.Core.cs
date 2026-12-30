using UnityEngine;
using UnityEngine.UIElements;
using System;
using System.Collections;

public partial class TargetWindow
{
    void TickEffectTimers()
    {
        if (_effectCells.Count == 0)
            return;
        for (int i = 0; i < _effectCells.Count; i++)
        {
            TargetEffectCell cell = _effectCells[i];
            cell?.Tooltip?.SyncRemaining(cell.EndsAt);
        }
    }

    public void RefreshEffectsIfSelected(int objectId)
    {
        TargetManager targets = TargetPacketServices.Targets;
        if (targets == null || !targets.HasTarget())
            return;
        TargetData data = targets.Target;
        if (data?.Identity == null || data.Identity.Id != objectId)
            return;
        _effectsObjectId = -1;
        _effectsSignature = 0;
        BindEffects(data);
    }

    /// <summary>
    /// Interlude TargetStatusWnd carries abnormal rows only for monsters / NPCs. A player target
    /// (self or another character) is name + HP chrome only: buffs travel through PartySpelled /
    /// the owner's BufferPanel, never through the target window.
    /// </summary>
    static bool CanShowTargetEffects(TargetData targetData)
    {
        EntityIdentity identity = targetData?.Identity;
        if (identity == null)
            return false;
        if (identity.Owned)
            return false;
        return identity.EntityType == EntityType.Monster || identity.EntityType == EntityType.NPC;
    }

    void BindEffects(TargetData targetData)
    {
        if (_effectsRow == null)
            return;
        if (targetData?.Identity == null || !CanShowTargetEffects(targetData))
        {
            ClearEffects();
            return;
        }

        Entity entity = targetData.GetEntity();
        var list = entity != null ? entity.TargetEffects : null;
        int objectId = targetData.Identity.Id;
        int signature = EffectsSignature(list);
        if (objectId == _effectsObjectId && signature == _effectsSignature)
            return;

        _effectsObjectId = objectId;
        _effectsSignature = signature;
        _effectsRow.Clear();
        _effectCells.Clear();

        if (list == null || list.Count == 0)
        {
            _effectsRow.style.display = DisplayStyle.None;
            RefreshPlateHeight();
            return;
        }

        int painted = 0;
        var seen = new System.Collections.Generic.HashSet<int>();
        var duplicateIds = new System.Collections.Generic.List<int>();
        for (int i = 0; i < list.Count; i++)
        {
            EffectHolder effect = list[i];
            if (effect == null || effect.Id <= 0)
                continue;
            if (!seen.Add(effect.Id))
            {
                duplicateIds.Add(effect.Id);
                continue;
            }
            if (TryAddEffectIcon(effect.Id, effect.Value, effect.Duration))
                painted++;
        }

        if (duplicateIds.Count > 0)
        {
            Debug.LogWarning(
                "[TargetWindow] duplicate abnormal skill ids from server npcId=" +
                (targetData.Identity != null ? targetData.Identity.NpcId : 0) +
                " objectId=" + objectId +
                " ids=" + string.Join(",", duplicateIds));
        }

        _effectsRow.style.display = painted > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        RefreshPlateHeight();
    }

    /// <summary>
    /// Opaque plate height of <c>Status_Interlude_Smallwindow2_Back1/2</c> and
    /// <c>Target_Interlude_SmallWindow2_Back3_ex</c> (rows 0..75 of the 128 px padded UTX; rows
    /// 76..127 are transparent). Matches <c>.target-window.expanded</c> and holds both
    /// <c>NpcInfo</c> (y=40..73) and <c>txtPledge</c>/<c>txtAlliance</c> (y=43..71).
    /// </summary>
    public const float ExpandedPlateHeightPx = 76f;

    /// <summary>
    /// The SmallWnd plate is 46 px; it swaps to the 76 px SmallWindow2 trio while the frame is
    /// expanded (persistent m_bExpand), for every target. The abnormal strip below the plate
    /// never changes it. Compact / expanded geometry and plate visibility come from USS on
    /// <c>.target-window</c> / <c>.target-window.expanded</c>.
    /// </summary>
    void RefreshPlateHeight()
    {
        if (_windowEle == null)
            return;

        // Retail: NCFrameCtrl sets the window height to expandExpHeight (76) whenever the frame is
        // expanded, and SetExpandMode swaps BackTex -> BackExpTex regardless of the target, so a
        // target without extra info (e.g. an NPC without property icons) still grows to 76 px.
        if (_expanded)
            _windowEle.AddToClassList("expanded");
        else
            _windowEle.RemoveFromClassList("expanded");

        ApplyScreenPosition();
    }
}