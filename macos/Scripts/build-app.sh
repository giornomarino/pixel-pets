#!/bin/bash
set -Eeuo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
MACOS_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
ROOT_DIR="$(cd "$MACOS_DIR/.." && pwd)"

if [[ "$(uname -s)" != Darwin ]]; then
    echo "请在 macOS 12 或更新版本上构建。" >&2
    exit 1
fi

if ! swift_tool="$(xcrun --find swift 2>/dev/null)"; then
    echo "请先运行 xcode-select --install 安装 Xcode 命令行工具。" >&2
    exit 1
fi

UNIVERSAL=0
SKIP_SELF_TEST=0
for arg in "$@"; do
    case "$arg" in
        --universal) UNIVERSAL=1 ;;
        --skip-self-test) SKIP_SELF_TEST=1 ;;
        *)
            echo "Unknown option: $arg" >&2
            exit 1
            ;;
    esac
done

VERSION="${PIXEL_PETS_VERSION:-$(tr -d '[:space:]' < "$ROOT_DIR/shared/version.txt")}"
if [[ -z "$VERSION" ]]; then
    VERSION="1.0.0"
fi

# Keep macOS embedded sprites.json synced with shared/sprites.json
cp "$ROOT_DIR/shared/sprites.json" "$MACOS_DIR/Sources/PixelPetCore/Resources/sprites.json"

cd "$MACOS_DIR"
mkdir -p .build dist

echo "==> Swift version:"
"$swift_tool" --version

if [[ "$UNIVERSAL" == "1" ]]; then
    echo "==> Building universal (arm64 + x86_64) release binary..."
    "$swift_tool" build -c release --arch arm64 --arch x86_64 --product PixelPet --jobs 4
    bin_dir="$("$swift_tool" build -c release --arch arm64 --arch x86_64 --show-bin-path)"
else
    echo "==> Building native ($(uname -m)) release binary..."
    "$swift_tool" build --build-system native -c release --product PixelPet --jobs 4
    bin_dir="$("$swift_tool" build --build-system native -c release --show-bin-path)"
fi

app="$MACOS_DIR/dist/Pixel Pet.app"
rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"

cp "$bin_dir/PixelPet" "$app/Contents/MacOS/PixelPet"
cp "$MACOS_DIR/Assets/PixelPet.icns" "$app/Contents/Resources/PixelPet.icns"
cp -R "$bin_dir/PixelPetMac_PixelPetCore.bundle" "$app/Contents/Resources/"

cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>PixelPet</string>
<key>CFBundleIdentifier</key><string>io.github.giornomarino.PixelPets</string>
<key>CFBundleName</key><string>Pixel Pet</string>
<key>CFBundleDisplayName</key><string>Pixel Pets</string>
<key>CFBundleIconFile</key><string>PixelPet.icns</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>${VERSION}</string>
<key>CFBundleVersion</key><string>${VERSION}</string>
<key>LSMinimumSystemVersion</key><string>12.0</string>
<key>LSUIElement</key><true/>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST

plutil -lint "$app/Contents/Info.plist"
codesign --force --deep --sign - "$app"
codesign --verify --deep --strict "$app"

if [[ "$SKIP_SELF_TEST" == "0" ]]; then
    echo "==> Running AppKit self-test..."
    "$app/Contents/MacOS/PixelPet" --self-test
fi

echo "==> Built app successfully: $app (version $VERSION)"
