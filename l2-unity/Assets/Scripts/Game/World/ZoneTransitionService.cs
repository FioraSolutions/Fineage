using System;
using UnityEngine;

/// <summary>
/// Samples the local hero position, resolves the Interlude zone (<c>zonename-e.dat</c>) and shows the
/// zone title once per zone change (login, walking into a new zone, teleport). Peace/combat zone system
/// messages remain server-driven (SystemMessage 116 / 283).
/// </summary>
public sealed class ZoneTransitionService : MonoBehaviour
{
    const float MinResampleSeconds = 0.25f;

    readonly ZoneTitleTransitionTracker _tracker = new ZoneTitleTransitionTracker();
    string _lastMissingCell;
    float _nextSample;
    ILocalPlayerSlot _players;
    IZoneTitleBanner _banner;
    InterludeZoneNameTable _table;

    public ZoneTitleTransitionTracker TrackerForTest => _tracker;

    public void Use(ILocalPlayerSlot players, IZoneTitleBanner banner = null)
    {
        if (players == null)
        {
            throw new InvalidOperationException(
                "[ZoneTransitionService] ILocalPlayerSlot missing — World.EnsureZoneTransition did not pass the slot, so zone changes were not tracked.");
        }

        _players = players;
        if (banner != null)
            _banner = banner;
        else if (_banner == null)
            _banner = ZoneTransitionPacketServices.Banner;
        _table = InterludeZoneNameTable.Shared;
        _tracker.Reset();
        _lastMissingCell = null;
        _nextSample = 0f;
    }

    void Awake()
    {
        ZoneTransitionPacketServices.Bind(service: this);
        FineageLocalization.LanguageChanged += OnLocaleChangedForZoneTitle;
    }

    void OnDestroy()
    {
        FineageLocalization.LanguageChanged -= OnLocaleChangedForZoneTitle;
        if (ZoneTransitionPacketServices.Service == this)
            ZoneTransitionPacketServices.Bind(service: null);
    }

    void OnLocaleChangedForZoneTitle()
    {
        InterludeZoneNameTable.ReloadForLocaleChange();
        _table = InterludeZoneNameTable.Shared;
    }

    void Update()
    {
        if (Time.unscaledTime < _nextSample)
            return;
        _nextSample = Time.unscaledTime + MinResampleSeconds;
        if (_players == null || !_players.TryGetPosition(out Vector3 position))
            return;
        SampleAtUnityPosition(position, Time.unscaledDeltaTime);
    }

    /// <summary>EditMode/PlayMode: evaluate one sample at the given Unity feet position.</summary>
    public void SampleAtUnityPositionForTest(Vector3 unityPosition, float unscaledDeltaTime = MinResampleSeconds)
    {
        _nextSample = 0f;
        SampleAtUnityPosition(unityPosition, unscaledDeltaTime);
    }

    void SampleAtUnityPosition(Vector3 position, float unscaledDeltaTime)
    {
        IZoneTitleBanner banner = ResolveBanner();
        if (_table == null)
            _table = InterludeZoneNameTable.Shared;
        if (_table == null)
            return;

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(position);
        if (!_table.TryResolveL2(l2.x, l2.y, l2.z, out InterludeZoneNameTable.Row row))
        {
            InterludeZoneNameTable.CellFromL2(l2.x, l2.y, out int gx, out int gy);
            string cell = gx + "_" + gy;
            if (cell != _lastMissingCell)
            {
                _lastMissingCell = cell;
                Debug.LogError(
                    "[ZoneTitle] no zonename-e row for tile " + cell + " z=" + (int)l2.z + " L2=(" + (int)l2.x + "," + (int)l2.y +
                    ") path=StreamingAssets/" + InterludeZoneNameTable.RelativePath);
            }

            return;
        }

        _lastMissingCell = null;
        bool showRegion = AppliedGameOptions.ShowRegion();
        _tracker.OnSample(row.Id, showRegion, out bool tryPresent);
        if (!tryPresent || banner == null)
            return;

        banner.QueuePresentation(row.Name);
        banner.Pump(0f);
        if (banner.ConsumePresentationCommitted())
            _tracker.MarkPresented(row.Id);
    }

    IZoneTitleBanner ResolveBanner() =>
        _banner != null ? _banner : ZoneTransitionPacketServices.Banner;
}