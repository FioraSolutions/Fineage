using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using System;

public partial class CharacterInfoWindow
{
    VisualElement _weightBarHost;

    void CacheWeightBarHost()
    {
        if (_weightBarHost != null || _weightBar == null)
            return;
        _weightBarHost = _weightBar.parent;
    }

    void UpdateSocialInterlude(PlayerStats stats)
    {
        if (_karmaLabel != null)
            _karmaLabel.text = stats.Karma.ToString();
        if (_pvpLabel != null)
            _pvpLabel.text = $"{stats.PvpKills} / {stats.PkKills}";
        if (_recLabel != null)
            _recLabel.text = stats.RecomHave.ToString();
        if (_recLeftLabel != null)
            _recLeftLabel.text = stats.RecomLeft.ToString();
    }

    void UpdateBarsInterlude(PlayerStatus status, PlayerStats stats)
    {
        int hpMax = PlayerResourceCaps.EffectiveMax(stats.MaxHp, status.GetHp());
        int hpCur = PlayerResourceCaps.DisplayCurrent(status.GetHp(), hpMax);
        int mpMax = PlayerResourceCaps.EffectiveMax(stats.MaxMp, status.GetMp());
        int mpCur = PlayerResourceCaps.DisplayCurrent(status.GetMp(), mpMax);
        int cpMax = PlayerResourceCaps.EffectiveMax(stats.MaxCp, status.Cp);
        int cpCur = PlayerResourceCaps.DisplayCurrent(status.Cp, cpMax);

        if (_hpLabel != null)
            _hpLabel.text = $"{hpCur}/{hpMax}";
        if (_mpLabel != null)
            _mpLabel.text = $"{mpCur}/{mpMax}";
        if (_cpLabel != null)
            _cpLabel.text = $"{cpCur}/{cpMax}";
        if (_spLabel != null)
            _spLabel.text = ((long)stats.Sp).ToString();

        float expRatio = LevelExpRatio(stats);
        if (_expLabel != null)
            _expLabel.text = $"{expRatio * 100f:0.00}%";

        float weightRatio = stats.MaxWeight > 0 ? (float)stats.CurrWeight / stats.MaxWeight : 0f;
        if (_weightLabel != null)
            _weightLabel.text = $"{weightRatio * 100f:0.00}%";

        L2ResourceBarView.SetFill(
            _hpBar, _hpBarBg, PlayerResourceCaps.BarFillRatio(status.GetHp(), stats.MaxHp));
        L2ResourceBarView.SetFill(
            _mpBar, _mpBarBg, PlayerResourceCaps.BarFillRatio(status.GetMp(), stats.MaxMp));
        L2ResourceBarView.SetFill(
            _cpBar, _cpBarBg, PlayerResourceCaps.BarFillRatio(status.Cp, stats.MaxCp));

        if (expRatio <= 0.0001f)
            ClearFill(_expBar);
        else
            L2ResourceBarView.SetFill(_expBar, _expBarBg, expRatio);

        CacheWeightBarHost();
        ApplyWeightBarTier(weightRatio);
        if (weightRatio <= 0.0001f)
            ClearFill(_weightBar);
        else
            L2ResourceBarView.SetFill(_weightBar, _weightBarBg, weightRatio);
    }

    static void ClearFill(VisualElement bar)
    {
        if (bar == null)
            return;
        bar.style.width = 0;
    }

    static float LevelExpRatio(PlayerStats stats)
    {
        int lvl = stats.Level;
        long cur = LevelServer.GetExp(lvl);
        long next = LevelServer.GetExp(lvl + 1);
        if (cur < 0 || next <= cur)
            return 0f;
        double r = (stats.Exp - cur) / (double)(next - cur);
        if (double.IsNaN(r))
            return 0f;
        return Mathf.Clamp01((float)r);
    }

    void ApplyWeightBarTier(float ratio)
    {
        if (_weightBarHost == null)
            return;

        for (int tier = 2; tier <= 5; tier++)
            _weightBarHost.RemoveFromClassList($"il-native-charinfo-weight-tier-{tier}");

        int activeTier = 1;
        if (ratio >= 0.8f) activeTier = 5;
        else if (ratio >= 0.66f) activeTier = 4;
        else if (ratio >= 0.5f) activeTier = 3;
        else if (ratio >= 0.33f) activeTier = 2;

        if (activeTier >= 2)
            _weightBarHost.AddToClassList($"il-native-charinfo-weight-tier-{activeTier}");
    }

    static void Set(Label label, int value)
    {
        if (label != null)
            label.text = value.ToString();
    }
}