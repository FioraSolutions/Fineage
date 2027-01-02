using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3596: targeted door click dispatches CastleCommand for castle gates.</summary>
public sealed class DoorPlayerOperate3596EditModeTests
{
    const int ObjectId = 3596102;
    const int DoorId = 20160001;
    const int CastleId = 4;

    IZoneTransport _previousTransport;
    RecordingZoneTransport _transport;

    [SetUp]
    public void SetUp()
    {
        NetDoorSession.Reset();
        _previousTransport = ZoneCommands.Transport;
        _transport = new RecordingZoneTransport();
        ZoneCommands.Bind(_transport);
    }

    [TearDown]
    public void TearDown()
    {
        NetDoorSession.Reset();
        ZoneCommands.Unbind();
        if (_previousTransport != null)
            ZoneCommands.Bind(_previousTransport);
    }

    [Test]
    public void RequestToggle_sends_castle_command_request()
    {
        NetDoorSession.NoteStatus(new DoorStatusNetMsg
        {
            ObjectId = ObjectId,
            DoorId = DoorId,
            CastleId = CastleId,
            Open = false
        });

        DoorPlayerOperate.RequestToggle(ObjectId);

        Assert.AreEqual(1, _transport.Commands.Count);
        var cmd = _transport.Commands[0] as CastleCommandRequestCommand;
        Assert.NotNull(cmd);
        Assert.AreEqual(CastleCommandKind.OperateDoor, cmd.Body.Kind);
        Assert.AreEqual(DoorId, cmd.Body.IntArg1);
        Assert.AreEqual(1, cmd.Body.IntArg2);
    }

    [Test]
    public void EntityInteraction_does_not_talk_on_live_door_click()
    {
        var doorGo = new GameObject("door");
        var monster = doorGo.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = ObjectId };
        NetDoorSession.RememberDoorSpawn(ObjectId);
        Assert.IsFalse(EntityInteraction.ShouldTalkOnClick(monster, forceAttack: false));
        Object.DestroyImmediate(doorGo);
    }

    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new List<INetworkCommand>();

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => ObjectId;
        public bool IsZoneLobbyActive => false;
        public PlayerInfoInterlude PlayerInfo { get; set; }

#pragma warning disable 0067
        public event Action OnDisconnected;
#pragma warning restore 0067

        public void BeginSession(string account, string password) { }
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void Disconnect() { }
        public void NotifyDisconnected() { }
        public void ReleaseSessionHost() { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }

        public bool TrySendGameCommand(INetworkCommand command)
        {
            if (command == null)
                return false;
            Commands.Add(command);
            return true;
        }
    }
}