using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>
/// #2191: a party member's TargetSelected / TargetUnselected (SelectorObjectId = that member) must never land on the
/// receiver's own target. Mobius Player.java:4789 (MyTargetSelected to self) vs 4800-4807 (TargetSelected /
/// TargetUnselected to others).
/// </summary>
public sealed class TargetSelectionRouteEditModeTests
{
    sealed class Recorder : ITargetSelectionSink
    {
        public readonly List<string> Calls = new List<string>();
        public void OwnSelected(MyTargetSelectDto dto) => Calls.Add("own-selected:" + dto.ObjectId);
        public void OwnCleared(int clearedTargetObjectId) => Calls.Add("own-cleared:" + clearedTargetObjectId);
        public void PeerSelected(int selectorObjectId, int targetObjectId) => Calls.Add("peer-selected:" + selectorObjectId + ">" + targetObjectId);
        public void PeerCleared(int selectorObjectId) => Calls.Add("peer-cleared:" + selectorObjectId);
    }

    [Test]
    public void Own_selection_goes_to_own_target()
    {
        var sink = new Recorder();
        TargetSelectionRoute.Selected(new TargetSelectedNetMsg { TargetObjectId = 500, ColorHint = 3, SelectorObjectId = 0 }, sink);
        CollectionAssert.AreEqual(new[] { "own-selected:500" }, sink.Calls);
    }

    [Test]
    public void Party_member_selection_is_that_members_aim_not_my_target()
    {
        var sink = new Recorder();
        TargetSelectionRoute.Selected(new TargetSelectedNetMsg { TargetObjectId = 500, SelectorObjectId = 77, X = 1, Y = 2, Z = 3 }, sink);
        CollectionAssert.AreEqual(new[] { "peer-selected:77>500" }, sink.Calls);
    }

    [Test]
    public void Own_clear_closes_own_target()
    {
        var sink = new Recorder();
        TargetSelectionRoute.Unselected(new TargetUnselectedNetMsg { TargetObjectId = 500, SelectorObjectId = 0 }, sink);
        CollectionAssert.AreEqual(new[] { "own-cleared:500" }, sink.Calls);
    }

    [Test]
    public void Party_member_clear_does_not_close_my_target()
    {
        var sink = new Recorder();
        TargetSelectionRoute.Unselected(new TargetUnselectedNetMsg { TargetObjectId = 500, SelectorObjectId = 77 }, sink);
        CollectionAssert.AreEqual(new[] { "peer-cleared:77" }, sink.Calls);
    }
}
