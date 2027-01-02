#!/usr/bin/env python3
"""Unit tests for TextureImporter platformSettings rewriting (CI)."""

from __future__ import annotations

import sys
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import (  # noqa: E402
    TextureExpectation,
    _parse_platform_blocks,
    _replace_platform_settings,
    apply_texture_meta,
    prior_audio_meta_guid,
    read_texture_meta_values,
    texture_meta_matches,
    write_audio_meta_preserving_guid,
)


def _sample_expectation() -> TextureExpectation:
    platforms = {
        "Standalone": {
            "name": "Standalone",
            "overridden": True,
            "format": "DXT5",
            "compression": "Compressed",
            "maxTextureSize": 2048,
        },
        "Android": {
            "name": "Android",
            "overridden": True,
            "format": "ETC2_RGBA8",
            "compression": "Compressed",
            "maxTextureSize": 2048,
        },
        "iPhone": {
            "name": "iPhone",
            "overridden": True,
            "format": "ASTC_4x4",
            "compression": "Compressed",
            "maxTextureSize": 2048,
        },
    }
    return TextureExpectation(
        rule_id="world-alpha-cutout",
        readable=False,
        mipmaps=True,
        streaming_mipmaps=True,
        mip_maps_preserve_coverage=True,
        filter_mode=None,
        npot_scale=None,
        wrap_mode=None,
        platforms=platforms,
    )


def _minimal_meta(platform_settings_body: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        "guid: deadbeefdeadbeefdeadbeefdeadbeef\n"
        "TextureImporter:\n"
        "  mipmaps:\n"
        "    enableMipMap: 0\n"
        "    mipMapsPreserveCoverage: 0\n"
        "  isReadable: 1\n"
        "  streamingMipmaps: 0\n"
        f"  platformSettings:{platform_settings_body}\n"
        "  spriteSheet:\n"
        "    sprites: []\n"
    )


def test_empty_platform_settings_list_replaced() -> None:
    meta = _minimal_meta(" []\n")
    expectation = _sample_expectation()
    updated = apply_texture_meta(meta, expectation)
    assert "platformSettings: []" not in updated
    blocks = _parse_platform_blocks(updated)
    assert set(blocks.keys()) == {"Standalone", "Android", "iPhone"}
    assert texture_meta_matches(updated, expectation)


def test_ios_alias_matches_iphone_rule() -> None:
    meta = _minimal_meta("\n")
    expectation = _sample_expectation()
    meta = apply_texture_meta(meta, expectation)
    meta = meta.replace("buildTarget: iPhone", "buildTarget: iOS", 1)
    assert texture_meta_matches(meta, expectation)
    current = read_texture_meta_values(meta)
    assert "iOS" in current["platforms"]


def test_alpha_ref_zero_never_preserves_mip_coverage() -> None:
    from asset_import_policy import degenerate_mip_coverage, mip_alpha_reference
    base = "TextureImporter:\n  mipmaps:\n    enableMipMap: 1\n    mipMapsPreserveCoverage: {cov}\n    alphaTestReferenceValue: {ref}\n"
    assert degenerate_mip_coverage(base.format(cov=1, ref=0))
    assert not degenerate_mip_coverage(base.format(cov=0, ref=0))
    assert not degenerate_mip_coverage(base.format(cov=1, ref=0.003921569))
    assert mip_alpha_reference(base.format(cov=1, ref=0.5)) == 0.5


def _platform_block(target: str, texture_format: int) -> str:
    return (
        "  - serializedVersion: 4\n"
        f"    buildTarget: {target}\n"
        "    maxTextureSize: 2048\n"
        "    resizeAlgorithm: 0\n"
        f"    textureFormat: {texture_format}\n"
        "    textureCompression: 1\n"
        "    compressionQuality: 50\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        "    overridden: 1\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
    )


def test_duplicate_platform_block_reads_the_first_one() -> None:
    """A meta may list the same buildTarget twice; the importer reads the first entry.

    Unity 6000 preserves both entries when it reserializes a file that already carried a plain and an
    overridden Standalone block (3179 metas). The checker used to keep the *last* one, so it read a
    stale duplicate and reported drift on a meta the importer had just written (SL_G2_upscaled.png,
    #2211). Both directions are pinned: a stale trailing copy must not mask drift, and a stale leading
    copy must not be hidden by a correct duplicate behind it.
    """
    expectation = _sample_expectation()  # Android expects ETC2_RGBA8 = 47
    stale = _platform_block("Android", 25)  # BC7, a value the rule never asks for
    applied = apply_texture_meta(_minimal_meta("\n"), expectation)

    # Unity's case: the correct block first, a stale duplicate left behind it.
    trailing = applied.replace("  spriteSheet:", stale + "  spriteSheet:", 1)
    assert trailing.count("buildTarget: Android") == 2
    assert read_texture_meta_values(trailing)["platforms"]["Android"]["textureFormat"] == 47
    assert texture_meta_matches(trailing, expectation), "a stale trailing duplicate must not mask the first block"

    # The inverse: a stale block ahead of the correct one is drift, not something to average away.
    leading = applied.replace("  platformSettings:\n", "  platformSettings:\n" + stale, 1)
    assert leading.count("buildTarget: Android") == 2
    assert read_texture_meta_values(leading)["platforms"]["Android"]["textureFormat"] == 25
    assert not texture_meta_matches(leading, expectation)


def test_audio_extension_change_preserves_meta_guid(tmp_root: Path | None = None) -> None:
    import tempfile

    root = tmp_root or Path(tempfile.mkdtemp())
    clip = root / "agility_cast.ogg"
    clip.write_bytes(b"ogg")
    ogg_meta = clip.with_suffix(".ogg.meta")
    ogg_meta.write_text(
        "fileFormatVersion: 2\n"
        "guid: aa11bb22cc33dd44ee55ff6677889900\n"
        "AudioImporter:\n  forceToMono: 0\n",
        encoding="utf-8",
    )
    wav = root / "agility_cast.wav"
    wav.write_bytes(b"wav")
    template = "fileFormatVersion: 2\nguid: {guid}\nAudioImporter:\n"
    write_audio_meta_preserving_guid(wav, default_template=template)
    assert prior_audio_meta_guid(wav) == "aa11bb22cc33dd44ee55ff6677889900"
    wav_meta = wav.with_suffix(".wav.meta")
    assert wav_meta.read_text(encoding="utf-8").startswith("fileFormatVersion: 2\nguid: aa11bb22cc33dd44ee55ff6677889900")


def main() -> int:
    test_alpha_ref_zero_never_preserves_mip_coverage()
    test_duplicate_platform_block_reads_the_first_one()
    test_empty_platform_settings_list_replaced()
    test_ios_alias_matches_iphone_rule()
    test_audio_extension_change_preserves_meta_guid()
    print("asset_import_policy meta tests OK")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())