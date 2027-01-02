using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Ctrl force-attack cursor (#1983, #2122). Interlude shows the sword glyph while Ctrl is held,
/// not the legacy <c>Wand.png</c> magic-staff extract from nwindow.dll CURSOR 8.
/// </summary>
public sealed class ForceAttackCursorEditModeTests
{
    [Test]
    public void Cursor_kinds_cover_both_force_attack_states()
    {
        var names = System.Enum.GetNames(typeof(EntityInteraction.CursorKind));
        CollectionAssert.Contains(names, "ForceAttack");
        CollectionAssert.Contains(names, "ForceAttackHostile");
    }

    [Test]
    public void Force_attack_resolves_to_sword_asset_not_magic_wand()
    {
        Texture2D sword = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/" + L2InterludeGameCursorCatalog.AttackAsset);
        Texture2D wand = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/" + L2InterludeGameCursorCatalog.LegacyForceAttackPlainAsset);
        Assert.IsNotNull(sword, "Attack.png (sword) missing");
        Assert.IsNotNull(wand, "Wand.png legacy extract missing");

        Assert.AreEqual(L2InterludeGameCursorCatalog.AttackAsset,
            L2InterludeCursorResolver.AssetName(L2InterludeCursorResolver.ResolvedKind.ForceAttack));
        Assert.AreEqual(L2InterludeGameCursorCatalog.AttackAsset,
            L2InterludeCursorResolver.AssetName(L2InterludeCursorResolver.ResolvedKind.ForceAttackHostile));
        Assert.AreNotEqual(L2InterludeGameCursorCatalog.LegacyForceAttackPlainAsset,
            L2InterludeCursorResolver.AssetName(L2InterludeCursorResolver.ResolvedKind.ForceAttack));
    }

    [Test]
    public void Force_attack_uses_arrow_hotspot_like_other_32x32_world_cursors()
    {
        Assert.AreEqual(GameCursor.ArrowHotspot,
            L2InterludeCursorResolver.Hotspot(L2InterludeCursorResolver.ResolvedKind.ForceAttack));
        Assert.AreEqual(GameCursor.ArrowHotspot,
            L2InterludeCursorResolver.Hotspot(L2InterludeCursorResolver.ResolvedKind.ForceAttackHostile));
    }

    [Test]
    public void Force_attack_ids_are_distinct_from_the_plain_cursor_set()
    {
        Assert.AreNotEqual(GameCursor.DefaultId, GameCursor.ForceAttackId);
        Assert.AreNotEqual(GameCursor.AttackId, GameCursor.ForceAttackId);
        Assert.AreNotEqual(GameCursor.ForceAttackId, GameCursor.ForceAttackHostileId);
    }

    [Test]
    public void No_entity_resolves_to_plain_default_while_ctrl_is_held()
    {
        Assert.AreEqual(EntityInteraction.CursorKind.Default, EntityInteraction.ResolveCursor(null, forceAttack: true));

        Assert.AreNotEqual(EntityInteraction.CursorKind.Attack,
            EntityInteraction.ResolveCursorWithForceAttack(attackable: true));
        Assert.AreNotEqual(EntityInteraction.CursorKind.Talk,
            EntityInteraction.ResolveCursorWithForceAttack(attackable: false));
    }
}