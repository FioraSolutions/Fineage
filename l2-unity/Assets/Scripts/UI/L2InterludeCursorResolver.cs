using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Single Interlude cursor state resolver for world hover, UI hover, and Ctrl force-attack (#2122).
/// <see cref="NpcCursorManager"/> and tests share this; do not duplicate priority rules elsewhere.
/// </summary>
public static class L2InterludeCursorResolver
{
    public struct Request
    {
        public WorldPointerPick.Kind WorldKind;
        public Entity Entity;
        public VisualElement UiPicked;
        public bool PointerOverPanel;
        public bool ForceAttack;
    }

    public enum ResolvedKind
    {
        Default,
        Attack,
        Talk,
        Pickup,
        Hand,
        ForceAttack,
        ForceAttackHostile,
    }

    public static ResolvedKind ResolveKind(in Request request)
    {
        if (request.WorldKind == WorldPointerPick.Kind.Drop)
            return ResolvedKind.Pickup;

        if (request.WorldKind == WorldPointerPick.Kind.Entity && request.Entity != null)
            return MapEntityCursor(EntityInteraction.ResolveCursor(request.Entity, request.ForceAttack));

        if (request.PointerOverPanel && L2UiPickupCursorPolicy.ResolvesToPickup(request.UiPicked))
            return ResolvedKind.Pickup;

        if (L2UiHandCursorPolicy.ResolvesToHand(request.UiPicked))
            return ResolvedKind.Hand;

        if (request.PointerOverPanel)
            return ResolvedKind.Default;

        return ResolvedKind.Default;
    }

    static ResolvedKind MapEntityCursor(EntityInteraction.CursorKind kind)
    {
        switch (kind)
        {
            case EntityInteraction.CursorKind.Attack:
                return ResolvedKind.Attack;
            case EntityInteraction.CursorKind.Talk:
                return ResolvedKind.Talk;
            case EntityInteraction.CursorKind.ForceAttack:
                return ResolvedKind.ForceAttack;
            case EntityInteraction.CursorKind.ForceAttackHostile:
                return ResolvedKind.ForceAttackHostile;
            default:
                return ResolvedKind.Default;
        }
    }

    public static int GameCursorId(ResolvedKind kind)
    {
        switch (kind)
        {
            case ResolvedKind.Attack:
                return GameCursor.AttackId;
            case ResolvedKind.Talk:
                return GameCursor.TalkId;
            case ResolvedKind.Pickup:
                return GameCursor.PickupId;
            case ResolvedKind.Hand:
                return GameCursor.HandId;
            case ResolvedKind.ForceAttack:
                return GameCursor.ForceAttackId;
            case ResolvedKind.ForceAttackHostile:
                return GameCursor.ForceAttackHostileId;
            default:
                return GameCursor.DefaultId;
        }
    }

    /// <summary>Resources name under <c>Data/UI/Assets/Cursor/</c> (no extension).</summary>
    public static string AssetName(ResolvedKind kind)
    {
        switch (kind)
        {
            case ResolvedKind.Attack:
            case ResolvedKind.ForceAttack:
            case ResolvedKind.ForceAttackHostile:
                return L2InterludeGameCursorCatalog.AttackAsset;
            case ResolvedKind.Talk:
                return L2InterludeGameCursorCatalog.TalkAsset;
            case ResolvedKind.Pickup:
                return L2InterludeGameCursorCatalog.PickupAsset;
            case ResolvedKind.Hand:
                return L2InterludeGameCursorCatalog.HandAsset;
            default:
                return L2InterludeGameCursorCatalog.DefaultAsset;
        }
    }

    public static Vector2 Hotspot(ResolvedKind kind)
    {
        switch (kind)
        {
            case ResolvedKind.Hand:
                return GameCursor.HandHotspot;
            default:
                return GameCursor.ArrowHotspot;
        }
    }
}