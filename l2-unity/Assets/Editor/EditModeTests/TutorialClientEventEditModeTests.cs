using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2360: tutorial client events must leave on the real gameplay send paths (move TX, orbit drag, POV init),
/// not via polling or direct <see cref="QuestTutorialClientEvents.TryFireByTrigger"/> in tests.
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
    public void Move_to_command_while_armed_1_sends_single_0x03FF_eventId_1()
    {
        QuestTutorialClientEvents.SetEnabled(InterludeTutorialClientEventCatalog.PlayerMovedId, true);

        var zoneTransport = new FineageZoneTransport();
        Assert.Throws<InvalidOperationException>(() =>
            zoneTransport.TrySendGameCommand(new MoveToCommand(Vector3.zero, Vector3.forward)));

        Assert.AreEqual(1, CountClientEventCommands());
        Assert.NotNull(FindClientEventCommand(1));
    }

    [Test]
    public void Move_to_command_without_armed_1_sends_zero_RequestTutorialClientEvent()
    {
        var zoneTransport = new FineageZoneTransport();
        Assert.Throws<InvalidOperationException>(() =>
            zoneTransport.TrySendGameCommand(new MoveToCommand(Vector3.zero, Vector3.forward)));

        Assert.AreEqual(0, CountClientEventCommands());
    }

    [Test]
    public void Orbit_drag_while_armed_2_sends_single_0x03FF_eventId_2()
    {
        QuestTutorialClientEvents.SetEnabled(InterludeTutorialClientEventCatalog.CameraRotatedId, true);

        var camGo = new GameObject("TutorialOrbitCam");
        var cam = camGo.AddComponent<CameraController>();
        var targetGo = new GameObject("TutorialOrbitTarget");
        cam.SetTarget(targetGo);

        try
        {
            cam.ApplyOrbitDrag(new Vector2(1f, 0f));
            cam.ApplyOrbitDrag(new Vector2(1f, 0f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(targetGo);
        }

        Assert.AreEqual(1, CountClientEventCommands());
        Assert.NotNull(FindClientEventCommand(2));
    }

    [Test]
    public void Orbit_drag_without_armed_2_sends_zero_RequestTutorialClientEvent()
    {
        var camGo = new GameObject("TutorialOrbitCamUnarmed");
        var cam = camGo.AddComponent<CameraController>();
        var targetGo = new GameObject("TutorialOrbitTargetUnarmed");
        cam.SetTarget(targetGo);

        try
        {
            cam.ApplyOrbitDrag(new Vector2(0.5f, 0f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(targetGo);
        }

        Assert.AreEqual(0, CountClientEventCommands());
    }

    [Test]
    public void Pov_initialize_while_armed_8_sends_single_0x03FF_eventId_8()
    {
        QuestTutorialClientEvents.SetEnabled(InterludeTutorialClientEventCatalog.PovInitializedId, true);

        var camGo = new GameObject("TutorialPovCam");
        var cam = camGo.AddComponent<CameraController>();
        var targetGo = new GameObject("TutorialPovTarget");
        targetGo.transform.rotation = Quaternion.Euler(0f, 42f, 0f);
        cam.SetTarget(targetGo);

        try
        {
            cam.InitializePovToCharacterFacing();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(targetGo);
        }

        Assert.AreEqual(1, CountClientEventCommands());
        RequestTutorialClientEventCommand sent = FindClientEventCommand(8);
        Assert.NotNull(sent);
        byte[] body = NetCodec.EncodeRequestTutorialNumber(new RequestTutorialNumberNetMsg { Number = sent.EventId });
        Assert.AreEqual(8, NetCodec.DecodeRequestTutorialNumber(body).Number);
        Assert.IsFalse(QuestTutorialClientEvents.IsEnabled(8));
    }

    [Test]
    public void Pov_initialize_without_armed_8_sends_zero_RequestTutorialClientEvent()
    {
        var camGo = new GameObject("TutorialPovCamUnarmed");
        var cam = camGo.AddComponent<CameraController>();
        var targetGo = new GameObject("TutorialPovTargetUnarmed");
        cam.SetTarget(targetGo);

        try
        {
            cam.InitializePovToCharacterFacing();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(targetGo);
        }

        Assert.AreEqual(0, CountClientEventCommands());
    }

    int CountClientEventCommands()
    {
        int count = 0;
        for (int i = 0; i < _transport.Commands.Count; i++)
        {
            if (_transport.Commands[i] is RequestTutorialClientEventCommand)
                count++;
        }
        return count;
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