using NUnit.Framework;
using UnityEngine.UIElements;

/// <summary>
/// Shared resolver priority and mappings for Interlude cursors (#2122).
/// </summary>
public sealed class InterludeCursorMappingEditModeTests
{
    static L2InterludeCursorResolver.Request Req(
        WorldPointerPick.Kind worldKind,
        VisualElement uiPicked = null,
        bool pointerOverPanel = false,
        bool forceAttack = false) =>
        new L2InterludeCursorResolver.Request
        {
            WorldKind = worldKind,
            Entity = null,
            UiPicked = uiPicked,
            PointerOverPanel = pointerOverPanel,
            ForceAttack = forceAttack,
        };

    [Test]
    public void Ground_drop_wins_over_ui_hand()
    {
        var button = new Button();
        var kind = L2InterludeCursorResolver.ResolveKind(Req(WorldPointerPick.Kind.Drop, button, pointerOverPanel: true));
        Assert.AreEqual(L2InterludeCursorResolver.ResolvedKind.Pickup, kind);
        Assert.AreEqual(L2InterludeGameCursorCatalog.PickupAsset, L2InterludeCursorResolver.AssetName(kind));
    }

    [Test]
    public void Map_viewport_on_panel_resolves_to_pickup()
    {
        var viewport = new VisualElement { name = "viewport" };
        var kind = L2InterludeCursorResolver.ResolveKind(Req(WorldPointerPick.Kind.None, viewport, pointerOverPanel: true));
        Assert.AreEqual(L2InterludeCursorResolver.ResolvedKind.Pickup, kind);
    }

    [Test]
    public void Minimap_control_resolves_to_pickup()
    {
        var ctrl = new VisualElement { name = "MinimapCtrl" };
        var kind = L2InterludeCursorResolver.ResolveKind(Req(WorldPointerPick.Kind.None, ctrl, pointerOverPanel: true));
        Assert.AreEqual(L2InterludeCursorResolver.ResolvedKind.Pickup, kind);
    }

    [Test]
    public void Ui_button_resolves_to_hand_when_not_over_world_drop()
    {
        var button = new Button();
        var kind = L2InterludeCursorResolver.ResolveKind(Req(WorldPointerPick.Kind.None, button, pointerOverPanel: true));
        Assert.AreEqual(L2InterludeCursorResolver.ResolvedKind.Hand, kind);
        Assert.AreEqual(L2InterludeGameCursorCatalog.HandAsset, L2InterludeCursorResolver.AssetName(kind));
    }

    [Test]
    public void Plain_ui_panel_without_affordance_resolves_to_default()
    {
        var frame = new VisualElement { name = "window_bg" };
        var kind = L2InterludeCursorResolver.ResolveKind(Req(WorldPointerPick.Kind.None, frame, pointerOverPanel: true));
        Assert.AreEqual(L2InterludeCursorResolver.ResolvedKind.Default, kind);
    }

    [Test]
    public void Resolver_kind_maps_to_distinct_game_cursor_ids()
    {
        Assert.AreEqual(GameCursor.DefaultId,
            L2InterludeCursorResolver.GameCursorId(L2InterludeCursorResolver.ResolvedKind.Default));
        Assert.AreEqual(GameCursor.AttackId,
            L2InterludeCursorResolver.GameCursorId(L2InterludeCursorResolver.ResolvedKind.Attack));
        Assert.AreEqual(GameCursor.TalkId,
            L2InterludeCursorResolver.GameCursorId(L2InterludeCursorResolver.ResolvedKind.Talk));
        Assert.AreEqual(GameCursor.PickupId,
            L2InterludeCursorResolver.GameCursorId(L2InterludeCursorResolver.ResolvedKind.Pickup));
        Assert.AreEqual(GameCursor.HandId,
            L2InterludeCursorResolver.GameCursorId(L2InterludeCursorResolver.ResolvedKind.Hand));
        Assert.AreEqual(GameCursor.ForceAttackId,
            L2InterludeCursorResolver.GameCursorId(L2InterludeCursorResolver.ResolvedKind.ForceAttack));
        Assert.AreEqual(GameCursor.ForceAttackHostileId,
            L2InterludeCursorResolver.GameCursorId(L2InterludeCursorResolver.ResolvedKind.ForceAttackHostile));
    }

    [Test]
    public void Entity_attack_talk_and_default_asset_names_match_nwindow_extracts()
    {
        Assert.AreEqual(L2InterludeGameCursorCatalog.AttackAsset,
            L2InterludeCursorResolver.AssetName(L2InterludeCursorResolver.ResolvedKind.Attack));
        Assert.AreEqual(L2InterludeGameCursorCatalog.TalkAsset,
            L2InterludeCursorResolver.AssetName(L2InterludeCursorResolver.ResolvedKind.Talk));
        Assert.AreEqual(L2InterludeGameCursorCatalog.DefaultAsset,
            L2InterludeCursorResolver.AssetName(L2InterludeCursorResolver.ResolvedKind.Default));
    }
}