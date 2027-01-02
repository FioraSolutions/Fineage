public sealed class PrivateStoreBuyAction : L2Action
{
    public override void UseAction()
    {
        if (PlayerStatePacketServices.PlayerState != null &&
            PlayerStatePacketServices.PlayerState.State == PlayerState.DEAD)
            return;

        NetPrivateStoreUi.OpenManageBuyStore();
    }
}