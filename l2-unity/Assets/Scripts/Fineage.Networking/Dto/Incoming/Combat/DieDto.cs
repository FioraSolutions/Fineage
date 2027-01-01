using Fineage.Net.Contract;

public class DieDto : IWireDto
{
    private int _objectId;
    public bool _canTeleport;
    public bool _sweepable;
    public bool _allowFixedRes;
    public int ObjectId { get => _objectId; }

    /// <summary>Restart menu bits from <see cref="EntityDieMsg.RestartFlags"/> (player deaths).</summary>
    public int RestartFlags { get; private set; }

    public static DieDto FromEntityDie(EntityDieMsg msg)
    {
        if (msg == null)
            throw new System.ArgumentNullException(nameof(msg));
        var dto = new DieDto();
        dto._objectId = (int)msg.EntityValue;
        dto.RestartFlags = DieRestartMenu.NormalizeRestartFlags(msg.RestartFlags);
        return dto;
    }

    /// <summary>Fineage Net die row for NPC deaths (no restart tail).</summary>
    public static DieDto FromZoneWire(int objectId)
    {
        var dto = new DieDto();
        dto._objectId = objectId;
        return dto;
    }

    public void ReadFrom(PacketReader reader)
    {
        _objectId = reader.ReadI();
        _canTeleport = reader.ReadI() == 1;

        int hideoutId = reader.ReadI(); // 6d 01 00 00 00 - to hide away
        int castleId = reader.ReadI(); // 6d 02 00 00 00 - to castle
        int siegeHQ = reader.ReadI(); // 6d 05 00 00 00 - to siege HQ

        _sweepable = reader.ReadI() == 1; // sweepable (blue glow)
        _allowFixedRes = reader.ReadI() == 1; // fixed
    }
}