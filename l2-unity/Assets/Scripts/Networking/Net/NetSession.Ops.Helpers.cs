using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;
using System.Collections.Concurrent;

public sealed partial class NetSession : MonoBehaviour
{
    uint NextSeq() => _seq++;

    void Post(Action action, ushort opcode = 0, object coalesceBody = null, ZoneApplyPacket mergeAnchor = null) =>
        _mainThread.Post(action, opcode, coalesceBody, mergeAnchor);

    void PostCritical(Action action, ushort opcode = 0) => _mainThread.PostCritical(action, opcode);

    static async System.Threading.Tasks.Task WaitUntil(Func<bool> pred, float seconds)
    {
        float start = Time.realtimeSinceStartup;
        while (!pred())
        {
            if (Time.realtimeSinceStartup - start > seconds)
                throw new TimeoutException("net wait");
            await System.Threading.Tasks.Task.Delay(20);
        }
    }

    /// <summary>
    /// Tears down active lobby/zone sockets and session state without destroying the DDOL host owned by
    /// <see cref="AppLifetimeScope"/>, so the player can log back in after an in-game restart or disconnect.
    /// </summary>
    public void DisconnectSession(string reason = "disconnect")
    {
        ConnectionHealth.OnLocalTeardown();
        BumpZoneEpoch(reason);
        MagicSkillPresentation.EndSession();
        SkillActivationGate.Reset();
        EntityActionPendingDeath.Clear();
        _lobbyFlow?.ResetForDisconnect();
        NetTransport previousZone = _zone;
        _zone = null;
        previousZone?.Dispose();
        _helloZone = false;
        _zoneConnecting = false;
        CharacterId = 0;
        SessionObjectId = 0;
        QuestTutorialClientEvents.SetEnabled(0, true);
        _zoneClipAudio?.EndZoneSession();
        // Local teardown (restart / logout / quit to login) ends the zone session too: the static
        // System Menu Restart / Exit flow must not carry a pending restart into the next login.
        SystemMenuExitConfirm.Flow.OnSessionLost();
        // Cooldown sweep timelines are static: they must not carry over to the next login / character.
        SkillCooldownState.Clear();
    }

    void OnDestroy()
    {
        if (_hostSessionTeardownCompleted)
            return;
        _hostSessionTeardownCompleted = true;

        bool hasClipAudio = _zoneClipAudio != null;
        DisconnectSession("session-destroy");
        if (Instance == this)
            Instance = null;

        if (!hasClipAudio)
        {
            throw new InvalidOperationException(
                "[NetSession] Zone clip audio was not bound — create the host via CreateForCompositionRoot(IZoneSessionClipAudio) " +
                "or call BindZoneClipAudio immediately after AddComponent<NetSession>.");
        }

        Application.quitting -= SynchronizeDestroyOnApplicationQuitting;
    }

    public void BindDomainSink(IWorldDomainSink sink) => _sink = sink;

}
