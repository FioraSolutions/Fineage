#!/usr/bin/env python3
"""The source-alpha detector, and its agreement with the Unity Editor implementation (#2211).

``scripts/lib/asset_import_policy.py`` (CI checker) and
``l2-unity/Assets/Editor/ImportPolicy/SourceAlpha.cs`` (rule selection) claim the same answer for the
same file. They are two languages, so the only way they stay honest is a shared fixture set that both
sides test against.

The fixtures are real files in the repository, not synthetic bytes: a synthetic file proves the decoder
works on what we invented, which is exactly what #2211 got wrong.
"""

from __future__ import annotations

import sys
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import L2_UNITY, resolve_texture_rule, load_rules, source_has_alpha  # noqa: E402

# (path, expected) — the shared fixture set. The C# side
# (SourceAlphaEditModeTests.cs) reads the same paths and asserts the same answers.
#
#   FDwarf_m005_t06_g.png        RGBA (colorType 6) with every alpha texel at 255: HAS an alpha
#                                channel, does NOT use it. The header lies; the texels do not.
#   FDarkElf_m010_t1005_b.png    palette (colorType 3) whose transparency is a tRNS chunk the header
#                                never mentions: no alpha channel in the header, real transparency.
#   AddIcon.png                  RGBA with real transparency.
#   SelectedAlt.png              RGB (colorType 2), no alpha at all.
ALPHA_FIXTURES: tuple[tuple[str, bool], ...] = (
    ("Assets/Resources/Data/SysTextures/FDwarf/FDwarf_m005_t06_g.png", False),
    ("Assets/Resources/Data/SysTextures/FDarkElf/FDarkElf_m010_t1005_b.png", True),
    ("Assets/Plugins/FMOD/images/AddIcon.png", True),
    ("Assets/Plugins/FMOD/images/SelectedAlt.png", False),
    # A 4-sample TIFF whose ExtraSamples tag says 0 (unspecified): the channel exists, it is not alpha.
    ("Assets/Plugins/Simple Water Shader/WaterSurface_atlas.tif", False),
)


def test_fixtures_exist() -> None:
    for rel, _ in ALPHA_FIXTURES:
        assert (L2_UNITY / rel).is_file(), f"fixture missing: {rel}"


def test_header_only_detector_would_fail_the_fixtures() -> None:
    """The old rule (colorType in (4, 6)) disagrees with the fixtures — this is the bug, pinned."""
    for rel, expected in ALPHA_FIXTURES:
        data = (L2_UNITY / rel).read_bytes()
        header_answer = data[25] in (4, 6)
        if header_answer != expected:
            return
    raise AssertionError("no fixture distinguishes the header rule from the truth; the set is too weak")


def test_detector_matches_fixtures() -> None:
    for rel, expected in ALPHA_FIXTURES:
        assert source_has_alpha(L2_UNITY / rel) is expected, rel


def test_rule_selection_uses_the_detector() -> None:
    """The fixture that fooled the header now resolves to the character rule, and vice versa."""
    rules = load_rules()
    opaque_rgba = "Assets/Resources/Data/SysTextures/FDwarf/FDwarf_m005_t06_g.png"
    palette_trns = "Assets/Resources/Data/SysTextures/FDarkElf/FDarkElf_m010_t1005_b.png"

    assert resolve_texture_rule(opaque_rgba, rules, L2_UNITY / opaque_rgba)["id"] == "world-character"
    assert resolve_texture_rule(palette_trns, rules, L2_UNITY / palette_trns)["id"] == "world-alpha-cutout"


def test_audio_duration_matches_the_editor_for_skill_sound() -> None:
    """The Editor used to answer -1 for some encodings, so a ~4.5 s clip took the short override (#2211).

    Both sides now decode the same way; this pins the committed agility_cast.wav so a regression fails
    here first.
    """
    from asset_import_policy import audio_duration_seconds

    clip = "Assets/Resources/Data/Sounds/SkillSound/agility_cast.wav"
    duration = audio_duration_seconds(L2_UNITY / clip)
    assert duration is not None
    # 4.49 s: above the 3 s in-memory threshold, below the 30 s streaming one.
    assert 4.0 < duration < 5.0, duration


def test_missing_source_is_an_error_not_false() -> None:
    """A missing file must fail naming the path, never answer "no alpha"."""
    missing = L2_UNITY / "Assets/Resources/Data/SysTextures/__missing_fixture__.png"
    try:
        source_has_alpha(missing)
    except FileNotFoundError as exc:
        assert "__missing_fixture__" in str(exc)
        return
    raise AssertionError("a missing texture must raise, not return False")


if __name__ == "__main__":
    test_fixtures_exist()
    test_header_only_detector_would_fail_the_fixtures()
    test_detector_matches_fixtures()
    test_rule_selection_uses_the_detector()
    test_audio_duration_matches_the_editor_for_skill_sound()
    test_missing_source_is_an_error_not_false()
    print("ok: source alpha fixtures")