using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using System;
using System.Linq;
using System.Collections.Generic;
using VContainer;

public partial class InventoryWindow
{
    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        CreateTabs();

        CreateMinimizedWindow();

        yield return new WaitForEndOfFrame();
    }

    void RefreshHennaSlots()
    {
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        int classId = player?.Identity != null ? player.Identity.PlayerClass : 0;
        InterludeHennaSlots.ApplySlotVisibility(_windowEle, classId);
    }
}