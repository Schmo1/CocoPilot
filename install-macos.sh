#!/usr/bin/env bash
# Installs CocoPilot for the current user on macOS (no admin rights needed).
#   ./install-macos.sh                 install + start automatically after login
#   ./install-macos.sh --no-autostart  install without autostart
#   ./install-macos.sh --uninstall     remove everything again
set -euo pipefail

APP="$HOME/Applications/CocoPilot.app"
AGENT="$HOME/Library/LaunchAgents/cocopilot.plist"
SRC="$(cd "$(dirname "$0")" && pwd)"

stop_coco() { pkill -x CocoPilot 2>/dev/null || true; sleep 0.5; }

autostart=1
case "${1:-}" in
    --no-autostart) autostart=0 ;;
    --uninstall)
        stop_coco
        launchctl unload "$AGENT" 2>/dev/null || true
        rm -f "$AGENT"
        rm -rf "$APP"
        echo "CocoPilot wurde entfernt."
        exit 0
        ;;
    "") ;;
    *) echo "Unbekannte Option: $1" >&2; exit 1 ;;
esac

command -v dotnet >/dev/null || { echo "dotnet fehlt: brew install --cask dotnet-sdk" >&2; exit 1; }

case "$(uname -m)" in
    arm64) RID=osx-arm64 ;;
    *)     RID=osx-x64 ;;
esac

BUILD="$(mktemp -d)"
trap 'rm -rf "$BUILD"' EXIT

echo "Baue CocoPilot ($RID) …"
stop_coco
dotnet publish "$SRC/CocoPilot.csproj" -c Release -r "$RID" -o "$BUILD/out" --nologo -v quiet

# --- assemble CocoPilot.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BUILD/out/CocoPilot" "$APP/Contents/MacOS/CocoPilot"

# icon: PNG -> .icns with the tools that ship with macOS
ICONSET="$BUILD/coco.iconset"
mkdir -p "$ICONSET"
for size in 16 32 64 128 256; do
    sips -z $size $size "$SRC/Assets/coco_icon.png" --out "$ICONSET/icon_${size}x${size}.png" >/dev/null
done
cp "$ICONSET/icon_32x32.png" "$ICONSET/icon_16x16@2x.png"
cp "$ICONSET/icon_64x64.png" "$ICONSET/icon_32x32@2x.png"
cp "$ICONSET/icon_256x256.png" "$ICONSET/icon_128x128@2x.png"
rm "$ICONSET/icon_64x64.png"
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/coco.icns"

cat > "$APP/Contents/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key>               <string>CocoPilot</string>
    <key>CFBundleDisplayName</key>        <string>CocoPilot</string>
    <key>CFBundleIdentifier</key>         <string>io.github.cocopilot</string>
    <key>CFBundleExecutable</key>         <string>CocoPilot</string>
    <key>CFBundleIconFile</key>           <string>coco.icns</string>
    <key>CFBundlePackageType</key>        <string>APPL</string>
    <key>CFBundleShortVersionString</key> <string>0.1.0</string>
    <key>LSMinimumSystemVersion</key>     <string>12.0</string>
    <!-- no Dock icon: Coco lives in the menu bar -->
    <key>LSUIElement</key>                <true/>
    <key>NSHighResolutionCapable</key>    <true/>
</dict>
</plist>
EOF

# ad-hoc signature (required on Apple Silicon); a locally built app is not quarantined
codesign --force --deep --sign - "$APP" >/dev/null 2>&1 || true

# --- autostart via LaunchAgent
launchctl unload "$AGENT" 2>/dev/null || true
if [ "$autostart" = 1 ]; then
    mkdir -p "$(dirname "$AGENT")"
    cat > "$AGENT" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>Label</key>            <string>cocopilot</string>
    <key>ProgramArguments</key> <array><string>$APP/Contents/MacOS/CocoPilot</string></array>
    <key>RunAtLoad</key>        <true/>
</dict>
</plist>
EOF
else
    rm -f "$AGENT"
fi

echo "Fertig! CocoPilot ist installiert in $APP"
[ "$autostart" = 1 ] && echo "Coco startet ab jetzt automatisch nach dem Anmelden."
echo "Jetzt starten: open \"$APP\""
