#!/usr/bin/env bash
# Build manifest.json (+ optional signature) and content-addressed chunks/ for static hosting.
#
# Example:
#   ./scripts/build-release-manifest.sh \
#     --build-dir build/StandaloneWindows64 \
#     --version 1.2.3 \
#     --platform win-x64 \
#     --out-dir dist/client/win-x64
#
# Optional signing (Ed25519 private seed, base64 with or without "base64:" prefix):
#   FINEAGE_MANIFEST_SIGNING_KEY="$(cat ./local-only/signing.seed.b64)" \
#     ./scripts/build-release-manifest.sh ...
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
BUILD_DIR=""
VERSION=""
PLATFORM=""
OUT_DIR=""
CONFIGURATION="${FINEAGE_MANIFEST_CONFIG:-Release}"

usage() {
  echo "Usage: $0 --build-dir <unityPlayerDir> --version <semver> --platform <win-x64|osx-arm64|osx-x64> --out-dir <publishRoot>" >&2
}

while [ $# -gt 0 ]; do
  case "$1" in
    --build-dir)
      BUILD_DIR="$2"
      shift 2
      ;;
    --version)
      VERSION="$2"
      shift 2
      ;;
    --platform)
      PLATFORM="$2"
      shift 2
      ;;
    --out-dir)
      OUT_DIR="$2"
      shift 2
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      echo "Unknown argument: $1" >&2
      usage
      exit 1
      ;;
  esac
done

if [ -z "$BUILD_DIR" ] || [ -z "$VERSION" ] || [ -z "$PLATFORM" ] || [ -z "$OUT_DIR" ]; then
  usage
  exit 1
fi

if [ ! -d "$BUILD_DIR" ]; then
  echo "Build directory not found: $BUILD_DIR" >&2
  exit 1
fi

BUILD_DIR="$(cd "$BUILD_DIR" && pwd)"
OUT_DIR="$(mkdir -p "$OUT_DIR" && cd "$OUT_DIR" && pwd)"

SIGN_KEY_FILE=""
cleanup() {
  if [ -n "$SIGN_KEY_FILE" ] && [ -f "$SIGN_KEY_FILE" ]; then
    rm -f "$SIGN_KEY_FILE"
  fi
}
trap cleanup EXIT

SIGN_ARG=()
if [ -n "${FINEAGE_MANIFEST_SIGNING_KEY:-}" ]; then
  SIGN_KEY_FILE="$(mktemp)"
  KEY_MATERIAL="${FINEAGE_MANIFEST_SIGNING_KEY}"
  if [[ "$KEY_MATERIAL" != base64:* ]]; then
    KEY_MATERIAL="base64:${KEY_MATERIAL}"
  fi
  printf '%s\n' "$KEY_MATERIAL" >"$SIGN_KEY_FILE"
  SIGN_ARG=(--sign-key "$SIGN_KEY_FILE")
fi

dotnet build "$ROOT/tools/Fineage.Launcher/Fineage.Launcher.csproj" -c "$CONFIGURATION"

dotnet run --project "$ROOT/tools/Fineage.Launcher/Fineage.Launcher.csproj" -c "$CONFIGURATION" --no-build -- \
  generate-manifest \
  --dir "$BUILD_DIR" \
  --version "$VERSION" \
  --platform "$PLATFORM" \
  --out "$OUT_DIR/manifest.json" \
  --publish-dir "$OUT_DIR" \
  "${SIGN_ARG[@]}"

echo "Release manifest ready under $OUT_DIR"