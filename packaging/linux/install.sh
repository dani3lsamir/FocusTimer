#!/usr/bin/env bash
# FocusTimer for Linux (tested for Linux Mint 22 / Cinnamon). Installs for your user only, no sudo.
#   ./install.sh              install or update
#   ./install.sh --uninstall  remove the app (your data in ~/.local/share/FocusTimer is kept)
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BIN="$HOME/.local/bin/focustimer"
SHARE="${XDG_DATA_HOME:-$HOME/.local/share}"
DESKTOP="$SHARE/applications/focustimer.desktop"
ICON="$SHARE/icons/hicolor/256x256/apps/focustimer.png"
AUTOSTART="${XDG_CONFIG_HOME:-$HOME/.config}/autostart/focustimer.desktop"

refresh() {
  update-desktop-database -q "$SHARE/applications" 2>/dev/null || true
  gtk-update-icon-cache -q -t "$SHARE/icons/hicolor" 2>/dev/null || true
}

if [ "${1:-}" = "--uninstall" ]; then
  rm -f "$BIN" "$DESKTOP" "$ICON" "$AUTOSTART"
  refresh
  echo "FocusTimer removed. Your data is still in $SHARE/FocusTimer (delete it if you want)."
  exit 0
fi

if ! command -v dotnet >/dev/null 2>&1 || ! dotnet --list-runtimes 2>/dev/null | grep -q "^Microsoft.NETCore.App 10\."; then
  echo "FocusTimer needs the .NET 10 runtime. Install it once with:"
  echo
  echo "    sudo apt install dotnet-runtime-10.0"
  echo
  echo "then run ./install.sh again."
  exit 1
fi

install -Dm755 "$HERE/FocusTimer" "$BIN"
install -Dm644 "$HERE/focustimer.png" "$ICON"
mkdir -p "$(dirname "$DESKTOP")"
cat > "$DESKTOP" <<DESKTOP_ENTRY
[Desktop Entry]
Type=Application
Name=FocusTimer
GenericName=Pomodoro Timer
Comment=Offline Pomodoro timer and kitchen timers
Exec=$BIN
Icon=focustimer
Terminal=false
Categories=Utility;Office;
Keywords=pomodoro;timer;focus;productivity;
StartupNotify=true
StartupWMClass=Focustimer
DESKTOP_ENTRY
refresh

echo "FocusTimer installed. Open it from the menu (search \"FocusTimer\") or run: focustimer"
case ":$PATH:" in *":$HOME/.local/bin:"*) ;; *) echo "(Note: $HOME/.local/bin is not in your PATH yet; the menu entry works anyway.)";; esac
