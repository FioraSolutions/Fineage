# Interlude cursor map (Fineage vs original)

Source of truth for in-world cursors: `nwindow.dll` `GROUP_CURSOR` resources (committed as `l2-unity/Assets/Resources/Data/UI/Assets/Cursor/*.png` and `Cur/Cursor Entry_*.cur`). UI chrome cursors: `UWindow.Icons.*` in `UWindowRootWindow.uc` (committed `Hand.png`, resize handles, etc.).

Runtime selection is centralized in `L2InterludeCursorResolver` (`NpcCursorManager` is the sole OS cursor writer in-world).

## Asset inventory (committed)

| Asset | Size | Hotspot | Original source |
|-------|------|---------|-------------------|
| `Default.png` | 32×32 | (1, 8) | nwindow default arrow |
| `Attack.png` | 32×32 | (1, 8) | nwindow attack / sword hover |
| `Talk.png` | 32×32 | (1, 8) | nwindow talk hover |
| `Pickup.png` | 32×32 | (1, 8) | nwindow GROUP_CURSOR **107** (metallic gauntlet) |
| `Hand.png` | 32×32 | (11, 1) | `UWindow.Icons.MouseHand` |
| `Wand.png` | 31×32 | — | nwindow CURSOR 8 legacy extract (magic staff); **not used at runtime** (#2122) |
| `Wand2.png` | 31×32 | — | nwindow CURSOR 9 legacy extract (sword + mark); retained, not used for Ctrl (#2122) |
| `Resize_*.png` | 32×32 | — | UWindow splitters (future window chrome) |

## State → cursor (Interlude playtest / #2122)

| Player context | Original (expected) | Fineage resolver kind | Asset |
|----------------|--------------------|-----------------------|-------|
| Empty world / walk | Arrow | `Default` | `Default` |
| Hover attackable NPC/mob | Sword | `Attack` | `Attack` |
| Hover peaceful NPC | Talk head | `Talk` | `Talk` |
| Hover ground item drop | Metallic gauntlet | `Pickup` | `Pickup` |
| Hover map viewport / `MinimapCtrl` | Metallic gauntlet | `Pickup` | `Pickup` |
| Hover UI button / HTML link | Blue hand (`MouseHand`) | `Hand` | `Hand` |
| Ctrl + target (force attack) | Sword | `ForceAttack` / `ForceAttackHostile` | `Attack` |
| UI panel chrome (no affordance) | Arrow | `Default` | `Default` |

### Resolver priority (in-world)

1. World ray: **drop** → `Pickup`
2. World ray: **entity** → `EntityInteraction.ResolveCursor` (respects Ctrl)
3. UI pick on panel: **map/minimap** → `Pickup`
4. UI pick: **hand affordance** → `Hand`
5. UI panel hit → `Default`
6. Else → `Default`

Ground loot always beats UI hand when both would apply (#2122).

## Code map

| Piece | Role |
|-------|------|
| `L2InterludeCursorResolver` | State → kind, asset name, hotspot, `GameCursor` id |
| `L2UiPickupCursorPolicy` | Map/minimap elements → pickup gauntlet |
| `L2UiHandCursorPolicy` | Buttons, links → `MouseHand` |
| `EntityInteraction.ResolveCursor` | World entity + Ctrl → attack/talk/force kinds |
| `WorldPointerPick` | Shared drop/entity ray with clicks |
| `GameCursor` | Single `Cursor.SetCursor` writer |

## Related issues

- #1983 / #1994 — Ctrl wired to force-attack kinds (logic)
- #1984 / #1995 — UI hand from `MouseHand`
- #2571 / #2583 — Pickup art fingerprint for GROUP_CURSOR 107
- #2122 — Correct map + loot priority; sword under Ctrl; audit table (this doc)