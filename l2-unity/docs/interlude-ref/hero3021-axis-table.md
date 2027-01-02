# Infinity hero weapons — geometry-verified blade frame (#3021)

**Origin** = weapon root / hand bone `(0,0,0)`. **Length +X** for effects = normalize(geometry tip − geometry base), with socket names used only when taper is ambiguous (bow) or non-X (fist).

| itemId | type | bounds X | FBX `Sword_Tip` X | FBX `Sword_Base` X | Geometry tip | Along +X | FBX names vs geometry |
|---:|---|---:|---:|---:|---|---:|---|
| 6611 | sword | −0.19 … 0.61 | **−0.19** | +0.61 | **+0.61 (max X)** | **+X** | **Inverted** (`Sword_Tip` on pommel end) |
| 6612 | 2H sword | −0.29 … 0.66 | −0.29 | +0.66 | +0.66 | +X | Inverted |
| 6613 | axe | −0.12 … 0.48 | +0.48 | −0.12 | −0.12 (head) | −X | Swapped vs taper |
| 6614 | mace | −0.23 … 0.50 | +0.50 | −0.23 | −0.23 | −X | Swapped |
| 6615 | hammer | −0.26 … 0.59 | +0.59 | −0.26 | −0.26 | −X | Swapped |
| 6616 | staff | −0.37 … 0.79 | +0.79 | −0.37 | −0.37 | −X | Swapped |
| 6617 | dagger | −0.16 … 0.39 | +0.39 | −0.16 | +0.39 | +X | Matches |
| 6618 | fist (Y) | Y −0.12 … 0.07 | Y +0.07 | Y −0.12 | sockets | +Y | Use sockets (Y taper unreliable) |
| 6619 | bow | −0.55 … 0.50 | +0.50 | −0.55 | sockets (symmetric) | +X | Use sockets |
| 6620 | dual sword | −0.19 … 0.62 | +0.62 | −0.19 | +0.62 | +X | Matches |
| 6621 | pole | −0.35 … 0.80 | +0.80 | −0.35 | +0.80 | +X | Matches |

See `weapon-socket-origin-3021.md` for export provenance. JSON: `/opt/cursor/artifacts/hero-weapon-geometry-verify.json`.