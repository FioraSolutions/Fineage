using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2260: StatusUpdate ATK_SPD / CAST_SPD refresh stats and entity speed hooks without respawn.</summary>
public sealed class StatusUpdateSpeedAttributes2260EditModeTests
{
    sealed class SpeedProbeEntity : NetworkEntity
    {
        public int PAtkApplyCount;
        public int MAtkApplyCount;

        public override float UpdatePAtkSpeed(int pAtkSpd)
        {
            PAtkApplyCount++;
            return base.UpdatePAtkSpeed(pAtkSpd);
        }

        public override float UpdateMAtkSpeed(int mAtkSpd)
        {
            MAtkApplyCount++;
            return base.UpdateMAtkSpeed(mAtkSpd);
        }
    }

    GameObject _go;
    SpeedProbeEntity _entity;

    [SetUp]
    public void SetUp()
    {
        _go = new GameObject("speed_probe");
        _entity = _go.AddComponent<SpeedProbeEntity>();
        _entity.Identity = new EntityIdentity { Id = 22601 };
        _entity.Stats = new Stats();
    }

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    [Test]
    public void AtkSpd_updates_stats_and_calls_UpdatePAtkSpeed()
    {
        Assert.IsTrue(StatusUpdateSpeedAttributes.TryApply(
            _entity,
            (int)StatusUpdate.AttributeType.ATK_SPD,
            500));

        Assert.AreEqual(500, _entity.Stats.PAtkSpd);
        Assert.AreEqual(500, _entity.Stats.PAtkRealSpeed);
        Assert.AreEqual(1, _entity.PAtkApplyCount);
    }

    [Test]
    public void CastSpd_updates_stats_and_calls_UpdateMAtkSpeed()
    {
        Assert.IsTrue(StatusUpdateSpeedAttributes.TryApply(
            _entity,
            (int)StatusUpdate.AttributeType.CAST_SPD,
            333));

        Assert.AreEqual(333, _entity.Stats.MAtkSpd);
        Assert.AreEqual(1, _entity.MAtkApplyCount);
    }

    [Test]
    public void Npc_uses_UpdateNpcPAtkSpd_path()
    {
        Object.DestroyImmediate(_go);
        _go = new GameObject("npc_speed");
        var npc = _go.AddComponent<NpcEntity>();
        npc.Identity = new EntityIdentity { Id = 22602 };
        npc.Stats = new Stats();

        var nac = _go.AddComponent<NetworkAnimationController>();
        FieldInfo field = typeof(Entity).GetField(
            "_networkAnimationReceive",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        field.SetValue(npc, nac);

        Assert.IsTrue(StatusUpdateSpeedAttributes.TryApply(
            npc,
            (int)StatusUpdate.AttributeType.ATK_SPD,
            333));

        Assert.AreEqual(333, npc.Stats.PAtkSpd);
        Assert.AreEqual(333, npc.Stats.PAtkRealSpeed);
    }

    [Test]
    public void Non_speed_attribute_is_ignored()
    {
        Assert.IsFalse(StatusUpdateSpeedAttributes.TryApply(
            _entity,
            (int)StatusUpdate.AttributeType.P_ATK,
            99));
        Assert.AreEqual(0, _entity.PAtkApplyCount);
    }
}