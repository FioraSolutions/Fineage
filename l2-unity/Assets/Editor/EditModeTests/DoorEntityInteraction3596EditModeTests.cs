using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3596: live doors must not use peaceful NPC talk on click.</summary>
public sealed class DoorEntityInteraction3596EditModeTests
{
    const int ObjectId = 3596400;
    const int NpcTemplateId = 31314;

    GameObject _go;

    [SetUp]
    public void SetUp() => NetDoorSession.Reset();

    [TearDown]
    public void TearDown()
    {
        NetDoorSession.Reset();
        if (_go != null)
            UnityEngine.Object.DestroyImmediate(_go);
    }

    [Test]
    public void Peaceful_network_npc_talk_disabled_after_door_registration()
    {
        _go = new GameObject("folk-door");
        var monster = _go.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity
        {
            Id = ObjectId,
            NpcId = NpcTemplateId,
            EntityType = EntityType.NPC
        };

        NetNpcSession.RememberNpc(ObjectId, "hall_gate", attackable: false, rhand: 0, lhand: 0);
        Assert.IsTrue(
            EntityInteraction.ShouldTalkOnClick(monster, forceAttack: false),
            "setup: peaceful MonsterEntity should talk before door registration");

        NetDoorSession.NoteStatus(new DoorStatusNetMsg
        {
            ObjectId = ObjectId,
            DoorId = 17220001,
            HallId = 28,
            Open = false
        });

        Assert.IsFalse(
            EntityInteraction.ShouldTalkOnClick(monster, forceAttack: false),
            "live door entity must not send NpcTalk on click");
    }
}