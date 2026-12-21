using NUnit.Framework;

/// <summary>#2149: outbound NPC bypass validation before a bypass is sent to the zone.</summary>
public sealed class NetBypassSendEditModeTests
{
    [Test]
    public void Validate_accepts_normal_npc_and_admin_bypasses()
    {
        Assert.IsNull(NetBypass.ValidateOutboundOrError(4242, "Chat 1"));
        Assert.IsNull(NetBypass.ValidateOutboundOrError(0, "admin_gmshop"));
        Assert.IsNull(NetBypass.ValidateOutboundOrError(0, "player_help tutorial/5588-1.htm#5588"));
    }

    [Test]
    public void Empty_bypass_returns_error_message()
    {
        string err = NetBypass.ValidateOutboundOrError(4242, "   ");
        Assert.IsNotNull(err);
        StringAssert.Contains("empty bypass command", err);
        StringAssert.Contains("npc 4242", err);
    }

    [Test]
    public void Unexpanded_placeholder_returns_error_message()
    {
        string err = NetBypass.ValidateOutboundOrError(4242, "bypass %objectId%_Chat 1");
        Assert.IsNotNull(err);
        StringAssert.Contains("%objectId%", err);
        StringAssert.Contains("not sent", err);
    }

}