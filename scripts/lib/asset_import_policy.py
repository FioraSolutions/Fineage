"""Shared texture/audio import policy for l2-unity (.meta YAML + rules JSON)."""

from __future__ import annotations

import fnmatch
import json
import re
import struct
import subprocess
import uuid
import zlib
from dataclasses import dataclass
from pathlib import Path
from typing import Any

REPO_ROOT = Path(__file__).resolve().parents[2]
L2_UNITY = REPO_ROOT / "l2-unity"
RULES_PATH = L2_UNITY / "ImportPolicy" / "asset-import-rules.json"

TEXTURE_EXTENSIONS = {".png", ".jpg", ".jpeg", ".tga", ".psd", ".bmp", ".exr", ".gif", ".tif", ".tiff"}
AUDIO_EXTENSIONS = {".wav", ".ogg", ".mp3", ".aiff", ".aif"}
MODEL_EXTENSIONS = {".fbx", ".obj", ".dae", ".3ds", ".blend"}

MESH_READABLE_YAML_INDENT = "    "

TEXTURE_FORMAT_ID: dict[str, int] = {
    "RGBA32": 4,
    "DXT1": 10,
    "DXT5": 12,
    "BC4": 26,
    "BC5": 27,
    "BC6H": 24,
    "BC7": 25,
    "ASTC_4x4": 48,
    "ASTC_5x5": 49,
    "ASTC_6x6": 50,
    "ASTC_8x8": 51,
    "ETC2_RGBA8": 47,
}

TEXTURE_COMPRESSION_ID: dict[str, int] = {
    "Uncompressed": 0,
    "Compressed": 1,
    "CompressedHQ": 2,
}

FILTER_MODE_ID = {"Point": 0, "Bilinear": 1, "Trilinear": 2}
WRAP_MODE_ID = {"Repeat": 0, "Clamp": 1, "Mirror": 2, "MirrorOnce": 3}
NPOT_SCALE_ID = {"None": 0, "ToNearest": 1, "ToLarger": 2, "ToSmaller": 3}

AUDIO_LOAD_TYPE_ID = {
    "DecompressOnLoad": 0,
    "CompressedInMemory": 1,
    "Streaming": 2,
}

AUDIO_COMPRESSION_ID = {
    "PCM": 0,
    "Vorbis": 1,
    "ADPCM": 2,
}

# Unity YAML uses buildTarget iOS; rules JSON and the TextureImporter API use iPhone.
TEXTURE_PLATFORM_ALIASES: dict[str, tuple[str, ...]] = {
    "iPhone": ("iOS",),
    "iOS": ("iPhone",),
}


def texture_platform_aliases(canonical: str) -> tuple[str, ...]:
    return (canonical,) + TEXTURE_PLATFORM_ALIASES.get(canonical, ())


@dataclass(frozen=True)
class TextureExpectation:
    rule_id: str
    readable: bool
    mipmaps: bool
    streaming_mipmaps: bool
    mip_maps_preserve_coverage: bool
    filter_mode: int | None
    npot_scale: int | None
    wrap_mode: int | None
    platforms: dict[str, dict[str, Any]]


@dataclass(frozen=True)
class AudioExpectation:
    rule_id: str
    load_type: int
    quality: float
    compression_format: int
    load_in_background: bool
    force_to_mono: bool = False
    preload_audio_data: bool = False


@dataclass(frozen=True)
class MeshReadableExpectation:
    readable: bool
    allow_reason: str | None


def load_rules() -> dict[str, Any]:
    with RULES_PATH.open(encoding="utf-8") as handle:
        return json.load(handle)


def posix_path(path: Path) -> str:
    rel = path.relative_to(L2_UNITY).as_posix()
    if rel.endswith(".meta"):
        rel = rel[: -len(".meta")]
    return rel


def match_globs(
    asset_path: str,
    path_globs: list[str],
    filename_globs: list[str] | None,
    exclude_path_globs: list[str] | None = None,
) -> bool:
    if not any(fnmatch.fnmatch(asset_path, pattern) for pattern in path_globs):
        return False
    if exclude_path_globs and any(fnmatch.fnmatch(asset_path, pattern) for pattern in exclude_path_globs):
        return False
    if filename_globs:
        name = asset_path.rsplit("/", 1)[-1]
        if not any(fnmatch.fnmatch(name, pattern) for pattern in filename_globs):
            return False
    return True


def source_has_alpha(asset_path: Path) -> bool:
    """True when the texture has at least one texel whose alpha is below 255.

    Shares its rules with ``SourceAlpha.HasTransparentTexel`` in the Editor
    (l2-unity/Assets/Editor/ImportPolicy/SourceAlpha.cs): the color type in the header is
    not the answer (#2211). ``colorType 6`` means the file *has* an alpha channel, not that
    it *uses* it, and a palette ``colorType 3`` file keeps its transparency in a ``tRNS``
    chunk the header never mentions. Decoding the texels is what makes the CI checker and
    the importer agree.
    """
    if not asset_path.is_file():
        raise FileNotFoundError(f"source alpha: texture source is missing: {asset_path}")
    ext = asset_path.suffix.lower()
    if ext == ".png":
        return _png_has_transparent_texel(asset_path.read_bytes(), asset_path)
    if ext == ".tga":
        return _tga_has_transparent_texel(asset_path.read_bytes(), asset_path)
    if ext == ".bmp":
        return _bmp_has_transparent_texel(asset_path.read_bytes(), asset_path)
    if ext in (".tif", ".tiff"):
        return _tiff_has_transparent_texel(asset_path.read_bytes(), asset_path)
    # A format the project does not author (raw, dds, psd, ...) has no alpha we can read, and the
    # importer treats it as opaque; saying so is not a guess.
    return False


OPAQUE_ALPHA = 255


def _png_has_transparent_texel(data: bytes, path: Path) -> bool:
    if len(data) < 33 or data[0] != 0x89 or data[1:4] != b"PNG":
        raise ValueError(f"source alpha: not a PNG: {path}")
    pos = 8
    idat = b""
    width = height = bit_depth = color_type = None
    interlace = 0
    trns = None
    while pos + 8 <= len(data):
        length = int.from_bytes(data[pos:pos + 4], "big")
        chunk_type = data[pos + 4:pos + 8]
        body = data[pos + 8:pos + 8 + length]
        if len(body) < length:
            raise ValueError(f"source alpha: truncated PNG chunk {chunk_type!r}: {path}")
        if chunk_type == b"IHDR":
            width, height, bit_depth, color_type, _, _, interlace = struct.unpack(">IIBBBBB", body[:13])
        elif chunk_type == b"IDAT":
            idat += body
        elif chunk_type == b"tRNS":
            trns = body
        elif chunk_type == b"IEND":
            break
        pos += 12 + length

    if not width or not height or color_type is None:
        raise ValueError(f"source alpha: PNG has no usable IHDR: {path}")
    if interlace:
        raise ValueError(f"source alpha: interlaced PNG unsupported: {path}")

    # Palette and grey/RGB transparency live in tRNS, which the header never mentions.
    if color_type == 3:
        return trns is not None and any(value < OPAQUE_ALPHA for value in trns)
    if color_type == 0 and trns is not None and len(trns) >= 2:
        return int.from_bytes(trns[0:2], "big") < OPAQUE_ALPHA
    if color_type == 2 and trns is not None and len(trns) >= 6:
        scale = (1 << bit_depth) - 1
        return any(int.from_bytes(trns[i:i + 2], "big") < scale for i in (0, 2, 4))
    if color_type in (0, 2):
        return False
    if color_type not in (4, 6):
        raise ValueError(f"source alpha: unsupported PNG colorType {color_type}: {path}")

    channels = 4 if color_type == 6 else 2
    bits_per_pixel = channels * bit_depth
    stride = (width * bits_per_pixel + 7) // 8
    raw = zlib.decompress(idat)
    alpha_low = (channels - 1) * bit_depth
    bpp = max(1, bits_per_pixel // 8)
    previous = bytearray(stride)
    cursor = 0
    for _ in range(height):
        if cursor + 1 + stride > len(raw):
            raise ValueError(f"source alpha: PNG pixel data ended early: {path}")
        filter_type = raw[cursor]
        cursor += 1
        line = bytearray(raw[cursor:cursor + stride])
        cursor += stride
        if filter_type:
            for i in range(stride):
                left = line[i - bpp] if i >= bpp else 0
                up = previous[i]
                up_left = previous[i - bpp] if i >= bpp else 0
                if filter_type == 1:
                    line[i] = (line[i] + left) & 255
                elif filter_type == 2:
                    line[i] = (line[i] + up) & 255
                elif filter_type == 3:
                    line[i] = (line[i] + ((left + up) >> 1)) & 255
                elif filter_type == 4:
                    estimate = left + up - up_left
                    pa, pb, pc = abs(estimate - left), abs(estimate - up), abs(estimate - up_left)
                    predictor = left if pa <= pb and pa <= pc else (up if pb <= pc else up_left)
                    line[i] = (line[i] + predictor) & 255
                else:
                    raise ValueError(f"source alpha: unknown PNG filter {filter_type}: {path}")
        if _png_scanline_transparent(line, width, channels, bit_depth, alpha_low):
            return True
        previous = line
    return False


def _png_scanline_transparent(line: bytearray, width: int, channels: int, bit_depth: int, alpha_low: int) -> bool:
    if bit_depth == 8:
        return any(line[x * channels + channels - 1] < OPAQUE_ALPHA for x in range(width))
    if bit_depth == 16:
        bpp = channels * 2
        return any(int.from_bytes(line[x * bpp + (channels - 1) * 2:x * bpp + channels * 2], "big") < OPAQUE_ALPHA
                   for x in range(width))
    bits_per_pixel = channels * bit_depth
    mask = (1 << bit_depth) - 1
    for x in range(width):
        bit = x * bits_per_pixel + alpha_low
        byte_index = bit // 8
        shift = 8 - (bit + bit_depth - byte_index * 8)
        value = (line[byte_index] >> shift) & mask
        scaled = value * 255 if bit_depth == 1 else (value * 255) // mask
        if scaled < OPAQUE_ALPHA:
            return True
    return False


def _tga_has_transparent_texel(data: bytes, path: Path) -> bool:
    if len(data) < 18:
        raise ValueError(f"source alpha: truncated TGA: {path}")
    id_length = data[0]
    color_map_type = data[1]
    image_type = data[2]
    color_map_length = data[5] | (data[6] << 8)
    color_map_entry_bits = data[7]
    width = data[12] | (data[13] << 8)
    height = data[14] | (data[15] << 8)
    depth = data[16]

    stores_alpha = depth == 32
    if image_type in (1, 9) and color_map_type != 0 and color_map_entry_bits == 32:
        stores_alpha = True
    if not stores_alpha:
        if image_type in (1, 2, 3, 9, 10, 11):
            return False
        raise ValueError(f"source alpha: unsupported TGA imageType {image_type}: {path}")

    offset = 18 + id_length
    if color_map_type:
        offset += color_map_length * ((color_map_entry_bits + 7) // 8)
    pixel_stride = depth // 8
    pixels = width * height
    if pixels <= 0 or pixel_stride < 4:
        raise ValueError(f"source alpha: unusable TGA header: {path}")
    alpha_offset = pixel_stride - 1

    if image_type in (2, 3):
        if offset + pixels * pixel_stride > len(data):
            raise ValueError(f"source alpha: truncated TGA pixels: {path}")
        return any(data[offset + x * pixel_stride + alpha_offset] < OPAQUE_ALPHA for x in range(pixels))

    cursor, produced = offset, 0
    while produced < pixels:
        if cursor >= len(data):
            raise ValueError(f"source alpha: truncated TGA run: {path}")
        header = data[cursor]
        cursor += 1
        run = (header & 0x7F) + 1
        if produced + run > pixels:
            raise ValueError(f"source alpha: TGA run overruns the image: {path}")
        if header & 0x80:
            if cursor + pixel_stride > len(data):
                raise ValueError(f"source alpha: truncated TGA pixel: {path}")
            if data[cursor + alpha_offset] < OPAQUE_ALPHA:
                return True
            cursor += pixel_stride
        else:
            if cursor + run * pixel_stride > len(data):
                raise ValueError(f"source alpha: truncated TGA pixels: {path}")
            if any(data[cursor + x * pixel_stride + alpha_offset] < OPAQUE_ALPHA for x in range(run)):
                return True
            cursor += run * pixel_stride
        produced += run
    return False


def _tiff_has_transparent_texel(data: bytes, path: Path) -> bool:
    """TIFF alpha lives in the ExtraSamples tag: 1/2 mean (un)associated alpha, 0 means unspecified.

    Both .tif files in the project are 4-sample with ExtraSamples 0, so the fourth sample carries no
    transparency; saying "TIFF is unsupported" left C# and this checker answering differently.
    """
    if len(data) < 8:
        raise ValueError(f"source alpha: truncated TIFF: {path}")
    if data[0:2] == b"II":
        little = True
    elif data[0:2] == b"MM":
        little = False
    else:
        raise ValueError(f"source alpha: not a TIFF: {path}")
    byte_order = "<" if little else ">"
    if struct.unpack(byte_order + "H", data[2:4])[0] != 42:
        raise ValueError(f"source alpha: unsupported TIFF magic: {path}")
    ifd = struct.unpack(byte_order + "I", data[4:8])[0]
    if ifd + 2 > len(data):
        raise ValueError(f"source alpha: TIFF IFD out of range: {path}")
    entries = struct.unpack(byte_order + "H", data[ifd:ifd + 2])[0]
    for index in range(entries):
        entry = ifd + 2 + index * 12
        if entry + 12 > len(data):
            raise ValueError(f"source alpha: truncated TIFF tag: {path}")
        tag, field_type, count = struct.unpack(byte_order + "HHI", data[entry:entry + 8])
        if tag != 338:
            continue
        if field_type != 3:
            raise ValueError(f"source alpha: unsupported TIFF ExtraSamples type {field_type}: {path}")
        if count == 1:
            values = [struct.unpack(byte_order + "H", data[entry + 8:entry + 10])[0]]
        else:
            offset = struct.unpack(byte_order + "I", data[entry + 8:entry + 12])[0]
            values = [
                struct.unpack(byte_order + "H", data[offset + v * 2:offset + v * 2 + 2])[0]
                for v in range(count)
            ]
        return any(value in (1, 2) for value in values)
    return False


def _bmp_has_transparent_texel(data: bytes, path: Path) -> bool:
    if len(data) < 54 or data[0:2] != b"BM":
        raise ValueError(f"source alpha: not a BMP: {path}")
    pixel_offset = int.from_bytes(data[10:14], "little")
    header_size = int.from_bytes(data[14:18], "little")
    # V4 (108) / V5 (124) can mask a channel as alpha; the 40-byte header has none.
    if header_size < 108:
        return False
    alpha_mask = int.from_bytes(data[66:70], "little")
    if alpha_mask == 0:
        return False
    width = int.from_bytes(data[18:22], "little")
    height = abs(int.from_bytes(data[22:26], "little"))
    bits_per_pixel = data[28]
    if width <= 0 or height <= 0 or bits_per_pixel < 32:
        return False
    shift = 0
    while shift < 32 and not (alpha_mask >> shift) & 1:
        shift += 1
    alpha_max = alpha_mask >> shift
    stride = ((width * bits_per_pixel) + 31) // 32 * 4
    pixel_stride = bits_per_pixel // 8
    for y in range(height):
        row = pixel_offset + y * stride
        if row + width * pixel_stride > len(data):
            break
        for x in range(width):
            pixel = int.from_bytes(data[row + x * pixel_stride:row + x * pixel_stride + 4], "little")
            alpha = (pixel & alpha_mask) >> shift
            if alpha_max and alpha * 255 // alpha_max < OPAQUE_ALPHA:
                return True
    return False


def resolve_texture_rule(asset_path: str, rules: dict[str, Any], source_path: Path | None = None) -> dict[str, Any] | None:
    for rule in rules["textureRules"]:
        if not match_globs(
            asset_path,
            rule["pathGlobs"],
            rule.get("filenameGlobs"),
            rule.get("excludePathGlobs"),
        ):
            continue
        if rule.get("requiresSourceAlpha"):
            if source_path is None:
                source_path = L2_UNITY / asset_path
            if not source_has_alpha(source_path):
                continue
        return rule
    return None


_META_GUID_RE = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.MULTILINE)
_AUDIO_GUID_SIBLING_EXTENSIONS = (".wav", ".ogg")


def read_unity_meta_guid(meta_path: Path) -> str | None:
    if not meta_path.is_file():
        return None
    match = _META_GUID_RE.search(meta_path.read_text(encoding="utf-8"))
    return match.group(1) if match else None


def set_unity_meta_guid(meta_text: str, guid: str) -> str:
    if not _META_GUID_RE.search(meta_text):
        raise ValueError("meta text has no guid line")
    return _META_GUID_RE.sub(f"guid: {guid}", meta_text, count=1)


def prior_audio_meta_guid(audio_path: Path) -> str | None:
    """GUID from another audio extension at the same Resources asset path."""
    for ext in _AUDIO_GUID_SIBLING_EXTENSIONS:
        sibling = audio_path.with_suffix(ext)
        if sibling == audio_path:
            continue
        guid = read_unity_meta_guid(sibling.with_suffix(sibling.suffix + ".meta"))
        if guid:
            return guid
    return None


def write_audio_meta_preserving_guid(audio_path: Path, *, default_template: str) -> None:
    """Create ``audio_path.meta`` without minting a new GUID when the extension changed."""
    meta_path = audio_path.with_suffix(audio_path.suffix + ".meta")
    if meta_path.is_file():
        return
    prior = prior_audio_meta_guid(audio_path)
    if prior:
        for ext in _AUDIO_GUID_SIBLING_EXTENSIONS:
            sibling = audio_path.with_suffix(ext)
            sibling_meta = sibling.with_suffix(sibling.suffix + ".meta")
            if sibling_meta.is_file() and read_unity_meta_guid(sibling_meta) == prior:
                meta_path.write_text(
                    set_unity_meta_guid(sibling_meta.read_text(encoding="utf-8"), prior),
                    encoding="utf-8",
                )
                return
    meta_path.write_text(default_template.format(guid=uuid.uuid4().hex), encoding="utf-8")


def resolve_audio_rule(asset_path: str, rules: dict[str, Any]) -> dict[str, Any]:
    for rule in rules["audioRules"]:
        if match_globs(
            asset_path,
            rule["pathGlobs"],
            rule.get("filenameGlobs"),
            rule.get("excludePathGlobs"),
        ):
            return rule
    raise ValueError(f"No audio import rule for asset: {asset_path}")


def _wav_duration_seconds(audio_path: Path) -> float | None:
    try:
        import wave

        with wave.open(str(audio_path), "rb") as handle:
            rate = handle.getframerate()
            frames = handle.getnframes()
            if rate <= 0:
                return None
            return frames / float(rate)
    except (wave.Error, OSError, ValueError):
        return None


def audio_duration_seconds(audio_path: Path) -> float | None:
    if not audio_path.is_file():
        return None
    ext = audio_path.suffix.lower()
    if ext == ".wav":
        duration = _wav_duration_seconds(audio_path)
        if duration is not None:
            return duration
    try:
        result = subprocess.run(
            [
                "ffprobe",
                "-v",
                "error",
                "-show_entries",
                "format=duration",
                "-of",
                "default=noprint_wrappers=1:nokey=1",
                str(audio_path),
            ],
            check=True,
            capture_output=True,
            text=True,
        )
        return float(result.stdout.strip())
    except (OSError, subprocess.CalledProcessError, ValueError):
        return None


def build_audio_expectation(asset_path: str, rules: dict[str, Any], audio_path: Path) -> AudioExpectation:
    rule = resolve_audio_rule(asset_path, rules)
    rule_id = rule["id"]
    load_name = rule["loadType"]
    quality = float(rule["quality"])
    compression = AUDIO_COMPRESSION_ID[rule["compressionFormat"]]
    load_bg = bool(rule.get("loadInBackground", False))

    overrides = rule.get("durationOverrides")
    if overrides:
        duration = audio_duration_seconds(audio_path)
        if duration is not None:
            stream_min = float(overrides["streamingMinSeconds"])
            mem_min = float(overrides["compressedInMemoryMinSeconds"])
            if duration >= stream_min:
                load_name = "Streaming"
                quality = float(overrides["streamingQuality"])
                load_bg = True
            elif duration >= mem_min:
                load_name = "CompressedInMemory"
                quality = float(overrides["compressedInMemoryQuality"])
                load_bg = False

    force_mono = bool(rule.get("forceToMono", False))

    return AudioExpectation(
        rule_id=rule_id,
        load_type=AUDIO_LOAD_TYPE_ID[load_name],
        quality=quality,
        compression_format=compression,
        load_in_background=load_bg,
        force_to_mono=force_mono,
    )


def build_texture_expectation(asset_path: str, rules: dict[str, Any], source_path: Path | None = None) -> TextureExpectation | None:
    if source_path is None:
        source_path = L2_UNITY / asset_path
    rule = resolve_texture_rule(asset_path, rules, source_path)
    if rule is None:
        return None
    return TextureExpectation(
        rule_id=rule["id"],
        readable=bool(rule["readable"]),
        mipmaps=bool(rule["mipmaps"]),
        streaming_mipmaps=bool(rule["streamingMipmaps"]),
        mip_maps_preserve_coverage=bool(rule.get("mipMapsPreserveCoverage", False)),
        filter_mode=FILTER_MODE_ID.get(rule["filterMode"]) if rule.get("filterMode") else None,
        npot_scale=NPOT_SCALE_ID.get(rule["npotScale"]) if rule.get("npotScale") else None,
        wrap_mode=WRAP_MODE_ID.get(rule["wrapMode"]) if rule.get("wrapMode") else None,
        platforms={entry["name"]: entry for entry in rule["platforms"]},
    )


def _set_yaml_scalar(text: str, key: str, value: int | float | str, parent_indent: str = "  ") -> str:
    pattern = re.compile(rf"^{re.escape(parent_indent)}{re.escape(key)}: .*$", re.MULTILINE)
    replacement = f"{parent_indent}{key}: {value}"
    if pattern.search(text):
        return pattern.sub(replacement, text, count=1)
    # Insert after TextureImporter: line when missing (rare).
    anchor = re.search(r"^TextureImporter:\s*$", text, re.MULTILINE)
    if anchor:
        idx = anchor.end()
        return text[:idx] + f"\n{replacement}" + text[idx:]
    return text


def _platform_settings_span(lines: list[str]) -> tuple[int, int] | None:
    """Return [start, end) line span covering platformSettings and its list items."""
    for i, line in enumerate(lines):
        if not line.startswith("  platformSettings:"):
            continue
        end = i + 1
        while end < len(lines):
            next_line = lines[end]
            if next_line.startswith("  -") or next_line.startswith("    "):
                end += 1
                continue
            break
        return (i, end)
    return None


def _parse_platform_blocks(text: str) -> dict[str, tuple[int, int]]:
    """Return buildTarget -> (start, end) line indexes of the block the importer actually uses.

    A meta may carry the same ``buildTarget`` twice: Unity 6000 preserves both entries when it
    reserializes a file that already had a plain and an overridden block, and only one of them is
    read. ``TextureImporter.GetPlatformTextureSettings`` returns the *first* matching entry, which is
    also the entry the Editor postprocessor writes through, so that is the authoritative block — the
    earlier ``blocks[target] = ...`` kept the last one instead and read a stale duplicate
    (SL_G2_upscaled.png: 3179 metas have a repeated Standalone block, #2211).
    """
    lines = text.splitlines(keepends=True)
    span = _platform_settings_span(lines)
    if span is None:
        return {}
    start_line, end_line = span
    blocks: dict[str, tuple[int, int]] = {}
    j = start_line + 1
    while j < end_line:
        if not lines[j].startswith("  - serializedVersion:"):
            j += 1
            continue
        start = j
        target: str | None = None
        j += 1
        while j < end_line and lines[j].startswith("    "):
            stripped = lines[j].strip()
            if stripped.startswith("buildTarget:"):
                target = stripped.split(":", 1)[1].strip()
            j += 1
        if target is not None:
            blocks.setdefault(target, (start, j))
    return blocks


def _platform_block_versions(text: str) -> dict[str, int]:
    """buildTarget -> the serializedVersion its block already carries (Default blocks say 3 sometimes)."""
    versions: dict[str, int] = {}
    for match in re.finditer(
        r"  - serializedVersion: (\d+)\n(?:    .*\n)*?    buildTarget: (\w+)\n", text
    ):
        versions[match.group(2)] = int(match.group(1))
    return versions


def _lookup_platform_settings(
    platforms: dict[str, dict[str, int]], canonical: str
) -> dict[str, int] | None:
    for name in texture_platform_aliases(canonical):
        plat = platforms.get(name)
        if plat is not None:
            return plat
    return None


def _render_platform_block(target: str, settings: dict[str, Any], serialized_version: int = 4) -> str:
    fmt = TEXTURE_FORMAT_ID[settings["format"]]
    compression = TEXTURE_COMPRESSION_ID[settings["compression"]]
    max_size = int(settings.get("maxTextureSize", 2048))
    overridden = 1 if settings.get("overridden", True) else 0
    return (
        f"  - serializedVersion: {serialized_version}\n"
        f"    buildTarget: {target}\n"
        f"    maxTextureSize: {max_size}\n"
        "    resizeAlgorithm: 0\n"
        f"    textureFormat: {fmt}\n"
        f"    textureCompression: {compression}\n"
        "    compressionQuality: 50\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        f"    overridden: {overridden}\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
    )


def _render_platform_settings(expectation: TextureExpectation) -> str:
    # Preserve a stable order so diffs stay predictable across platforms.
    order = ("Standalone", "Android", "iPhone")
    rendered: list[str] = ["  platformSettings:\n"]
    seen: set[str] = set()
    for target in order:
        settings = expectation.platforms.get(target)
        if settings is None:
            continue
        rendered.append(_render_platform_block(target, settings))
        seen.add(target)
    for target, settings in expectation.platforms.items():
        if target in seen:
            continue
        rendered.append(_render_platform_block(target, settings))
    if len(rendered) == 1:
        raise ValueError("texture rule has no platform entries")
    return "".join(rendered)


def _replace_platform_settings(text: str, expectation: TextureExpectation) -> str:
    """Rewrite only the blocks the rule declares; every other block stays exactly as it is.

    The section used to be re-rendered from the rule alone, so a texture that also carried
    DefaultTexturePlatform / Server / WebGL blocks lost them (SL_G2_upscaled.png, #2211).
    """
    lines = text.splitlines(keepends=True)
    span = _platform_settings_span(lines)
    if span is None:
        new_section = _render_platform_settings(expectation)
        insert_at = None
        for idx, line in enumerate(lines):
            if line.startswith("  spriteSheet:"):
                insert_at = idx
                break
        if insert_at is None:
            raise ValueError("TextureImporter platformSettings section not found")
        lines.insert(insert_at, new_section)
        return "".join(lines)

    start, end = span
    if lines[start].strip() == "platformSettings: []":
        lines[start:end] = [_render_platform_settings(expectation)]
        return "".join(lines)

    blocks = _parse_platform_blocks(text)
    versions = _platform_block_versions(text)
    replacements: list[tuple[int, int, str]] = []
    for target, settings in expectation.platforms.items():
        block = None
        matched_name = None
        for name in texture_platform_aliases(target):
            if name in blocks:
                block = blocks[name]
                matched_name = name
                break
        # Keep the buildTarget spelling the meta already uses: Unity 6000 writes iOS where the rule says
        # iPhone, and renaming it here would be drift the reserialize never asked for.
        rendered = _render_platform_block(
            matched_name or target, settings, versions.get(matched_name or target, 4)
        )
        if block is None:
            replacements.append((end, end, rendered))
            continue
        replacements.append((block[0], block[1], rendered))

    # Apply from the bottom so earlier line indexes stay valid.
    for block_start, block_end, rendered in sorted(replacements, reverse=True):
        lines[block_start:block_end] = [rendered]
    return "".join(lines)


def _platform_settings_need_rewrite(text: str, expectation: TextureExpectation) -> bool:
    if "platformSettings: []" in text:
        return True
    span = _platform_settings_span(text.splitlines(keepends=True))
    if span is None:
        return True
    current = read_texture_meta_values(text)
    for target, settings in expectation.platforms.items():
        plat = _lookup_platform_settings(current["platforms"], target)
        if plat is None:
            return True
        if plat["textureFormat"] != TEXTURE_FORMAT_ID[settings["format"]]:
            return True
        if plat["textureCompression"] != TEXTURE_COMPRESSION_ID[settings["compression"]]:
            return True
        if plat["maxTextureSize"] != int(settings.get("maxTextureSize", 2048)):
            return True
        if plat["overridden"] != (1 if settings.get("overridden", True) else 0):
            return True
    return False


def _format_alpha_test_reference(reference: float) -> str:
    if reference <= 0.0:
        return "0"
    text = f"{reference:.9f}".rstrip("0").rstrip(".")
    return text or "0"


def _mip_coverage_for_asset(asset_path: str, expectation: TextureExpectation) -> tuple[int, float | None]:
    """Return (mipMapsPreserveCoverage 0/1, alphaTestReferenceValue to write or None to leave YAML)."""
    if not expectation.mipmaps:
        return 0, None
    from l2_alpha_test_reference_index import preserves_coverage, try_get

    cutout_ref = try_get(asset_path)
    if cutout_ref is not None:
        preserve = 1 if preserves_coverage(cutout_ref) else 0
        return preserve, cutout_ref
    if expectation.mip_maps_preserve_coverage:
        # Transparent source matched world-alpha-cutout, but no cutout material reads AlphaRef.
        return 0, None
    return 0, None


def apply_texture_meta(text: str, expectation: TextureExpectation, asset_path: str = "") -> str:
    text = _set_yaml_scalar(text, "isReadable", 1 if expectation.readable else 0)
    text = _set_yaml_scalar(text, "streamingMipmaps", 1 if expectation.streaming_mipmaps else 0, parent_indent="  ")
    text = _set_yaml_scalar(
        text, "enableMipMap", 1 if expectation.mipmaps else 0, parent_indent="    "
    )
    if expectation.mipmaps:
        preserve = 0
        alpha_ref: float | None = None
        if asset_path:
            preserve, alpha_ref = _mip_coverage_for_asset(asset_path, expectation)
        else:
            preserve = 1 if expectation.mip_maps_preserve_coverage else 0
            if preserve and mip_alpha_reference(text) == 0.0:
                preserve = 0
        text = _set_yaml_scalar(text, "mipMapsPreserveCoverage", preserve, parent_indent="    ")
        if alpha_ref is not None:
            text = _set_yaml_scalar(
                text,
                "alphaTestReferenceValue",
                _format_alpha_test_reference(alpha_ref),
                parent_indent="    ",
            )
    if expectation.filter_mode is not None:
        text = _set_yaml_scalar(text, "filterMode", expectation.filter_mode, parent_indent="    ")
    if expectation.npot_scale is not None:
        text = _set_yaml_scalar(text, "nPOTScale", expectation.npot_scale)
    if expectation.wrap_mode is not None:
        text = _set_yaml_scalar(text, "wrapU", expectation.wrap_mode, parent_indent="    ")
        text = _set_yaml_scalar(text, "wrapV", expectation.wrap_mode, parent_indent="    ")
        text = _set_yaml_scalar(text, "wrapW", expectation.wrap_mode, parent_indent="    ")

    if _platform_settings_need_rewrite(text, expectation):
        text = _replace_platform_settings(text, expectation)
    return text


def apply_audio_meta(text: str, expectation: AudioExpectation) -> str:
    text = _set_yaml_scalar(text, "loadType", expectation.load_type, parent_indent="    ")
    text = _set_yaml_scalar(text, "quality", expectation.quality, parent_indent="    ")
    text = _set_yaml_scalar(text, "compressionFormat", expectation.compression_format, parent_indent="    ")
    text = _set_yaml_scalar(text, "preloadAudioData", 0, parent_indent="    ")
    text = _set_yaml_scalar(text, "loadInBackground", 1 if expectation.load_in_background else 0)
    text = _set_yaml_scalar(text, "forceToMono", 1 if expectation.force_to_mono else 0)
    return text


def read_texture_meta_values(text: str) -> dict[str, Any]:
    readable_m = re.search(r"^  isReadable: (\d+)\s*$", text, re.MULTILINE)
    stream_m = re.search(r"^  streamingMipmaps: (\d+)\s*$", text, re.MULTILINE)
    mip_m = re.search(r"^    enableMipMap: (\d+)\s*$", text, re.MULTILINE)
    platforms: dict[str, dict[str, int]] = {}
    for target, (start, end) in _parse_platform_blocks(text).items():
        block = "".join(text.splitlines(keepends=True)[start:end])
        platforms[target] = {
            "textureFormat": int(re.search(r"textureFormat: (\-?\d+)", block).group(1)),
            "textureCompression": int(re.search(r"textureCompression: (\d+)", block).group(1)),
            "overridden": int(re.search(r"overridden: (\d+)", block).group(1)),
            "maxTextureSize": int(re.search(r"maxTextureSize: (\d+)", block).group(1)),
        }
    return {
        "isReadable": int(readable_m.group(1)) if readable_m else None,
        "streamingMipmaps": int(stream_m.group(1)) if stream_m else None,
        "enableMipMap": int(mip_m.group(1)) if mip_m else None,
        "platforms": platforms,
    }


def read_audio_meta_values(text: str) -> dict[str, Any]:
    load_m = re.search(r"^    loadType: (\d+)\s*$", text, re.MULTILINE)
    quality_m = re.search(r"^    quality: ([0-9.]+)\s*$", text, re.MULTILINE)
    fmt_m = re.search(r"^    compressionFormat: (\d+)\s*$", text, re.MULTILINE)
    bg_m = re.search(r"^  loadInBackground: (\d+)\s*$", text, re.MULTILINE)
    mono_m = re.search(r"^  forceToMono: (\d+)\s*$", text, re.MULTILINE)
    return {
        "loadType": int(load_m.group(1)) if load_m else None,
        "quality": float(quality_m.group(1)) if quality_m else None,
        "compressionFormat": int(fmt_m.group(1)) if fmt_m else None,
        "loadInBackground": int(bg_m.group(1)) if bg_m else None,
        "forceToMono": int(mono_m.group(1)) if mono_m else None,
    }


def mip_alpha_reference(text: str) -> float | None:
    m = re.search(r"^    alphaTestReferenceValue: ([-\d.eE]+)\s*$", text, re.MULTILINE)
    return float(m.group(1)) if m else None


def degenerate_mip_coverage(text: str) -> bool:
    """Coverage preserved against reference 0 (UE2 AlphaRef 0, AlphaFunc GREATER 0).

    "alpha > 0" does not change with any alpha scale, so Unity's coverage search ends at its
    minimum scale and every mip below mip0 quantizes to alpha 0: the crown vanishes past the
    first mip (Talking Island msleaf1 / msforestleaf1 / msdzleaf1 after #2024). Such a
    texture keeps plain mips; the importer (FineageAssetImportRules) turns coverage off.
    """
    mip_cov = re.search(r"^    mipMapsPreserveCoverage: (\d+)\s*$", text, re.MULTILINE)
    enabled = re.search(r"^    enableMipMap: (\d+)\s*$", text, re.MULTILINE)
    if not mip_cov or int(mip_cov.group(1)) != 1 or (enabled and int(enabled.group(1)) != 1):
        return False
    ref = mip_alpha_reference(text)
    return ref is not None and ref <= 0.0


def texture_meta_matches(text: str, expectation: TextureExpectation, asset_path: str = "") -> bool:
    current = read_texture_meta_values(text)
    if current["isReadable"] != (1 if expectation.readable else 0):
        return False
    if current["streamingMipmaps"] != (1 if expectation.streaming_mipmaps else 0):
        return False
    if current["enableMipMap"] != (1 if expectation.mipmaps else 0):
        return False
    want_preserve = 0
    want_alpha_ref: float | None = None
    if expectation.mipmaps and asset_path:
        want_preserve, want_alpha_ref = _mip_coverage_for_asset(asset_path, expectation)
    elif expectation.mip_maps_preserve_coverage and mip_alpha_reference(text) != 0.0:
        want_preserve = 1
    mip_cov = re.search(r"^    mipMapsPreserveCoverage: (\d+)\s*$", text, re.MULTILINE)
    if not mip_cov or int(mip_cov.group(1)) != want_preserve:
        return False
    if want_alpha_ref is not None:
        meta_ref = mip_alpha_reference(text)
        if meta_ref is None or abs(meta_ref - want_alpha_ref) > 1e-5:
            return False
    if degenerate_mip_coverage(text):
        return False
    for target, settings in expectation.platforms.items():
        plat = _lookup_platform_settings(current["platforms"], target)
        if plat is None:
            return False
        if plat["textureFormat"] != TEXTURE_FORMAT_ID[settings["format"]]:
            return False
        if plat["textureCompression"] != TEXTURE_COMPRESSION_ID[settings["compression"]]:
            return False
        if plat["overridden"] != (1 if settings.get("overridden", True) else 0):
            return False
        # maxTextureSize is part of the platform block the rule declares; comparing only format and
        # compression let the 63 ui-map textures sit at 2048 while the rule says 4096 (#2211).
        if plat["maxTextureSize"] != int(settings.get("maxTextureSize", 2048)):
            return False
    return True


def audio_meta_matches(text: str, expectation: AudioExpectation) -> bool:
    current = read_audio_meta_values(text)
    return (
        current["loadType"] == expectation.load_type
        and abs(current["quality"] - expectation.quality) < 0.001
        and current["compressionFormat"] == expectation.compression_format
        and current["loadInBackground"] == (1 if expectation.load_in_background else 0)
        and current["forceToMono"] == (1 if expectation.force_to_mono else 0)
    )


def in_mesh_scope(asset_path: str, rules: dict[str, Any] | None = None) -> bool:
    mesh_cfg = (rules or load_rules()).get("meshImporter")
    if not mesh_cfg:
        return False
    included = any(fnmatch.fnmatch(asset_path, pattern) for pattern in mesh_cfg["pathGlobs"])
    if not included:
        return False
    excluded = mesh_cfg.get("excludePathGlobs") or []
    return not any(fnmatch.fnmatch(asset_path, pattern) for pattern in excluded)


def mesh_readable_expectation(asset_path: str, rules: dict[str, Any] | None = None) -> MeshReadableExpectation | None:
    rules = rules or load_rules()
    if not in_mesh_scope(asset_path, rules):
        return None
    mesh_cfg = rules["meshImporter"]
    for entry in mesh_cfg.get("allowlist") or []:
        if match_globs(asset_path, entry["pathGlobs"], None, None):
            return MeshReadableExpectation(readable=True, allow_reason=entry.get("reason"))
    return MeshReadableExpectation(
        readable=bool(mesh_cfg.get("defaultReadable", False)),
        allow_reason=None,
    )


def read_mesh_meta_readable(text: str) -> int | None:
    match = re.search(r"^    isReadable: (\d+)\s*$", text, re.MULTILINE)
    return int(match.group(1)) if match else None


def apply_mesh_meta_readable(text: str, expectation: MeshReadableExpectation) -> str:
    return _set_yaml_scalar(
        text,
        "isReadable",
        1 if expectation.readable else 0,
        parent_indent=MESH_READABLE_YAML_INDENT,
    )


def mesh_meta_matches(text: str, expectation: MeshReadableExpectation) -> bool:
    current = read_mesh_meta_readable(text)
    return current == (1 if expectation.readable else 0)


def in_texture_scope(asset_path: str) -> bool:
    """True when the shared rules govern ``asset_path``: inside pathGlobs, outside excludePathGlobs.

    Vendor plugins live in ``excludePathGlobs`` because their metas belong to the plugin (FMOD,
    Simple Water Shader); the rule and the checker read this one key, so no postprocessor branch is
    needed (#2211).
    """
    scope = load_rules()["textureScope"]
    included = any(fnmatch.fnmatch(asset_path, pattern) for pattern in scope["pathGlobs"])
    if not included:
        return False
    excluded = scope.get("excludePathGlobs") or []
    return not any(fnmatch.fnmatch(asset_path, pattern) for pattern in excluded)


def iter_policy_texture_paths() -> list[Path]:
    """Every texture the import policy governs.

    The scope is read from ``textureScope`` in the shared rules file, not hardcoded: the Editor
    postprocessor applies rules to every imported texture, so C# and this checker must compare the
    same set (fineage #2211). A texture outside the scope is skipped, exactly like C# does.
    """
    assets = L2_UNITY / "Assets"
    paths: list[Path] = []
    for path in assets.rglob("*"):
        if path.suffix.lower() not in TEXTURE_EXTENSIONS or not path.is_file():
            continue
        if not in_texture_scope(posix_path(path)):
            continue
        paths.append(path)
    # Embedded runtime-readable texture asset.
    embedded = (
        assets
        / "Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/sh2_frames/sh2_frame_positions.asset"
    )
    if embedded.is_file():
        paths.append(embedded)
    return paths


def iter_policy_audio_paths() -> list[Path]:
    sounds = L2_UNITY / "Assets/Resources/Data/Sounds"
    return [p for p in sounds.rglob("*") if p.suffix.lower() in AUDIO_EXTENSIONS and p.is_file()]


def iter_policy_mesh_paths() -> list[Path]:
    assets = L2_UNITY / "Assets"
    paths: list[Path] = []
    for path in assets.rglob("*"):
        if path.suffix.lower() not in MODEL_EXTENSIONS or not path.is_file():
            continue
        if not in_mesh_scope(posix_path(path)):
            continue
        paths.append(path)
    return paths