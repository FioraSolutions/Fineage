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

    bool _loggedMissingPlates;

    /// <summary>
    /// The SmallWnd plate is 46 px; it swaps to the 76 px SmallWindow2 trio while the player
    /// clan/alliance block or the NpcInfo property tree is open. The abnormal strip below the plate
    /// never changes it.
    /// </summary>
    void RefreshPlateHeight()
    {
        if (_windowEle == null)
            return;

        bool pledgeOpen = PledgePanelOpen;
        bool hasProperties = pledgeOpen
            || (_expanded
                && _propertiesRow != null
                && _propertiesRow.childCount > 0);

        if (hasProperties)
            _windowEle.AddToClassList("expanded");
        else
            _windowEle.RemoveFromClassList("expanded");

        float targetHeight;
        if (hasProperties)
        {
            targetHeight = ExpandedPlateHeightPx;
            _windowEle.style.height = targetHeight;
        }
        else if (InterludeWindowLayout.TryWindowSize(TargetWindowLayoutName, out _, out float compactHeight))
        {
            targetHeight = compactHeight;
            _windowEle.style.height = targetHeight;
        }
        else
        {
            Debug.LogError("[TargetWindow] Failed to resolve compact window size for '" + TargetWindowLayoutName + "'.");
            return;
        }

        VisualElement compact = _windowEle.Q<VisualElement>("BackTex");
        VisualElement expandedFrame = _windowEle.Q<VisualElement>("BackExpTex");
        if (compact == null || expandedFrame == null)
        {
            if (!_loggedMissingPlates)
            {
                _loggedMissingPlates = true;
                Debug.LogError(
                    "[TargetWindow] Missing plate container in '" + TargetWindowLayoutName +
                    "' (BackTex=" + (compact != null) + ", BackExpTex=" + (expandedFrame != null) + ").");
            }
        }
        else
        {
            compact.style.display = hasProperties ? DisplayStyle.None : DisplayStyle.Flex;
            expandedFrame.style.display = hasProperties ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasProperties)
            {
                // Sync immediately so BackExpTex and its stretched middle strip are not clipped to the
                // initial 46 px box while waiting for the next GeometryChangedEvent layout pass.
                expandedFrame.style.height = targetHeight;
                expandedFrame.style.maxHeight = targetHeight;
                VisualElement expandedMid = expandedFrame.Q<VisualElement>("BackExpTex2");
                if (expandedMid != null)
                {
                    expandedMid.style.height = targetHeight;
                    expandedMid.style.maxHeight = targetHeight;
                }
            }
        }

        PlaceExpandButtonOnRail();
    }

    /// <summary>
    /// The frame expander is the left rail's own widget: retail draws it flush with the window edge,
    /// on the same line as the title-bar close button. It keeps the authored 15 px face — wider than
    /// the 12 px gutter, so it overhangs the plate — and its centre is aligned with the authored close
    /// button. Opening NpcInfo grows the plate and must not drag the chevron down, so the reference is
    /// the close button, not the live window height.
    /// </summary>
    void PlaceExpandButtonOnRail()
    {
        if (_expandButton == null)
            return;

        // Fixed authored face size, one pixel in from the window's left edge. The chevron is the
        // frame's own widget, so it is not derived from the 12 px gutter: a 15 px face is wider than
        // the rail and overhangs onto the plate, which is how it reads in the original client.
        SetExpandButtonSize(ExpandButtonFaceSize);

        // Line the chevron up with the authored close button: same vertical centre, which is the
        // "just under the frame top" position the original client shows.
        float closeLeft;
        float closeTop;
        float closeWidth;
        float closeHeight;
        float centreY;
        if (InterludeWindowLayout.TryControlRect(
                TargetWindowLayoutName, CloseControlName,
                out closeLeft, out closeTop, out closeWidth, out closeHeight))
        {
            centreY = closeTop + (closeHeight * 0.5f);
        }
        else
        {
            float compactHeight;
            if (!InterludeWindowLayout.TryWindowSize(TargetWindowLayoutName, out closeWidth, out compactHeight))
                return;
            centreY = compactHeight * 0.5f;
        }

        float buttonHeight = _expandButton.resolvedStyle.height;
        if (float.IsNaN(buttonHeight) || buttonHeight <= 0f)
            buttonHeight = ExpandButtonFaceSize;

        _expandButton.style.left = ExpandButtonLeftInset;
        _expandButton.style.top = Mathf.Max(0f, centreY - (buttonHeight * 0.5f));
    }

    void SetExpandButtonSize(float size)
    {
        _expandButton.style.width = size;
        _expandButton.style.height = size;
        _expandButton.style.minWidth = size;
        _expandButton.style.minHeight = size;
        _expandButton.style.maxWidth = size;
        _expandButton.style.maxHeight = size;
    }

    const string TargetWindowLayoutName = "TargetStatusWnd";
    const string CloseControlName = "btnClose";

    /// <summary>Authored face size of <c>Target_Interlude_InfoButton</c>, used before the first layout.</summary>
    const float ExpandButtonFaceSize = 15f;

    /// <summary>Distance from the window's left edge; the authored art sits 1 px in.</summary>
    const float ExpandButtonLeftInset = 1f;
}
