using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>
/// #2616: Covers player slash-command parsing (case-insensitivity, exact word boundaries, arguments),
/// Interlude channel prefixes (!, ", #, @, +, $), private whispers, command routing, and NetCodec round-trips.
/// </summary>
public sealed class ChatCommandsAndRoutingEditModeTests
{
    [TestCase("/unstuck", PlayerCommand.UNSTUCK, 52, "")]
    [TestCase("/UNSTUCK", PlayerCommand.UNSTUCK, 52, "")]
    [TestCase("/loc", PlayerCommand.LOC, 0, "")]
    [TestCase("/time", PlayerCommand.TIME, 77, "")]
    [TestCase("/Time", PlayerCommand.TIME, 77, "")]
    [TestCase("/TIME", PlayerCommand.TIME, 77, "")]
    [TestCase("/invite", PlayerCommand.INVITE, 16, "")]
    [TestCase("/Invite", PlayerCommand.INVITE, 16, "")]
    [TestCase("/INVITE Alice", PlayerCommand.INVITE, 16, "Alice")]
    [TestCase("/invite   Alice  ", PlayerCommand.INVITE, 16, "Alice")]
    [TestCase("/leave", PlayerCommand.LEAVE, 17, "")]
    [TestCase("/Leave", PlayerCommand.LEAVE, 17, "")]
    [TestCase("/dismiss Bob", PlayerCommand.DISMISS, 18, "Bob")]
    [TestCase("/Dismiss Bob", PlayerCommand.DISMISS, 18, "Bob")]
    [TestCase("/target Gremlin", PlayerCommand.TARGET, 12, "Gremlin")]
    [TestCase("/target Guard Bob", PlayerCommand.TARGET, 12, "Guard Bob")]
    [TestCase("/targetnext", PlayerCommand.TARGETNEXT, 13, "")]
    [TestCase("/TARGETNEXT", PlayerCommand.TARGETNEXT, 13, "")]
    [TestCase("/attack", PlayerCommand.ATTACK, 8, "")]
    [TestCase("/attackforce", PlayerCommand.ATTACKFORCE, 9, "")]
    [TestCase("/attackstand", PlayerCommand.ATTACKSTAND, 10, "")]
    [TestCase("/sit", PlayerCommand.SIT, 4, "")]
    [TestCase("/sitstand", PlayerCommand.SITSTAND, 57, "")]
    [TestCase("/walk", PlayerCommand.WALK, 6, "")]
    [TestCase("/walkrun", PlayerCommand.WALKRUN, 58, "")]
    [TestCase("/mount", PlayerCommand.MOUNT, 61, "")]
    [TestCase("/mountdismount", PlayerCommand.MOUNTDISMOUNT, 60, "")]
    [TestCase("/dismount", PlayerCommand.DISMOUNT, 62, "")]
    [TestCase("/friendinvite Carol", PlayerCommand.FRIENDINVITE, 36, "Carol")]
    [TestCase("/block Troll", PlayerCommand.BLOCK, 44, "Troll")]
    [TestCase("/unblock Troll", PlayerCommand.UNBLOCK, 45, "Troll")]
    public void PlayerCommands_TryParse_matches_exact_token_case_insensitively_with_arguments(
        string input,
        PlayerCommand expectedType,
        int expectedId,
        string expectedArg)
    {
        Assert.IsTrue(PlayerCommands.TryParse(input, out PlayerCommandData cmd, out string arg), input);
        Assert.NotNull(cmd);
        Assert.AreEqual(expectedType, cmd.Type, input);
        Assert.AreEqual(expectedId, cmd.Id, input);
        Assert.AreEqual(expectedArg, arg, input);
    }

    [TestCase("")]
    [TestCase("hello")]
    [TestCase("/")]
    [TestCase("/unknowncmd")]
    [TestCase("/targetnextextra")]
    [TestCase("//gm_spawn 123")]
    public void PlayerCommands_TryParse_rejects_non_commands_unknowns_and_gm_commands(string input)
    {
        Assert.IsFalse(PlayerCommands.TryParse(input, out PlayerCommandData cmd, out _), input);
        Assert.IsNull(cmd);
        Assert.IsNull(PlayerCommands.FindByText(input));
    }

    [TestCase(0, "!Looking for party", 1, "Looking for party", "")]
    [TestCase(0, "+WTS Soulshots", 8, "WTS Soulshots", "")]
    [TestCase(0, "#Pull the next mob", 3, "Pull the next mob", "")]
    [TestCase(0, "@Siege at 20:00", 4, "Siege at 20:00", "")]
    [TestCase(0, "$Alliance regroup", 9, "Alliance regroup", "")]
    [TestCase(0, "\"Alice hey there!", 2, "hey there!", "Alice")]
    [TestCase(3, "plain text in party tab", 3, "plain text in party tab", "")]
    [TestCase(8, "!override trade tab with shout", 1, "override trade tab with shout", "")]
    public void ChatCommands_TryParseOutgoing_routes_all_Interlude_prefixes_and_whispers(
        int tabId,
        string raw,
        int expectedChatType,
        string expectedMessage,
        string expectedTarget)
    {
        Assert.IsTrue(
            ChatCommands.TryParseOutgoing(tabId, raw, out int chatType, out string message, out string target),
            raw);
        Assert.AreEqual(expectedChatType, chatType, raw);
        Assert.AreEqual(expectedMessage, message, raw);
        Assert.AreEqual(expectedTarget, target, raw);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("!")]
    [TestCase("!   ")]
    [TestCase("+")]
    [TestCase("#")]
    [TestCase("@")]
    [TestCase("$")]
    [TestCase("\"")]
    [TestCase("\"Alice")]
    [TestCase("\"Alice   ")]
    [TestCase("\" noTarget")]
    public void ChatCommands_TryParseOutgoing_rejects_empty_and_malformed_lines(string raw)
    {
        Assert.IsFalse(ChatCommands.TryParseOutgoing(0, raw, out _, out _, out _), raw);
    }

    [TestCase("/unstuck", ChatPlayerCommandRouteKind.UserCommand, 52, "")]
    [TestCase("/loc", ChatPlayerCommandRouteKind.UserCommand, 0, "")]
    [TestCase("/time", ChatPlayerCommandRouteKind.UserCommand, 77, "")]
    [TestCase("/mount", ChatPlayerCommandRouteKind.UserCommand, 61, "")]
    [TestCase("/dismount", ChatPlayerCommandRouteKind.UserCommand, 62, "")]
    [TestCase("/partyinfo", ChatPlayerCommandRouteKind.UserCommand, 81, "")]
    [TestCase("/warlist", ChatPlayerCommandRouteKind.UserCommand, 90, "")]
    [TestCase("/invite Alice", ChatPlayerCommandRouteKind.PartyInvite, 16, "Alice")]
    [TestCase("/leave", ChatPlayerCommandRouteKind.PartyLeave, 17, "")]
    [TestCase("/dismiss Bob", ChatPlayerCommandRouteKind.PartyDismiss, 18, "Bob")]
    [TestCase("/target Gremlin", ChatPlayerCommandRouteKind.TargetByName, 12, "Gremlin")]
    [TestCase("/targetnext", ChatPlayerCommandRouteKind.TargetNext, 13, "")]
    [TestCase("/trade Alice", ChatPlayerCommandRouteKind.Trade, 11, "Alice")]
    [TestCase("/assist", ChatPlayerCommandRouteKind.Assist, 15, "")]
    [TestCase("/pickup", ChatPlayerCommandRouteKind.Pickup, 14, "")]
    [TestCase("/attack", ChatPlayerCommandRouteKind.Attack, 8, "")]
    [TestCase("/attackforce", ChatPlayerCommandRouteKind.AttackForce, 9, "")]
    [TestCase("/friendinvite Carol", ChatPlayerCommandRouteKind.FriendInvite, 36, "Carol")]
    [TestCase("/friendlist", ChatPlayerCommandRouteKind.FriendList, 37, "")]
    [TestCase("/frienddel Carol", ChatPlayerCommandRouteKind.FriendDelete, 38, "Carol")]
    [TestCase("/block Troll", ChatPlayerCommandRouteKind.Block, 44, "Troll")]
    [TestCase("/unblock Troll", ChatPlayerCommandRouteKind.Unblock, 45, "Troll")]
    [TestCase("/blocklist", ChatPlayerCommandRouteKind.BlockList, 43, "")]
    [TestCase("/allblock", ChatPlayerCommandRouteKind.AllBlock, 78, "")]
    [TestCase("/allunblock", ChatPlayerCommandRouteKind.AllUnblock, 79, "")]
    [TestCase("/sit", ChatPlayerCommandRouteKind.ActionUse, 4, "")]
    [TestCase("/walk", ChatPlayerCommandRouteKind.ActionUse, 6, "")]
    [TestCase("/run", ChatPlayerCommandRouteKind.ActionUse, 7, "")]
    [TestCase("/socialhello", ChatPlayerCommandRouteKind.ActionUse, 21, "")]
    public void ChatPlayerCommandRoutes_Resolve_maps_commands_to_expected_route(
        string input,
        ChatPlayerCommandRouteKind expectedKind,
        int expectedCommandId,
        string expectedArg)
    {
        Assert.IsTrue(PlayerCommands.TryParse(input, out PlayerCommandData cmd, out string arg), input);
        ChatPlayerCommandRoute route = ChatPlayerCommandRoutes.Resolve(cmd, arg);
        Assert.AreEqual(expectedKind, route.Kind, input);
        Assert.AreEqual(expectedCommandId, route.CommandId, input);
        Assert.AreEqual(expectedArg, route.Argument, input);
    }

    [TestCase(0)]
    [TestCase(52)]
    [TestCase(77)]
    public void BypassUserCmd_codec_roundtrips_user_command_ids(int commandId)
    {
        byte[] bytes = NetCodec.EncodeBypassUserCmd(new BypassUserCmdNetMsg { CommandId = commandId });
        BypassUserCmdNetMsg decoded = NetCodec.DecodeBypassUserCmd(bytes);
        Assert.AreEqual(commandId, decoded.CommandId);
    }

    [Test]
    public void Say_codec_roundtrips_whisper_with_target_and_channels_without_target()
    {
        byte[] whisperBytes = NetCodec.EncodeSay(new SayNetMsg
        {
            Text = "hello there",
            ChatType = NetChat.Tell,
            Target = "Alice"
        });
        SayNetMsg whisper = NetCodec.DecodeSay(whisperBytes);
        Assert.AreEqual("hello there", whisper.Text);
        Assert.AreEqual(NetChat.Tell, whisper.ChatType);
        Assert.AreEqual("Alice", whisper.Target);

        byte[] shoutBytes = NetCodec.EncodeSay(new SayNetMsg
        {
            Text = "LFG",
            ChatType = NetChat.Shout,
            Target = ""
        });
        SayNetMsg shout = NetCodec.DecodeSay(shoutBytes);
        Assert.AreEqual("LFG", shout.Text);
        Assert.AreEqual(NetChat.Shout, shout.ChatType);
        Assert.AreEqual("", shout.Target);
    }

    [Test]
    public void Friend_and_Block_codecs_roundtrip()
    {
        FriendInviteNetMsg invite = NetCodec.DecodeFriendInvite(
            NetCodec.EncodeFriendInvite(new FriendInviteNetMsg { Name = "Alice" }));
        Assert.AreEqual("Alice", invite.Name);

        FriendDeleteNetMsg del = NetCodec.DecodeFriendDelete(
            NetCodec.EncodeFriendDelete(new FriendDeleteNetMsg { Name = "Bob" }));
        Assert.AreEqual("Bob", del.Name);

        BlockRequestNetMsg block = NetCodec.DecodeBlockRequest(
            NetCodec.EncodeBlockRequest(new BlockRequestNetMsg
            {
                Type = ChatPlayerCommandRoutes.BlockTypeAdd,
                Name = "Troll"
            }));
        Assert.AreEqual(ChatPlayerCommandRoutes.BlockTypeAdd, block.Type);
        Assert.AreEqual("Troll", block.Name);
    }

    [Test]
    public void Whisper_display_formats_incoming_and_outgoing_and_shows_on_All_tab()
    {
        Assert.IsTrue(NetChat.ShowsOnAllTab(NetChat.Tell));
        Assert.AreEqual("<color=#ff6bdc>Alice: hi</color>", NetChat.FormatLine("Alice", "hi", NetChat.Tell));
        Assert.AreEqual("<color=#ff6bdc>->Bob: hi</color>", NetChat.FormatLine("->Bob", "hi", NetChat.Tell));
    }
}
