using System;

using UnityEngine;

public partial class PlayerController
{
    void EnsureYawDrive()
    {
        if (_yawDrive != null || _pawnYaw == null)
            return;
        _yawDrive = _pawnYaw.EnsureDrive(transform);
    }

    void StepLocalPawnYaw(Vector3 worldLookPoint, float deltaTime)
    {
        if (_pawnYaw == null)
            return;
        if (DomainPacketServices.LocalPlayer?.Identity != null
            && CombatPacketServices.Facing != null
            && CombatPacketServices.Facing.HasFollow(DomainPacketServices.LocalPlayer.Identity.Id))
            return;

        EnsureYawDrive();
        _pawnYaw.RequestLook(_yawDrive, transform, worldLookPoint, L2PawnYaw.RotationRateYaw);
        if (_yawDrive != null && _yawDrive.TryConsumeStep(deltaTime, out Quaternion rot))
            transform.rotation = rot;
    }

    private float GetFinalAngle(Vector3 targetPosition, Vector3 currentPosition)
    {
        Vector3 relativeDirection = targetPosition - currentPosition;
        float angleInRadians = Mathf.Atan2(relativeDirection.x, relativeDirection.z);
        float angleInDegrees = Mathf.Rad2Deg * angleInRadians;
        angleInDegrees = (angleInDegrees + 360) % 360; // Нормализация угла
        return angleInDegrees;
    }

    private Quaternion GetNewRotate(float finalAngle)
    {
        return Quaternion.Euler(Vector3.up * finalAngle);
    }

}
