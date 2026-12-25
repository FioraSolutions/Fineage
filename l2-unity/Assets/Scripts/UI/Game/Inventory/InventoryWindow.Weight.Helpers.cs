using System;
using System.Collections;
using System.Linq;
using UnityEngine.UIElements;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class InventoryWindow
{
    public void UpdateStats(PlayerStats stats)
    {
        if (stats == null)
            return;

        _currentWeight = stats.CurrWeight;
        _maximumWeight = stats.MaxWeight;
        float weightRatio = stats.MaxWeight > 0
            ? (float)stats.CurrWeight / stats.MaxWeight
            : 0f;
        if (_weightLabel != null)
            _weightLabel.text = $"{weightRatio * 100f:0.00}%";

        if (_weightFill == null || _weightTrack == null)
            return;

        L2ResourceBarView.SetFill(_weightFill, _weightTrack, weightRatio);
    }
}