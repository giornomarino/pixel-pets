#!/bin/bash
set -Eeuo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
MACOS_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
ROOT_DIR="$(cd "$MACOS_DIR/.." && pwd)"

VERSION="${PIXEL_PETS_VERSION:-$(tr -d '[:space:]' < "$ROOT_DIR/shared/version.txt")}"
if [[ -z "$VERSION" ]]; then
    VERSION="1.0.0"
fi

ARCH_LABEL="${1:-universal}"
APP_PATH="$MACOS_DIR/dist/Pixel Pet.app"
if [[ ! -d "$APP_PATH" ]]; then
    echo "App bundle not found at $APP_PATH. Run build-app.sh first." >&2
    exit 1
fi

DMG_NAME="Pixel-Pets-macOS-${VERSION}-${ARCH_LABEL}.dmg"
DMG_PATH="$MACOS_DIR/dist/$DMG_NAME"
STAGING_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGING_DIR"' EXIT

cp -R "$APP_PATH" "$STAGING_DIR/Pixel Pet.app"
ln -s /Applications "$STAGING_DIR/Applications"

rm -f "$DMG_PATH"
echo "==> Creating DMG: $DMG_PATH"
hdiutil create \
    -volname "Pixel Pets" \
    -srcfolder "$STAGING_DIR" \
    -ov \
    -format UDZO \
    -imagekey zlib-level=9 \
    "$DMG_PATH"

echo "==> DMG ready: $DMG_PATH"
ls -lh "$DMG_PATH"
