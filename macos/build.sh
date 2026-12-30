#!/usr/bin/env bash
set -euo pipefail

VERSION="dev"
while [[ $# -gt 0 ]]; do
  case "$1" in
    --version)
      VERSION="$2"
      shift 2
      ;;
    --version=*)
      VERSION="${1#--version=}"
      shift
      ;;
    *)
      shift
      ;;
  esac
done

SAFE_VERSION="$(echo "$VERSION" | tr -cd '0-9A-Za-z._-')"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
ROOT_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
STAGE_DIR="$ROOT_DIR/dist/macos-stage"
APP_DIR="$STAGE_DIR/PrismPets.app"
ASSET_TMP="$ROOT_DIR/.tmp/macos-assets"
ZIP_NAME="PrismPets-${SAFE_VERSION}-macos-universal.zip"
ZIP_PATH="$ROOT_DIR/dist/$ZIP_NAME"
SUM_PATH="$ROOT_DIR/dist/SHA256SUMS-macos.txt"

BUNDLE_VER="${SAFE_VERSION#v}"
BUNDLE_VER="${BUNDLE_VER%%-*}"
if [[ ! "$BUNDLE_VER" =~ ^[0-9]+(\.[0-9]+){0,2}$ ]]; then
  BUNDLE_VER="1.1.1"
fi

echo "[macos-build] Generating pixel-exact icons..."
node "$SCRIPT_DIR/gen-assets.mjs"

rm -rf "$STAGE_DIR"
mkdir -p "$APP_DIR/Contents/MacOS" "$APP_DIR/Contents/Resources/web" "$ROOT_DIR/dist"

echo "[macos-build] Building AppIcon.icns..."
iconutil -c icns "$ASSET_TMP/AppIcon.iconset" -o "$APP_DIR/Contents/Resources/AppIcon.icns"
cp "$ASSET_TMP/menubar.png" "$ASSET_TMP/menubar@2x.png" "$APP_DIR/Contents/Resources/"

echo "[macos-build] Compiling universal binary (arm64 + x86_64)..."
BIN_ARM="$STAGE_DIR/PrismPets-arm64"
BIN_X64="$STAGE_DIR/PrismPets-x64"
FRAMEWORKS=(-framework Cocoa -framework WebKit -framework Carbon -framework CoreGraphics -framework IOKit)

swiftc -swift-version 5 -O -target arm64-apple-macos13.0 "${FRAMEWORKS[@]}" "$SCRIPT_DIR/PrismPetsMac.swift" -o "$BIN_ARM"
swiftc -swift-version 5 -O -target x86_64-apple-macos13.0 "${FRAMEWORKS[@]}" "$SCRIPT_DIR/PrismPetsMac.swift" -o "$BIN_X64"
lipo -create -output "$APP_DIR/Contents/MacOS/PrismPets" "$BIN_ARM" "$BIN_X64"
chmod +x "$APP_DIR/Contents/MacOS/PrismPets"
rm -f "$BIN_ARM" "$BIN_X64"

echo "[macos-build] Copying web assets and license notices..."
cp -R "$ROOT_DIR/web/"* "$APP_DIR/Contents/Resources/web/"
for doc in LICENSE NOTICE THIRD_PARTY_NOTICES.md README.md README.en.md CHANGELOG.md; do
  cp "$ROOT_DIR/$doc" "$APP_DIR/Contents/Resources/$doc"
done

cat > "$APP_DIR/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key>
  <string>zh_CN</string>
  <key>CFBundleDisplayName</key>
  <string>Prism Pets</string>
  <key>CFBundleExecutable</key>
  <string>PrismPets</string>
  <key>CFBundleIconFile</key>
  <string>AppIcon</string>
  <key>CFBundleIdentifier</key>
  <string>io.github.ming12727.prismpets</string>
  <key>CFBundleInfoDictionaryVersion</key>
  <string>6.0</string>
  <key>CFBundleName</key>
  <string>PrismPets</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>CFBundleShortVersionString</key>
  <string>${BUNDLE_VER}</string>
  <key>CFBundleVersion</key>
  <string>${BUNDLE_VER}</string>
  <key>LSMinimumSystemVersion</key>
  <string>13.0</string>
  <key>LSUIElement</key>
  <true/>
  <key>NSHighResolutionCapable</key>
  <true/>
  <key>NSHumanReadableCopyright</key>
  <string>Copyright (C) 2026 Ming12727 - GPL-3.0-only</string>
</dict>
</plist>
PLIST

echo "[macos-build] Ad-hoc signing PrismPets.app..."
codesign --force --deep --sign - "$APP_DIR"

echo "[macos-build] Packaging $ZIP_NAME..."
rm -f "$ZIP_PATH"
ditto -c -k --sequesterRsrc --keepParent "$APP_DIR" "$ZIP_PATH"

HASH="$(shasum -a 256 "$ZIP_PATH" | awk '{print $1}')"
echo "${HASH}  ${ZIP_NAME}" > "$SUM_PATH"
echo "[macos-build] Done: $ZIP_PATH"
echo "[macos-build] SHA256: $HASH"

rm -rf "$STAGE_DIR" "$ASSET_TMP"
