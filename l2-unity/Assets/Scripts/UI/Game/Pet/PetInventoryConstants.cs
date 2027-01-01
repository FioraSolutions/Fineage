/// <summary>
/// Retail PetWnd <c>PetInvenWnd</c> ItemWindow: 6 columns × 2 rows visible.
/// aCis Interlude C6 <c>MaximumSlotsForPet</c> / <c>INVENTORY_MAXIMUM_PET</c> defaults to 12
/// (players.properties).
/// </summary>
public static class PetInventoryConstants
{
    public const int VisibleSlotCount = 12;

    /// <summary>Unlock pending pet item commands when no <see cref="Fineage.Net.Contract.PetInventoryNetMsg"/> arrives.</summary>
    public const float PendingCommandTimeoutSeconds = 8f;
}