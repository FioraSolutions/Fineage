using UnityEngine;

/// <summary>Jump / sit held while on wyvern: ascend and descend via MoveTo packets (ValidatePosition Z).</summary>
public sealed class WyvernFlightVerticalControl : MonoBehaviour
{
    [SerializeField] float _stepMeters = 2.5f;
    [SerializeField] float _sendIntervalSeconds = 0.12f;

    float _nextSendTime;

    void Update()
    {
        if (!PlayerWyvernFlightMovement.IsLocalWyvernFlightActive())
            return;

        if (ConnectionHealth.BlocksActions || MagicSkillPresentation.IsLocalCastLocked)
            return;

        if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
            return;

        InputManager input = ControllerPacketServices.Input;
        PlayerController player = ControllerPacketServices.Player;
        if (input == null || player == null)
            return;

        float vertical = 0f;
        if (input.JumpHeld)
            vertical += 1f;
        if (input.SitHeld)
            vertical -= 1f;
        if (Mathf.Abs(vertical) < 0.01f)
            return;

        if (Time.time < _nextSendTime)
            return;

        Vector3 from = player.transform.position;
        Vector3 to = from + Vector3.up * (vertical * _stepMeters);
        IZoneTransport game = ZoneCommands.Transport;
        if (game == null)
            return;

        _nextSendTime = Time.time + _sendIntervalSeconds;
        ZoneCommands.Send(new MoveToCommand(from, to));
    }
}