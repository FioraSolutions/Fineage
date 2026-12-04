using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Ctrl force-attack cursor (#1983). Interlude swaps the whole pointer for a dagger while Ctrl is held,
/// in both flavours: the plain dagger over anything that is not attackable, the hostile one over a real
/// target. The art is the original <c>nwindow.dll</c> cursor pair — the only two 31x32 entries — so the
/// second test pins that contract rather than a size someone guessed.
/// </summary>
public sealed class ForceAttackCursorEditModeTests
{
    [Test]
    public void Cursor_kinds_cover_both_dagger_states()
    {
        var names = System.Enum.GetNames(typeof(EntityInteraction.CursorKind));
        CollectionAssert.Contains(names, "ForceAttack");
        CollectionAssert.Contains(names, "ForceAttackHostile");
    }

    [Test]
    public void Dagger_art_is_the_original_31x32_pair()
    {
        Assert.AreEqual(31, GameCursor.DaggerArtWidth, "original nwindow.dll CURSOR 8/9 are 31 px wide");
        Assert.AreEqual(32, GameCursor.DaggerArtHeight, "original nwindow.dll CURSOR 8/9 are 32 px tall");

        Texture2D plain = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/Wand");
        Texture2D hostile = Resources.Load<Texture2D>("Data/UI/Assets/Cursor/Wand2");
        Assert.IsNotNull(plain, "Wand.png (plain force-attack dagger) missing");
        Assert.IsNotNull(hostile, "Wand2.png (hostile force-attack dagger) missing");
        Assert.AreEqual(31, plain.width);
        Assert.AreEqual(32, plain.height);
        Assert.AreEqual(31, hostile.width);
        Assert.AreEqual(32, hostile.height);
    }

    [Test]
    public void Dagger_hotspot_comes_from_the_original_cursor_group()
    {
        // GROUP_CURSOR 136/137 in nwindow.dll carry hotspot (1,24); the 32x32 arrows use (1,8).
        Assert.AreEqual(new Vector2(1f, 24f), GameCursor.DaggerHotspot);
        Assert.AreEqual(new Vector2(1f, 8f), GameCursor.ArrowHotspot);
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
        // Ctrl over nothing is still the arrow; the dagger needs a target under the pointer.
        Assert.AreEqual(EntityInteraction.CursorKind.Default, EntityInteraction.ResolveCursor(null, forceAttack: true));

        // Ctrl over an attackable entity must not fall back to the plain sword.
        Assert.AreNotEqual(EntityInteraction.CursorKind.Attack,
            EntityInteraction.ResolveCursorWithForceAttack(attackable: true));
        Assert.AreNotEqual(EntityInteraction.CursorKind.Talk,
            EntityInteraction.ResolveCursorWithForceAttack(attackable: false));
    }
}
