#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
case "$(uname -sm)" in
  'Darwin arm64') rid=osx-arm64 ;;
  'Darwin x86_64') rid=osx-x64 ;;
  *) echo "Run this script on a Mac." >&2; exit 1 ;;
esac
mkdir -p dist
out="$(mktemp -d "$PWD/dist/$rid.XXXXXX")"
app="$out/ZVault.app"
bin="$app/Contents/MacOS"
res="$app/Contents/Resources"
mkdir -p "$bin" "$res"
dotnet publish mac/ZVault.Mac.csproj -c Release -r "$rid" --self-contained true -p:DebugType=None -p:PublishSingleFile=true -o "$bin"
chmod +x "$bin/ZVault"
cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>ZVault</string>
<key>CFBundleIdentifier</key><string>io.github.chase-jg.zvault</string>
<key>CFBundleName</key><string>ZVault</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>1.0.0</string>
<key>CFBundleVersion</key><string>1</string>
<key>CFBundleIconFile</key><string>ZVault.icns</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
icons="$out/ZVault.iconset"
mkdir -p "$icons"
for size in 16 32 128 256 512; do
  sips -z "$size" "$size" Assets/logo.png --out "$icons/icon_${size}x${size}.png" >/dev/null
  sips -z "$((size*2))" "$((size*2))" Assets/logo.png --out "$icons/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$icons" -o "$res/ZVault.icns"
for lib in "$bin"/*.dylib; do codesign --force --sign - "$lib"; done
codesign --force --sign - "$app"
codesign --verify --verbose "$app"
"$bin/ZVault" --self-test
echo "$app"
