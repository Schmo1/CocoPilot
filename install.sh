#!/usr/bin/env bash
# Installs CocoPilot for the current user (no root needed).
#   ./install.sh                 install + start automatically after login
#   ./install.sh --no-autostart  install without autostart
#   ./install.sh --uninstall     remove everything again
set -euo pipefail

APP_DIR="$HOME/.local/opt/cocopilot"
BIN_LINK="$HOME/.local/bin/cocopilot"
ICON="$HOME/.local/share/icons/hicolor/256x256/apps/cocopilot.png"
DESKTOP="$HOME/.local/share/applications/cocopilot.desktop"
AUTOSTART="$HOME/.config/autostart/cocopilot.desktop"
SRC="$(cd "$(dirname "$0")" && pwd)"

autostart=1
case "${1:-}" in
    --no-autostart) autostart=0 ;;
    --uninstall)
        pkill -x CocoPilot 2>/dev/null || true
        rm -rf "$APP_DIR"
        rm -f "$BIN_LINK" "$ICON" "$DESKTOP" "$AUTOSTART"
        update-desktop-database "$HOME/.local/share/applications" 2>/dev/null || true
        echo "CocoPilot wurde entfernt."
        exit 0
        ;;
    "") ;;
    *) echo "Unbekannte Option: $1" >&2; exit 1 ;;
esac

command -v dotnet >/dev/null || { echo "dotnet fehlt: sudo dnf install dotnet-sdk-10.0" >&2; exit 1; }

echo "Baue CocoPilot …"
pkill -x CocoPilot 2>/dev/null || true
dotnet publish "$SRC/CocoPilot.csproj" -c Release -r linux-x64 --self-contained \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -o "$APP_DIR" --nologo -v quiet
rm -f "$APP_DIR"/*.pdb

mkdir -p "$(dirname "$BIN_LINK")" "$(dirname "$ICON")" "$(dirname "$DESKTOP")"
ln -sf "$APP_DIR/CocoPilot" "$BIN_LINK"
cp "$SRC/Assets/coco_icon.png" "$ICON"

cat > "$DESKTOP" <<EOF
[Desktop Entry]
Type=Application
Name=CocoPilot
Comment=Coco, die Katze auf deinem Desktop
Exec=$APP_DIR/CocoPilot
Icon=cocopilot
Terminal=false
Categories=Game;Amusement;
StartupNotify=false
EOF

if [ "$autostart" = 1 ]; then
    mkdir -p "$(dirname "$AUTOSTART")"
    cp "$DESKTOP" "$AUTOSTART"
    echo "X-GNOME-Autostart-enabled=true" >> "$AUTOSTART"
else
    rm -f "$AUTOSTART"
fi

update-desktop-database "$HOME/.local/share/applications" 2>/dev/null || true

echo "Fertig! CocoPilot ist installiert in $APP_DIR"
[ "$autostart" = 1 ] && echo "Coco startet ab jetzt automatisch nach dem Anmelden."
echo "Jetzt starten: im Startmenü \"CocoPilot\" suchen oder 'cocopilot &' im Terminal."
