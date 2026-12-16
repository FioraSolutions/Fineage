using NUnit.Framework;

/// <summary>
/// #2115: slash socials and sit/stand must leave through RequestActionUse (ActionWnd path), not RequestUserCommand.
/// Without <see cref="ChatPlayerCommandRoutes"/>, /social* only hit TryRunSitStandFromChat and were dropped on the wire.
/// </summary>
public sealed class ChatSocialCommandRoutingEditModeTests
{
    [TestCase("/socialhello", 12)]
    [TestCase("/socialvictory", 13)]
    [TestCase("/socialcharge", 14)]
    [TestCase("/socialyes", 24)]
    [TestCase("/socialno", 25)]
    [TestCase("/socialbow", 26)]
    [TestCase("/socialunaware", 29)]
    [TestCase("/socialwaiting", 30)]
    [TestCase("/sociallaugh", 31)]
    [TestCase("/socialapplause", 33)]
    [TestCase("/socialdance", 34)]
    [TestCase("/socialsad", 35)]
    [TestCase("/sit", 0)]
    [TestCase("/stand", 0)]
    [TestCase("/sitstand", 0)]
    public void Slash_social_and_sit_commands_route_to_RequestActionUse(string text, int expectedActionId)
    {
        PlayerCommandData command = PlayerCommands.FindByText(text);
        Assert.NotNull(command, text);

        Assert.IsTrue(
            ChatPlayerCommandRoutes.TryGetRequestActionUseId(command, out int actionId),
            text + " must not fall through to RequestUserCommand (TX dropped no Net opcode)");

        Assert.AreEqual(expectedActionId, actionId, text);
    }

    [Test]
    public void Legacy_sit_stand_only_gate_would_drop_social_slash_commands()
    {
        PlayerCommandData social = PlayerCommands.FindByText("/socialhello");
        Assert.NotNull(social);
        Assert.IsFalse(LegacySitStandChatGateOnly(social.Type));
    }

    [Test]
    public void Party_invite_stays_on_RequestUserCommand_path()
    {
        PlayerCommandData command = PlayerCommands.FindByText("/Invite");
        Assert.NotNull(command);
        Assert.IsFalse(ChatPlayerCommandRoutes.TryGetRequestActionUseId(command, out _));
    }

    static bool LegacySitStandChatGateOnly(PlayerCommand type)
    {
        return type == PlayerCommand.SIT ||
               type == PlayerCommand.STAND ||
               type == PlayerCommand.SITSTAND;
    }
}