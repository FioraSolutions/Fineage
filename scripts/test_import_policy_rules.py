#!/usr/bin/env python3
"""Rule resolution shared by the Editor postprocessor and this checker (#2211).

The two sides read the same ``asset-import-rules.json``. These tests pin the cases where they used to
disagree: an audio rule that only declares path globs, a rule that declares filenameGlobs only, the
plugin scope exclusion, and the blocks a texture rule does not own.
"""

from __future__ import annotations

import sys
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import (  # noqa: E402
    apply_texture_meta,
    build_audio_expectation,
    build_texture_expectation,
    in_texture_scope,
    load_rules,
    mesh_readable_expectation,
    resolve_audio_rule,
    resolve_texture_rule,
    texture_meta_matches,
)

L2_UNITY = _REPO / "l2-unity"


def test_audio_rule_by_path_glob() -> None:
    """ItemSound is a pathGlobs-only rule: it must not fall through to audio-default.

    C# ran audio-default here because JsonUtility gave every rule its own durationOverrides, so a
    3.95 s clip became CompressedInMemory 0.65 instead of DecompressOnLoad 1.0.
    """
    rules = load_rules()
    asset = "Assets/Resources/Data/Sounds/ItemSound/sys_battle_start.wav"
    rule = resolve_audio_rule(asset, rules)
    assert rule["id"] == "audio-sfx-short", rule["id"]
    expectation = build_audio_expectation(asset, rules, L2_UNITY / asset)
    assert expectation.load_type == 0, expectation.load_type  # DecompressOnLoad
    assert abs(expectation.quality - 1.0) < 1e-6, expectation.quality
    assert expectation.force_to_mono is False


def test_audio_3d_positional_force_mono() -> None:
    rules = load_rules()
    asset = "Assets/Resources/Data/Sounds/MonSound/antaras/antaras_earthquake.wav"
    rule = resolve_audio_rule(asset, rules)
    assert rule["id"] == "audio-3d-positional", rule["id"]
    expectation = build_audio_expectation(asset, rules, L2_UNITY / asset)
    assert expectation.force_to_mono is True


def test_embedded_mesh_solid_collider_readable_off() -> None:
    from embedded_mesh_readable import embedded_mesh_readable_expectation

    rules = load_rules()
    asset = "Assets/Resources/Data/Meta/StaticMeshSolidColliders/example_solid.asset"
    exp = embedded_mesh_readable_expectation(asset, rules)
    assert exp is not None and exp.readable is False


def test_mesh_readable_allowlist_quest_mark() -> None:
    rules = load_rules()
    asset = "Assets/Resources/Data/StaticMeshes/LineageDecos/e_mark_m00.fbx"
    exp = mesh_readable_expectation(asset, rules)
    assert exp is not None and exp.readable is True
    assert "QuestMark" in (exp.allow_reason or "")


def test_mesh_readable_default_off_for_props() -> None:
    rules = load_rules()
    asset = "Assets/Resources/Data/StaticMeshes/L2fortress_01_S/fort01_engin.fbx"
    exp = mesh_readable_expectation(asset, rules)
    assert exp is not None and exp.readable is False


def test_mesh_readable_village_allowlist() -> None:
    rules = load_rules()
    asset = "Assets/Resources/Data/StaticMeshes/GL_CV_S/GL_C_H03.fbx"
    exp = mesh_readable_expectation(asset, rules)
    assert exp is not None and exp.readable is True


def test_mesh_readable_sky_cloud_allowlist() -> None:
    rules = load_rules()
    for name in ("L2sky_sp01.fbx", "L2sky_sp02.fbx"):
        asset = f"Assets/Resources/Data/StaticMeshes/L2Sky_S/{name}"
        exp = mesh_readable_expectation(asset, rules)
        assert exp is not None and exp.readable is True, asset
        assert "L2CloudSimple" in (exp.allow_reason or ""), exp.allow_reason


def test_audio_rule_by_filename_glob() -> None:
    """frintessa_* / crystal_* under Sounds/** must reach audio-streaming-long, not audio-default."""
    rules = load_rules()
    asset = "Assets/Resources/Data/Sounds/MonSound/boss_fin/frintessa_damage2.wav"
    rule = resolve_audio_rule(asset, rules)
    assert rule["id"] == "audio-streaming-long", rule["id"]
    expectation = build_audio_expectation(asset, rules, L2_UNITY / asset)
    assert expectation.load_type == 2, expectation.load_type  # Streaming
    assert abs(expectation.quality - 0.7) < 1e-6, expectation.quality


def test_audio_duration_overrides_only_where_declared() -> None:
    """Rules without durationOverrides must not inherit audio-default thresholds."""
    rules = load_rules()
    short = "Assets/Resources/Data/Sounds/ItemSound/sys_battle_start.wav"
    ambient = "Assets/Resources/Data/Sounds/AmbSound/Abandoned_Camp/ac_percussion_01.wav"
    default_probe = "Assets/Resources/Data/Sounds/_only_default_rule/foo.wav"
    assert resolve_audio_rule(short, rules)["id"] == "audio-sfx-short"
    assert resolve_audio_rule(ambient, rules)["id"] == "audio-ambient"
    assert resolve_audio_rule(default_probe, rules)["id"] == "audio-default"
    assert "durationOverrides" not in resolve_audio_rule(short, rules)
    assert "durationOverrides" in resolve_audio_rule(ambient, rules)
    assert "durationOverrides" in resolve_audio_rule(default_probe, rules)


def test_audio_outside_sounds_has_an_explicit_rule() -> None:
    """intro.ogg is outside Sounds/**: it used to resolve to nothing and log an error."""
    rules = load_rules()
    rule = resolve_audio_rule("Assets/Resources/Data/Audio/intro.ogg", rules)
    assert rule["id"] == "audio-outside-sounds", rule["id"]


def test_editor_app_icon_resolves_before_world_default() -> None:
    """PlayerSettings default icon: lossless RGBA32, no streaming mipmaps — not world-default BC7."""
    rules = load_rules()
    asset = "Assets/Editor/Icons/fineage-app-icon.png"
    rule = resolve_texture_rule(asset, rules)
    assert rule is not None and rule["id"] == "editor-app-icon", rule
    icon_path = L2_UNITY / asset
    if not icon_path.is_file():
        return
    expectation = build_texture_expectation(asset, rules, icon_path)
    assert expectation is not None
    assert expectation.rule_id == "editor-app-icon"
    assert expectation.streaming_mipmaps is False
    assert expectation.platforms["Standalone"]["format"] == "RGBA32"
    meta_path = icon_path.with_suffix(icon_path.suffix + ".meta")
    text = meta_path.read_text(encoding="utf-8")
    fixed = apply_texture_meta(text, expectation)
    assert texture_meta_matches(fixed, expectation)


def test_plugin_textures_are_outside_the_scope() -> None:
    """Vendor plugins keep their own metas: scope excludes them in one shared key."""
    assert not in_texture_scope("Assets/Plugins/FMOD/images/AddIcon.png")
    assert not in_texture_scope("Assets/Plugins/Simple Water Shader/WaterSurface_atlas.tif")
    assert in_texture_scope("Assets/Resources/Data/UI/Assets/Button/Next.png")
    assert in_texture_scope("Assets/Resources/Data/Textures/T_23_11/SCS03.png")


def test_texture_rule_keeps_blocks_it_does_not_own() -> None:
    """A rule rewrites only its own platforms; Default/Server/WebGL blocks stay byte-identical."""
    asset = "Assets/Resources/Data/Textures/T_sland/SL_G2_upscaled.png"
    meta_path = L2_UNITY / (asset + ".meta")
    if not meta_path.is_file():
        return
    text = meta_path.read_text(encoding="utf-8")
    expectation = build_texture_expectation(asset, load_rules(), L2_UNITY / asset)
    assert expectation is not None
    rewritten = apply_texture_meta(text, expectation)
    import re

    before = re.findall(r"buildTarget: (\w+)", text)
    after = re.findall(r"buildTarget: (\w+)", rewritten)
    assert sorted(before) == sorted(after), (before, after)
    # Idempotent: a second pass changes nothing.
    assert apply_texture_meta(rewritten, expectation) == rewritten


def main() -> int:
    failures = 0
    for name, fn in sorted(globals().items()):
        if not name.startswith("test_") or not callable(fn):
            continue
        try:
            fn()
            print(f"ok   {name}")
        except AssertionError as exc:
            failures += 1
            print(f"FAIL {name}: {exc}")
    print(f"\n{len([n for n in globals() if n.startswith('test_')]) - failures} passed, {failures} failed")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
