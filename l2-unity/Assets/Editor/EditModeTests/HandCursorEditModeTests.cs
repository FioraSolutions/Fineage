using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude hand cursor (#1984). UWindow gives every window a <c>HandCursor</c>
/// (<c>UWindow.Icons.MouseHand</c>, hotspot 11/1) and hands it to the controls that do something —
/// buttons, the pannable map viewport, HTML links. Frames and static labels must stay on the arrow, so
/// these tests pin which UI picks resolve to the hand (ground loot uses <c>Pickup.png</c> instead).
/// </summary>
public sealed class HandCursorEditModeTests
{
    [Test]
    public void Button_resolves_to_hand()
    {
        var button = new Button();
        Assert.IsTrue(L2UiHandCursorPolicy.ResolvesToHand(button));
    }

    [Test]
    public void Child_of_a_button_resolves_to_hand()
    {
        var button = new Button();
        var label = new Label("ok");
        button.Add(label);
        Assert.IsTrue(L2UiHandCursorPolicy.ResolvesToHand(label));
    }

    [Test]
    public void Map_pan_viewport_resolves_to_hand()
    {
        var viewport = new VisualElement { name = "viewport" };
        Assert.IsTrue(L2UiHandCursorPolicy.ResolvesToHand(viewport));
    }

    [Test]
    public void Link_element_resolves_to_hand()
    {
        var link = new VisualElement { name = "html_byref_link" };
        Assert.IsTrue(L2UiHandCursorPolicy.ResolvesToHand(link));
    }

    [Test]
    public void Plain_frame_and_label_keep_the_arrow()
    {
        var frame = new VisualElement { name = "window_bg" };
        Assert.IsFalse(L2UiHandCursorPolicy.ResolvesToHand(frame));

        var label = new Label("Lineage");
        Assert.IsFalse(L2UiHandCursorPolicy.ResolvesToHand(label));

        Assert.IsFalse(L2UiHandCursorPolicy.ResolvesToHand(null));
    }

    [Test]
    public void Hand_art_and_hotspot_are_the_original_ones()
    {
        // UWindowRootWindow.uc: HandCursor.Tex = UWindow.Icons.MouseHand, HotX 11, HotY 1.
        Assert.AreEqual(new Vector2(11f, 1f), GameCursor.HandHotspot);

        Texture2D hand = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/Hand");
        Assert.IsNotNull(hand, "Hand.png (UWindow.Icons.MouseHand) missing");
        Assert.AreEqual(32, hand.width);
        Assert.AreEqual(32, hand.height);
    }

    [Test]
    public void Hand_id_is_distinct_from_the_world_cursor_set()
    {
        Assert.AreNotEqual(GameCursor.DefaultId, GameCursor.HandId);
        Assert.AreNotEqual(GameCursor.AttackId, GameCursor.HandId);
        Assert.AreNotEqual(GameCursor.TalkId, GameCursor.HandId);
        Assert.AreNotEqual(GameCursor.PickupId, GameCursor.HandId);
        Assert.AreNotEqual(GameCursor.ForceAttackId, GameCursor.HandId);
    }
}
