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

    void OnDestroy()
    {
        if (_hostSessionTeardownCompleted)
            return;
        _hostSessionTeardownCompleted = true;

        BumpZoneEpoch("session-destroy");
        // The one end of a session (restart / disconnect / quit all destroy this component): drop the static cast state.
        MagicSkillPresentation.EndSession();
        _lobbyFlow?.Dispose();
        _zone?.Dispose();
        if (Instance == this)
            Instance = null;

        if (_zoneClipAudio == null)
        {
            throw new InvalidOperationException(
                "[NetSession] Zone clip audio was not bound — create the host via CreateForCompositionRoot(IZoneSessionClipAudio) " +
                "or call BindZoneClipAudio immediately after AddComponent<NetSession>.");
        }

        Application.quitting -= SynchronizeDestroyOnApplicationQuitting;
        _zoneClipAudio.EndZoneSession();
    }

    public void BindDomainSink(IWorldDomainSink sink) => _sink = sink;

}
