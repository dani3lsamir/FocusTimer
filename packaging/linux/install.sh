#!/usr/bin/env bash
# FocusTimer for Linux: per-user install from the .tar.gz, no sudo.
# Works on Linux Mint 22 (Cinnamon), CachyOS / Arch (KDE Plasma, GNOME...) and most other distros.
# If you installed the .deb or the pacman package instead, you don't need this script.
#   ./install.sh              install or update
#   ./install.sh --uninstall  remove the app (your data in ~/.local/share/FocusTimer is kept)
set -euo pipefail

ID="io.github.dani3lsamir.FocusTimer"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BIN="$HOME/.local/bin/focustimer"
SHARE="${XDG_DATA_HOME:-$HOME/.local/share}"
DESKTOP="$SHARE/applications/$ID.desktop"
ICON="$SHARE/icons/hicolor/256x256/apps/$ID.png"
METAINFO="$SHARE/metainfo/$ID.metainfo.xml"
# Files from version 1.0 (installed under the old name).
OLD_DESKTOP="$SHARE/applications/focustimer.desktop"
OLD_ICON="$SHARE/icons/hicolor/256x256/apps/focustimer.png"
AUTOSTART="${XDG_CONFIG_HOME:-$HOME/.config}/autostart/focustimer.desktop"

refresh() {
  update-desktop-database -q "$SHARE/applications" 2>/dev/null || true
  gtk-update-icon-cache -q -t "$SHARE/icons/hicolor" 2>/dev/null || true
}

if [ "${1:-}" = "--uninstall" ]; then
  rm -f "$BIN" "$DESKTOP" "$ICON" "$METAINFO" "$OLD_DESKTOP" "$OLD_ICON"
  # "Start at login" entry, only if it starts this copy (not a .deb / pacman install in /usr/bin).
  if [ -f "$AUTOSTART" ] && grep -qF "Exec=\"$BIN\"" "$AUTOSTART"; then rm -f "$AUTOSTART"; fi
  refresh
  echo "FocusTimer removed. Your data is still in $SHARE/FocusTimer (delete it if you want)."
  exit 0
fi

# The app is a native binary: it only needs GTK 3 (and libnotify for notifications).
if ! ldconfig -p 2>/dev/null | grep -q 'libgtk-3\.so\.0'; then
  echo "FocusTimer needs GTK 3. Install it once with:"
  echo
  if command -v pacman >/dev/null 2>&1; then echo "    sudo pacman -S --needed gtk3 libnotify"
  elif command -v apt >/dev/null 2>&1; then echo "    sudo apt install libgtk-3-0 libnotify4"
  else echo "    (your package manager) gtk3 + libnotify"; fi
  echo
  echo "then run ./install.sh again."
  exit 1
fi
if ! ldconfig -p 2>/dev/null | grep -q 'libnotify\.so\.4'; then
  echo "Note: libnotify is missing, so there will be a beep instead of a desktop notification."
fi
if [ -x /usr/bin/focustimer ]; then
  echo "Note: FocusTimer is also installed system-wide (/usr/bin/focustimer, from a .deb or pacman package)."
  echo "      You only need one of them."
fi

install -Dm755 "$HERE/focustimer" "$BIN"
install -Dm644 "$HERE/$ID.png" "$ICON"
install -Dm644 "$HERE/$ID.metainfo.xml" "$METAINFO"
mkdir -p "$(dirname "$DESKTOP")"
# Full path in Exec: ~/.local/bin is not always in PATH for the desktop session.
sed "s|^Exec=focustimer$|Exec=$BIN|" "$HERE/$ID.desktop" > "$DESKTOP"
rm -f "$OLD_DESKTOP" "$OLD_ICON"
refresh

echo "FocusTimer installed. Open it from the menu (search \"FocusTimer\") or run: focustimer"
case ":$PATH:" in *":$HOME/.local/bin:"*) ;; *) echo "(Note: $HOME/.local/bin is not in your PATH yet; the menu entry works anyway.)";; esac
