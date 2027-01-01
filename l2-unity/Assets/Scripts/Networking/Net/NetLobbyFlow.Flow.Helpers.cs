using System;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetLobbyFlow
{
    void HandleLobby(PacketEnvelope envelope)
    {
        switch (envelope.Opcode)
        {
            case NetOpcode.HelloAck:
                break;
            case NetOpcode.AuthResult:
            {
                var result = NetCodec.DecodeAuthResult(NetRxPayloadAccess.GetPayloadSpan(envelope));
                _authResult?.Invoke(result);
                if (result.Ok)
                {
                    _serverRequiredRetried = false;
                    _ = BeginServerListAfterAuthAsync();
                    break;
                }

                _awaitingLoginUi = false;
                string authLine = string.IsNullOrWhiteSpace(result.Message)
                    ? (string.IsNullOrWhiteSpace(result.Code) ? "Login failed." : result.Code)
                    : result.Message;
                ShowLoginFailure(authLine);
                DisposeLobby();
                break;
            }
            case NetOpcode.CharacterRoster:
            {
                var roster = NetCodec.DecodeCharacterRoster(NetRxPayloadAccess.GetPayloadSpan(envelope));
                ApplyCharacterRoster(roster);
                break;
            }
            case NetOpcode.CreateResult:
            {
                var created = NetCodec.DecodeCreateResult(NetRxPayloadAccess.GetPayloadSpan(envelope));
                if (!created.Ok)
                {
                    Debug.LogWarning($"[Net] create failed {created.Code}: {created.Message}");
                    if (LoginPacketServices.CharCreate != null)
                        LoginPacketServices.CharCreate.SetlabelError(
                            LobbyCharacterText.ErrorMessage(created.Code, created.Message));
                    break;
                }

                CharacterSummaryNet summary = created.Character;
                int newId = summary != null ? summary.CharacterId : 0;
                Debug.Log("[Net] character created id=" + newId);
                if (LoginPacketServices.CharCreate != null)
                    LoginPacketServices.CharCreate.HideWindow();
                _ = RequestRoster();
                break;
            }
            case NetOpcode.DeleteResult:
            {
                var deleted = NetCodec.DecodeDeleteResult(NetRxPayloadAccess.GetPayloadSpan(envelope));
                if (!deleted.Ok)
                {
                    Debug.LogWarning($"[Net] delete/restore failed {deleted.Code}: {deleted.Message}");
                    if (LoginPacketServices.CharSelect != null)
                        LoginPacketServices.CharSelect.ShowLobbyStatus(
                            LobbyCharacterText.ErrorMessage(deleted.Code, deleted.Message));
                }
                _deleteResultReceived?.Invoke(deleted);
                break;
            }
            case NetOpcode.ServerList:
            {
                var list = NetCodec.DecodeServerList(NetRxPayloadAccess.GetPayloadSpan(envelope));
                HandleServerList(list);
                break;
            }
            case NetOpcode.SelectServerResult:
            {
                var selectResult = NetCodec.DecodeSelectServerResult(NetRxPayloadAccess.GetPayloadSpan(envelope));
                HandleSelectServerResult(selectResult);
                break;
            }
            case NetOpcode.Handoff:
            {
                var handoff = NetCodec.DecodeHandoff(NetRxPayloadAccess.GetPayloadSpan(envelope));
                if (_handoffConnectInFlight())
                    break;
                _handoff = handoff;
                _handoffReceived?.Invoke(handoff);
                _ = EnterZoneWithHandoff(handoff);
                break;
            }
            case NetOpcode.Reject:
            {
                var reject = NetCodec.DecodeReject(NetRxPayloadAccess.GetPayloadSpan(envelope));
                Debug.LogWarning($"[Net] lobby reject {reject.Code}: {reject.Message}");
                if (CharSelectEnterWorld.IsEntering)
                {
                    CharSelectEnterWorld.Failed(LobbyCharacterText.ErrorMessage(reject.Code, reject.Message));
                    break;
                }

                if (string.Equals(reject.Code, "server_required", StringComparison.OrdinalIgnoreCase))
                {
                    if (HandleServerRequiredReject())
                        break;
                    ShowServerSelectError("Server selection is required.");
                    break;
                }

                if (_awaitingLoginUi)
                {
                    _awaitingLoginUi = false;
                    string line = NetRejectLines.Resolve(reject.Code, reject.Message);
                    if (string.IsNullOrEmpty(line))
                        line = string.IsNullOrWhiteSpace(reject.Message) ? "Login failed." : reject.Message;
                    ShowLoginFailure(line);
                    DisposeLobby();
                    break;
                }

                if (_serverSelectUiVisible)
                {
                    ShowServerSelectError(LobbyCharacterText.ErrorMessage(reject.Code, reject.Message));
                    break;
                }

                if (LoginPacketServices.CharSelect != null)
                {
                    LoginPacketServices.CharSelect.ShowLobbyStatus(
                        LobbyCharacterText.ErrorMessage(reject.Code, reject.Message));
                }

                break;
            }
        }
    }

    async Task SendHelloAsync(NetTransport transport, string clientName)
    {
        await transport.SendAsync(
            NetOpcode.Hello,
            NetCodec.EncodeHello(new HelloMsg
            {
                ClientName = clientName,
                FeatureFlags = ProtocolCapabilities.FeatureSession
                    | ProtocolCapabilities.FeatureLobby
                    | ProtocolCapabilities.FeatureWorldPresence
                    | ProtocolCapabilities.FeatureServerSelect
            }),
            _nextSeq());
    }
}
