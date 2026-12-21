using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2149: a bypass link is addressed by one rule (<see cref="NetBypassTarget"/>), and the page on screen owns the NPC
/// (<see cref="NetNpcSession.OpenDialog"/>), so a link is never dropped without a word and never sent to a stale NPC.
/// </summary>
public sealed class NetBypassTargetEditModeTests
{
    [SetUp]
    public void Reset() => NetNpcSession.Reset();

    [Test]
    public void Npc_link_goes_to_the_npc_of_the_open_page()
    {
        NetNpcSession.OpenDialog(4242);
        NetBypassTarget.Resolution r = NetBypassTarget.Resolve(
            "bypass -h npc_4242_Chat 1", NetNpcSession.ActiveNpcObjectId, NetNpcSession.WindowsOpen);
        Assert.AreEqual(NetBypassTarget.Kind.Send, r.Kind);
        Assert.AreEqual(4242, r.NpcObjectId);
    }

    [Test]
    public void A_page_without_an_npc_replaces_the_previous_npc()
    {
        NetNpcSession.OpenDialog(4242);
        NetNpcSession.OpenDialog(0);
        Assert.AreEqual(0, NetNpcSession.ActiveNpcObjectId);

        NetNpcSession.OpenDialog(4242);
        NetNpcSession.OpenShop(0, 0);
        Assert.AreEqual(0, NetNpcSession.ActiveNpcObjectId);
    }

    [Test]
    public void Link_of_a_page_without_an_npc_is_still_sent_with_npc_zero()
    {
        // The tutorial help book (item 5588) is shown with NpcObjectId 0; its links are "player_help ...".
        NetNpcSession.OpenDialog(4242);
        NetNpcSession.OpenDialog(0);
        NetBypassTarget.Resolution r = NetBypassTarget.Resolve(
            "player_help tutorial/5588-1.htm#5588", NetNpcSession.ActiveNpcObjectId, NetNpcSession.WindowsOpen);
        Assert.AreEqual(NetBypassTarget.Kind.SendWithoutNpc, r.Kind);
        Assert.AreEqual(0, r.NpcObjectId);
    }

    [Test]
    public void Link_that_names_its_npc_is_sent_even_without_an_open_npc_page()
    {
        NetNpcSession.OpenNpcLessPage();
        NetBypassTarget.Resolution r = NetBypassTarget.Resolve(
            "npc_4242_Chat 1", NetNpcSession.ActiveNpcObjectId, NetNpcSession.WindowsOpen);
        Assert.AreEqual(NetBypassTarget.Kind.Send, r.Kind);
    }

    [Test]
    public void Admin_and_community_board_links_need_no_npc()
    {
        foreach (string link in new[] { "admin_gmshop", "bypass -h admin_buy", "_bbshome", "bypass _bbsclan" })
        {
            NetBypassTarget.Resolution r = NetBypassTarget.Resolve(link, 0, htmlWindowsOpen: false);
            Assert.AreEqual(NetBypassTarget.Kind.Send, r.Kind, link);
            Assert.AreEqual(0, r.NpcObjectId, link);
        }
    }

    [Test]
    public void Orphan_npc_dialog_link_without_an_open_page_is_refused()
    {
        Assert.IsFalse(NetNpcSession.WindowsOpen);
        NetBypassTarget.Resolution r = NetBypassTarget.Resolve("Chat 1", 0, htmlWindowsOpen: false);
        Assert.AreEqual(NetBypassTarget.Kind.Refuse, r.Kind);
        Assert.AreEqual(0, r.NpcObjectId);
    }

    [Test]
    public void Refuse_log_names_bypass_and_session_state()
    {
        string msg = NetBypassTarget.RefuseLogMessage("Chat 1", 0, false);
        StringAssert.Contains("Chat 1", msg);
        StringAssert.Contains("ActiveNpcObjectId=0", msg);
        StringAssert.Contains("WindowsOpen=False", msg);
    }

    [Test]
    public void Orphan_link_refuse_message_is_logged_as_error()
    {
        string msg = NetBypassTarget.RefuseLogMessage("Chat 1", 0, false);
        LogAssert.Expect(LogType.Error, new Regex("not sent: no NPC page is open"));
        UnityEngine.Debug.LogError(msg);
    }
}
