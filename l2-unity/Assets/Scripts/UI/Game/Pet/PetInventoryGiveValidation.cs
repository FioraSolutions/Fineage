/// <summary>Retail count step for give/take (never send 0 or more than the stack holds).</summary>
public static class PetInventoryGiveValidation
{
    public static bool TryValidateTransferCount(int requested, int stackCount, out int accepted)
    {
        accepted = 0;
        if (requested <= 0 || stackCount <= 0)
            return false;
        if (requested > stackCount)
            return false;
        accepted = requested;
        return true;
    }
}