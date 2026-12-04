#!/usr/bin/env bash
# Builds the Linux packages of FocusTimer into dist/:
#   focustimer_<ver>-1_amd64.deb             Linux Mint 22 / Ubuntu 24.04+ / Debian 12+   (sudo apt install ./...deb)
#   focustimer-<ver>-1-x86_64.pkg.tar.zst    CachyOS / Arch / Manjaro / EndeavourOS        (sudo pacman -U ...)
#   FocusTimer-<ver>-linux-x64.tar.gz        any distro, per-user install without root    (./install.sh)
#
# Needs the .NET 10 SDK (or newer) and gcc or clang. The .deb needs dpkg-deb; the pacman package needs
# makepkg and a non-root user (on CachyOS: just run this script; on Mint the pacman package is skipped).
#   packaging/build.sh               build everything (runs the tests first)
#   packaging/build.sh --skip-tests
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DIST="$ROOT/dist"
WORK="$ROOT/artifacts/linux"
ID="io.github.dani3lsamir.FocusTimer"
VERSION="$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' "$ROOT/Directory.Build.props")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

pkgbuild_ver="$(sed -n 's/^pkgver=//p' "$ROOT/packaging/arch/PKGBUILD")"
if [ "$pkgbuild_ver" != "$VERSION" ]; then
  echo "Version mismatch: Directory.Build.props says $VERSION, packaging/arch/PKGBUILD says $pkgbuild_ver" >&2
  exit 1
fi
grep -q "<release version=\"$VERSION\"" "$ROOT/packaging/linux/$ID.metainfo.xml" ||
  { echo "Add a <release version=\"$VERSION\"> to packaging/linux/$ID.metainfo.xml" >&2; exit 1; }

rm -rf "$WORK"; mkdir -p "$WORK" "$DIST"

if [ "${1:-}" != "--skip-tests" ]; then
  echo "==> Tests"
  dotnet test --project "$ROOT/tests/FocusTimer.Tests" -c Release
fi

echo "==> Native binary (NativeAOT)"
dotnet publish "$ROOT/src/FocusTimer.Linux" -c Release -r linux-x64 -o "$WORK/publish"
BIN="$WORK/publish/FocusTimer"
if LC_ALL=C readelf -d "$BIN" | grep -qi 'libcoreclr\|libhostfxr'; then
  echo "The binary still needs the .NET runtime (NativeAOT did not run)." >&2; exit 1
fi
GLIBC_MIN="$(objdump -T "$BIN" | grep -o 'GLIBC_[0-9.]*' | sort -uV | tail -1)"
echo "    $(du -h "$BIN" | cut -f1), needs $GLIBC_MIN or newer"

# /usr tree shared by the .deb (the pacman package builds the same tree from packaging/arch/PKGBUILD).
stage() {
  local dest="$1"
  install -Dm755 "$BIN" "$dest/usr/bin/focustimer"
  install -Dm644 "$ROOT/packaging/linux/$ID.desktop" "$dest/usr/share/applications/$ID.desktop"
  install -Dm644 "$ROOT/packaging/linux/$ID.metainfo.xml" "$dest/usr/share/metainfo/$ID.metainfo.xml"
  install -Dm644 "$ROOT/src/FocusTimer.Linux/Assets/focustimer.png" "$dest/usr/share/icons/hicolor/256x256/apps/$ID.png"
}

# ---------------------------------------------------------------- .deb
if command -v dpkg-deb >/dev/null 2>&1; then
  echo "==> .deb (Linux Mint / Ubuntu / Debian)"
  DEB="$WORK/deb"
  stage "$DEB"
  install -d "$DEB/DEBIAN" "$DEB/usr/share/doc/focustimer"
  { echo "Format: https://www.debian.org/doc/packaging-manuals/copyright-format/1.0/"
    echo "Upstream-Name: FocusTimer"
    echo "Source: https://github.com/dani3lsamir/FocusTimer"
    echo
    echo "Files: *"
    echo "Copyright: 2026 dani3lsamir"
    echo "License: MIT"
    sed 's/^$/./; s/^/ /' "$ROOT/LICENSE"
  } > "$DEB/usr/share/doc/focustimer/copyright"
  printf 'focustimer (%s-1) unstable; urgency=low\n\n  * Release %s.\n\n -- dani3lsamir <dani3lsamir@users.noreply.github.com>  %s\n' \
    "$VERSION" "$VERSION" "$(LC_ALL=C date -R)" | gzip -9n > "$DEB/usr/share/doc/focustimer/changelog.Debian.gz"
  cat > "$DEB/DEBIAN/control" <<CONTROL
Package: focustimer
Version: $VERSION-1
Architecture: amd64
Maintainer: dani3lsamir <dani3lsamir@users.noreply.github.com>
Installed-Size: $(du -ks "$DEB/usr" | cut -f1)
Depends: libc6 (>= ${GLIBC_MIN#GLIBC_}), libgtk-3-0t64 | libgtk-3-0, libglib2.0-0t64 | libglib2.0-0, libnotify4
Recommends: libxapp1
Section: utils
Priority: optional
Homepage: https://github.com/dani3lsamir/FocusTimer
Description: Offline Pomodoro timer and kitchen timers
 A small Pomodoro timer that logs your focus time to a CSV file and shows
 daily and weekly goals, a weekly chart and a streak. Several named kitchen
 timers can run at once. Works completely offline.
 .
 Native binary with a GTK 3 interface: it does not need the .NET runtime.
CONTROL
  dpkg-deb --root-owner-group -Zxz --build "$DEB" "$DIST/focustimer_${VERSION}-1_amd64.deb" >/dev/null
  echo "    dist/focustimer_${VERSION}-1_amd64.deb"
else
  echo "==> .deb skipped (dpkg-deb not found)"
fi

# ---------------------------------------------------------------- tar.gz (per-user, any distro)
echo "==> .tar.gz (per-user install)"
TGZ="$WORK/FocusTimer-$VERSION-linux-x64"
install -Dm755 "$BIN" "$TGZ/focustimer"
install -Dm755 "$ROOT/packaging/linux/install.sh" "$TGZ/install.sh"
install -Dm644 "$ROOT/packaging/linux/$ID.desktop" "$TGZ/$ID.desktop"
install -Dm644 "$ROOT/packaging/linux/$ID.metainfo.xml" "$TGZ/$ID.metainfo.xml"
install -Dm644 "$ROOT/src/FocusTimer.Linux/Assets/focustimer.png" "$TGZ/$ID.png"
install -Dm644 "$ROOT/LICENSE" "$TGZ/LICENSE"
tar -C "$WORK" --owner=0 --group=0 -czf "$DIST/FocusTimer-$VERSION-linux-x64.tar.gz" "FocusTimer-$VERSION-linux-x64"
echo "    dist/FocusTimer-$VERSION-linux-x64.tar.gz"

# ---------------------------------------------------------------- pacman (CachyOS / Arch)
if command -v makepkg >/dev/null 2>&1 && [ "$(id -u)" -ne 0 ]; then
  echo "==> pacman package (CachyOS / Arch)"
  ( cd "$ROOT/packaging/arch" && PKGDEST="$DIST" PKGEXT=".pkg.tar.zst" makepkg -f --cleanbuild --nodeps --noconfirm )
  rm -rf "$ROOT/packaging/arch/src" "$ROOT/packaging/arch/pkg"
  ls "$DIST"/focustimer-"$VERSION"-*.pkg.tar.* | sed "s|$ROOT/||; s|^|    |"
else
  echo "==> pacman package skipped (needs makepkg and a non-root user; on CachyOS run: cd packaging/arch && makepkg -si)"
fi

( cd "$DIST" && sha256sum -- *"$VERSION"* > SHA256SUMS )
echo "Done. Packages are in dist/."
