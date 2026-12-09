public class SendTradeRequestDto : IWireDto
{

    private int _senderId;
    private string _senderName = "";

    public int SenderId { get { return _senderId; } }

    /// <summary>
    /// The requestor's name as the <c>TradeAsk</c> packet carries it. The question reads
    /// "$c1 is requesting a trade", so an empty name paints an anonymous request even when the world has not
    /// spawned the player yet.
    /// </summary>
    public string SenderName { get { return _senderName; } }

    /// <summary>Build from the Fineage Net trade ask row (1073).</summary>
    public static SendTradeRequestDto FromNet(int requestorObjectId, string requestorName)
    {
        var dto = new SendTradeRequestDto();
        dto._senderId = requestorObjectId;
        dto._senderName = requestorName ?? "";
        return dto;
    }

    

    public void ReadFrom(PacketReader reader)
    {
        _senderId = reader.ReadI();
    }
}
