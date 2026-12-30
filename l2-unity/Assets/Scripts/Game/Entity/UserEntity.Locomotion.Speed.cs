using UnityEngine;

public partial class UserEntity
{
    protected override float ResolveLivePlanarSpeedMeters()
    {
        if (Identity != null)
        {
            MovementData movement = ControllerPacketServices.Moves.GetMove(Identity.Id);
            if (movement != null && movement.IsMove())
                return movement.GetSpeed();
        }

        return base.ResolveLivePlanarSpeedMeters();
    }
}