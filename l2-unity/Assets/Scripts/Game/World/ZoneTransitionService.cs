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
    ZoneNameBannerOverlay _banner;
    InterludeZoneNameTable _table;

    public void Use(ILocalPlayerSlot players, ZoneNameBannerOverlay banner)
    {
        if (players == null)
        {
            throw new InvalidOperationException(
                "[ZoneTransitionService] ILocalPlayerSlot missing — World.EnsureZoneTransition did not pass the slot, so zone changes were not tracked.");
        }

        if (banner == null)
        {
            throw new InvalidOperationException(
                "[ZoneTransitionService] ZoneNameBannerOverlay missing — World.EnsureZoneTransition did not pass the banner, so the zone name was not shown.");
        }

        _players = players;
        _banner = banner;
        _table = InterludeZoneNameTable.Shared;
        _tracker.Reset();
        _lastMissingCell = null;
        _nextSample = 0f;
    }

    void Awake() => ZoneTransitionPacketServices.Bind(service: this);

    void OnDestroy()
    {
        if (ZoneTransitionPacketServices.Service == this)
            ZoneTransitionPacketServices.Bind(service: null);
    }

    void Update()
    {
        if (Time.unscaledTime < _nextSample)
            return;
        _nextSample = Time.unscaledTime + MinResampleSeconds;

        if (_players == null || _banner == null || _table == null || !_players.TryGetPosition(out Vector3 position))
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
        if (_tracker.Enter(row.Id))
            _banner.Show(row.Name);
    }
}
