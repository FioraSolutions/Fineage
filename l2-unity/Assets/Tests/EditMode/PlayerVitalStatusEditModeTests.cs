using System.Collections.Generic;
using NUnit.Framework;

/// <summary>#2201: armor/set StatusUpdate and HUD readouts track authoritative Max HP/MP/CP.</summary>
public sealed class PlayerVitalStatusEditModeTests
{
    PlayerStats _stats;
    PlayerStatus _status;

    [SetUp]
    public void SetUp()
    {
        _stats = new PlayerStats();
        _status = new PlayerStatus();
    }

    [Test]
    public void Equip_status_update_raises_max_without_changing_current()
    {
        _stats.MaxHp = 1007;
        _stats.MaxMp = 400;
        _stats.MaxCp = 200;
        _status.SetHp(1007);
        _status.SetMp(250);
        _status.Cp = 180;

        var attrs = new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute((int)StatusUpdate.AttributeType.MAX_HP, 1276),
            new StatusUpdate.Attribute((int)StatusUpdate.AttributeType.MAX_MP, 520),
            new StatusUpdate.Attribute((int)StatusUpdate.AttributeType.MAX_CP, 260),
        };

        Assert.IsTrue(PlayerVitalStatusApply.ApplyAll(_status, _stats, attrs));

        Assert.AreEqual(1276, _stats.MaxHp);
        Assert.AreEqual(520, _stats.MaxMp);
        Assert.AreEqual(260, _stats.MaxCp);
        Assert.AreEqual(1007, (int)_status.GetHp());
        Assert.AreEqual(250, (int)_status.GetMp());
        Assert.AreEqual(180, _status.Cp);

        PlayerResourceCaps.HudVitalReadout hp = PlayerResourceCaps.ReadHp(_stats, _status);
        Assert.AreEqual(1007, hp.Current);
        Assert.AreEqual(1276, hp.Max);
    }

    [Test]
    public void Unequip_status_update_clamps_current_when_max_drops()
    {
        _stats.MaxHp = 1276;
        _stats.MaxMp = 520;
        _stats.MaxCp = 260;
        _status.SetHp(1200);
        _status.SetMp(500);
        _status.Cp = 255;

        var attrs = new List<StatusUpdate.Attribute>
        {
            new StatusUpdate.Attribute((int)StatusUpdate.AttributeType.MAX_HP, 1007),
            new StatusUpdate.Attribute((int)StatusUpdate.AttributeType.MAX_MP, 400),
            new StatusUpdate.Attribute((int)StatusUpdate.AttributeType.MAX_CP, 200),
        };

        PlayerVitalStatusApply.ApplyAll(_status, _stats, attrs);

        Assert.AreEqual(1007, _stats.MaxHp);
        Assert.AreEqual(400, _stats.MaxMp);
        Assert.AreEqual(200, _stats.MaxCp);
        Assert.AreEqual(1007, (int)_status.GetHp());
        Assert.AreEqual(400, (int)_status.GetMp());
        Assert.AreEqual(200, _status.Cp);

        PlayerResourceCaps.HudVitalReadout mp = PlayerResourceCaps.ReadMp(_stats, _status);
        Assert.AreEqual(400, mp.Current);
        Assert.AreEqual(400, mp.Max);
    }

    [Test]
    public void Reconcile_does_not_raise_authoritative_max_to_stale_current()
    {
        _stats.MaxHp = 1007;
        _status.SetHp(1200);

        PlayerResourceCaps.ReconcilePlayerVitals(_stats, _status);

        Assert.AreEqual(1007, _stats.MaxHp);
        Assert.AreEqual(1007, (int)_status.GetHp());
    }
}