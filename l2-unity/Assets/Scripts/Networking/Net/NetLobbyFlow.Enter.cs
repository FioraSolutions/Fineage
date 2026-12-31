using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetLobbyFlow
{
    public async Task EnterZoneWithHandoff(HandoffMsg handoff)
    {
        int attempt = AppFlow.CurrentWorldEntryAttemptId;
        _handoff = handoff;
        _setCharacterId(handoff != null ? handoff.CharacterId : 0);
        _resetSessionObjectId();
        try
        {
            // Keep the login socket until the world spawn lands so a zone refusal
            // or restart can re-enable Start and let the player retry.
            await _connectZoneForHandoff(handoff);
        }
        catch (Exception ex)
        {
            Debug.LogError("[Net] EnterZone failed: " + ex.Message);
            string line = string.IsNullOrWhiteSpace(ex.Message)
                ? "Could not enter the world. Try again."
                : ex.Message;
            _post(() =>
            {
                if (!AppFlow.IsWorldEntryAttemptCurrent(attempt))
                    return;

                bool toLogin = _consumeReturnToLoginOnHandoffFailure?.Invoke() ?? false;
                CharSelectEnterWorld.Failed(line);
                if (toLogin)
                {
                    IGameManager manager = NetGameHost.TryGet() ?? GamePacketServices.Manager;
                    manager?.OnRelogin();
                }
            });
        }
    }

    static async Task WaitUntil(Func<bool> pred, float seconds)
    {
        // Wall clock: Time.realtimeSinceStartup stalls when EditMode blocks the main thread on Task.GetAwaiter().GetResult().
        var wait = System.Diagnostics.Stopwatch.StartNew();
        while (!pred())
        {
            if (wait.Elapsed.TotalSeconds > seconds)
                throw new TimeoutException("net wait");
            await Task.Delay(20).ConfigureAwait(false);
        }
    }

}
