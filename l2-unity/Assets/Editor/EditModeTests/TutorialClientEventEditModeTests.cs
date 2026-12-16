using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2360: armed Interlude tutorial client events must send RequestTutorialClientEvent (0x03FF)
/// with the matching event id when the retail detector fires.
/// </summary>
public sealed class TutorialClientEventEditModeTests
{
    sealed class RecordingZoneTransport : IZoneTransport
    {
        public readonly List<INetworkCommand> Commands = new();

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => 0;
        public PlayerInfoInterlude PlayerInfo { get; set; }

#pragma warning disable 0067
        public event System.Action OnDisconnected;
#pragma warning restore 0067

        public void BeginSession(string account, string password) { }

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

    RecordingZoneTransport _transport;
    IZoneTransport _previousTransport;

    [SetUp]
    public void SetUp()
    {
        _previousTransport = ZoneCommands.Transport;
        _transport = new RecordingZoneTransport();
        ZoneCommands.Bind(_transport);
        QuestTutorialClientEvents.SetEnabled(0, true);
    }

    [TearDown]
    public void TearDown()
    {
        ZoneCommands.Unbind();
        if (_previousTransport != null)
            ZoneCommands.Bind(_previousTransport);
        else
            ZoneCommands.Clear();
        QuestTutorialClientEvents.SetEnabled(0, true);
    }

    [Test]
    public void Armed_event_8_sends_0x03FF_with_eventId_8_on_pov_initialized()
    {
        QuestTutorialClientEvents.SetEnabled(InterludeTutorialClientEventCatalog.PovInitializedId, true);

        QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.PovInitialized);

        RequestTutorialClientEventCommand sent = FindClientEventCommand(8);
        Assert.NotNull(sent, "expected RequestTutorialClientEventCommand on the zone path");

        byte[] body = NetCodec.EncodeRequestTutorialNumber(new RequestTutorialNumberNetMsg { Number = sent.EventId });
        Assert.AreEqual(8, NetCodec.DecodeRequestTutorialNumber(body).Number);
        Assert.IsFalse(QuestTutorialClientEvents.IsEnabled(8), "detector is one-shot after fire");
    }

    [Test]
    public void Pov_initialized_without_armed_event_8_does_not_send_RequestTutorialClientEvent()
    {
        QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.PovInitialized);
        Assert.IsNull(FindClientEventCommand(8));
    }

    [Test]
    public void Armed_event_1_and_2_use_the_same_fire_path_as_event_8()
    {
        QuestTutorialClientEvents.SetEnabled(InterludeTutorialClientEventCatalog.PlayerMovedId, true);
        QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.PlayerMoved);
        Assert.NotNull(FindClientEventCommand(1));

        QuestTutorialClientEvents.SetEnabled(InterludeTutorialClientEventCatalog.CameraRotatedId, true);
        QuestTutorialClientEvents.TryFireByTrigger(InterludeTutorialClientEventTrigger.CameraRotated);
        Assert.NotNull(FindClientEventCommand(2));
    }

    RequestTutorialClientEventCommand FindClientEventCommand(int eventId)
    {
        for (int i = 0; i < _transport.Commands.Count; i++)
        {
            var cmd = _transport.Commands[i] as RequestTutorialClientEventCommand;
            if (cmd != null && cmd.EventId == eventId)
                return cmd;
        }
        return null;
    }
}