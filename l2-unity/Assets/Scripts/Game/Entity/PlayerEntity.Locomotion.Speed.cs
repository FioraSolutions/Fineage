using UnityEngine;

public partial class PlayerEntity
{
    protected override float ResolveLivePlanarSpeedMeters()
    {
        PlayerController mover = LocalPlayer;
        if (mover != null)
            return mover.GetLiveMoveSpeed();
        return base.ResolveLivePlanarSpeedMeters();
    }
}