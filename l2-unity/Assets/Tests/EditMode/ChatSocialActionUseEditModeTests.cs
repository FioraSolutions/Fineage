using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// Chat slash social commands (/socialhello … /socialsad) resolve to the same ActionWnd / RequestActionUse id as the
/// ActionWnd social button, from the Interlude actionname table (desc + "(/cmd)" in name). #2115.
/// </summary>
public sealed class ChatSocialActionUseEditModeTests
{
    static Dictionary<string, int> Map()
    {
        Assert.IsTrue(InterludeActionNameFile.TryLoad(out InterludeActionNameFile.Row[] rows));
        return InterludeActionChatCommands.Build(rows);
    }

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
    public void Chat_command_maps_to_ActionWnd_action_id(string chat, int expectedActionId)
    {
        Assert.IsTrue(Map().TryGetValue(chat.Substring(1), out int id), chat);
        Assert.AreEqual(expectedActionId, id, chat);
    }

    [Test]
    public void Every_Interlude_social_action_row_is_reachable_from_its_slash_command_and_is_a_social_row()
    {
        Assert.IsTrue(InterludeActionNameFile.TryLoad(out InterludeActionNameFile.Row[] rows));
        Dictionary<string, int> map = InterludeActionChatCommands.Build(rows);
        int socialRows = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Category != 3)
                continue;
            socialRows++;
            bool reachable = false;
            foreach (KeyValuePair<string, int> kv in map)
            {
                if (kv.Value == rows[i].Id && kv.Key.StartsWith("social"))
                    reachable = true;
            }
            Assert.IsTrue(reachable, "social action id=" + rows[i].Id + " has no slash command in actionname");
            Assert.IsTrue(InterludeActionCatalog.TryGet(rows[i].Id, out InterludeActionCatalog.Entry e));
            Assert.AreEqual(InterludeActionWireKind.Social, e.WireKind, "action id=" + rows[i].Id);
        }
        Assert.AreEqual(12, socialRows);
    }
}
