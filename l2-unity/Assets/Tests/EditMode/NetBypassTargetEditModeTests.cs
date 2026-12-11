using NUnit.Framework;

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
        NetBypassTarget.Resolution r = NetBypassTarget.Resolve("bypass -h npc_4242_Chat 1", NetNpcSession.ActiveNpcObjectId);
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
    public void Npc_link_without_an_open_npc_page_is_reported_not_dropped()
    {
        NetNpcSession.OpenNpcLessPage();
        NetBypassTarget.Resolution r = NetBypassTarget.Resolve("teleport 1", NetNpcSession.ActiveNpcObjectId);
        Assert.AreEqual(NetBypassTarget.Kind.NoNpc, r.Kind);
    }

    [Test]
    public void Admin_and_community_board_links_need_no_npc()
    {
        foreach (string link in new[] { "admin_gmshop", "bypass -h admin_buy", "_bbshome", "bypass _bbsclan" })
        {
            NetBypassTarget.Resolution r = NetBypassTarget.Resolve(link, 0);
            Assert.AreEqual(NetBypassTarget.Kind.Send, r.Kind, link);
            Assert.AreEqual(0, r.NpcObjectId, link);
        }
    }
}
