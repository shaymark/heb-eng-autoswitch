#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CORE="$ROOT/core"
MAC="$ROOT/macos"
DIST="$ROOT/dist/macos"
APP="$DIST/AutoSwitch.app"
ARCH_NATIVE="$(uname -m)"

mkdir -p "$DIST"

if [[ "${UNIVERSAL:-1}" == "1" ]]; then
  rustup target add aarch64-apple-darwin x86_64-apple-darwin >/dev/null
  cargo build --manifest-path "$CORE/Cargo.toml" --release --target aarch64-apple-darwin
  cargo build --manifest-path "$CORE/Cargo.toml" --release --target x86_64-apple-darwin
  mkdir -p "$CORE/target/universal/release"
  lipo -create \
    "$CORE/target/aarch64-apple-darwin/release/libautoswitch_core.a" \
    "$CORE/target/x86_64-apple-darwin/release/libautoswitch_core.a" \
    -output "$CORE/target/universal/release/libautoswitch_core.a"
  LIBDIR="$CORE/target/universal/release"
  SWIFT_TARGETS=(
    "arm64-apple-macos13"
    "x86_64-apple-macos13"
  )
else
  cargo build --manifest-path "$CORE/Cargo.toml" --release
  LIBDIR="$CORE/target/release"
  if [[ "$ARCH_NATIVE" == "arm64" ]]; then
    SWIFT_TARGETS=("arm64-apple-macos13")
  else
    SWIFT_TARGETS=("x86_64-apple-macos13")
  fi
fi

SWIFT_SOURCES=(
  "$MAC/AutoSwitch/Sources/Loc.swift"
  "$MAC/AutoSwitch/Sources/SettingsStore.swift"
  "$MAC/AutoSwitch/Sources/CoreBridge.swift"
  "$MAC/AutoSwitch/Sources/InputSource.swift"
  "$MAC/AutoSwitch/Sources/TextInjector.swift"
  "$MAC/AutoSwitch/Sources/FocusGuard.swift"
  "$MAC/AutoSwitch/Sources/EventTap.swift"
  "$MAC/AutoSwitch/Sources/SettingsWindow.swift"
  "$MAC/AutoSwitch/Sources/AppDelegate.swift"
  "$MAC/AutoSwitch/Sources/main.swift"
)

build_slice() {
  local target="$1"
  local out="$2"
  swiftc -O \
    -target "$target" \
    -import-objc-header "$MAC/AutoSwitch/Sources/BridgingHeader.h" \
    -I "$CORE/include" \
    -L "$LIBDIR" \
    -lautoswitch_core \
    -framework AppKit \
    -framework Carbon \
    -framework ApplicationServices \
    -framework ServiceManagement \
    -lc++ \
    -o "$out" \
    "${SWIFT_SOURCES[@]}"
}

rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$MAC/AutoSwitch/Info.plist" "$APP/Contents/Info.plist"

if [[ "${#SWIFT_TARGETS[@]}" -eq 2 ]]; then
  build_slice "${SWIFT_TARGETS[0]}" "$DIST/AutoSwitch-arm64"
  build_slice "${SWIFT_TARGETS[1]}" "$DIST/AutoSwitch-x86_64"
  lipo -create "$DIST/AutoSwitch-arm64" "$DIST/AutoSwitch-x86_64" -output "$APP/Contents/MacOS/AutoSwitch"
  rm -f "$DIST/AutoSwitch-arm64" "$DIST/AutoSwitch-x86_64"
else
  build_slice "${SWIFT_TARGETS[0]}" "$APP/Contents/MacOS/AutoSwitch"
fi

chmod +x "$APP/Contents/MacOS/AutoSwitch"

DMG="$DIST/AutoSwitch-macOS.dmg"
rm -f "$DMG"
hdiutil create -volname "AutoSwitch" -srcfolder "$APP" -ov -format UDZO "$DMG"
(
  cd "$DIST"
  ditto -c -k --keepParent AutoSwitch.app AutoSwitch-macOS.app.zip
)

echo "Built $DMG"
