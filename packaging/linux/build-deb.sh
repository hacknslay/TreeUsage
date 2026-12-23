#!/usr/bin/env bash
# Builds self-contained Debian packages of TreeUsage (no .NET installation needed on the target).
#
#   packaging/linux/build-deb.sh            # amd64 and arm64
#   packaging/linux/build-deb.sh amd64      # only amd64
#
# Output: artifacts/treeusage_<version>_<arch>.deb (version from Directory.Build.props).
# Needs the .NET 8 SDK and dpkg-deb. Environment:
#   OUT_DIR          output folder (default: <repo>/artifacts)
#   DEB_MAINTAINER   Maintainer field (default: Torsten Wöbke <18185942+hacknslay@users.noreply.github.com>)
#   SOURCE_DATE_EPOCH  timestamp of the packaged files (default: time of the last commit)
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT_DIR="${OUT_DIR:-$ROOT/artifacts}"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/Directory.Build.props" | head -n1)"
MAINTAINER="${DEB_MAINTAINER:-Torsten Wöbke <18185942+hacknslay@users.noreply.github.com>}"
export SOURCE_DATE_EPOCH="${SOURCE_DATE_EPOCH:-$(git -C "$ROOT" log -1 --format=%ct 2>/dev/null || date +%s)}"

# Runtime libraries of a self-contained .NET 8 app plus Avalonia/X11 and SkiaSharp (fontconfig).
# ICU has a versioned package name per release (Debian 11-14, Ubuntu 20.04-26.04).
DEPENDS="libc6, libgcc-s1, libstdc++6, zlib1g, libicu78 | libicu76 | libicu74 | libicu72 | libicu70 | libicu67 | libicu66, libfontconfig1, libx11-6, libice6, libsm6"

if [[ -z "$VERSION" ]]; then
  echo "error: <Version> not found in Directory.Build.props" >&2
  exit 1
fi

archs=("$@")
if [[ ${#archs[@]} -eq 0 ]]; then
  archs=(amd64 arm64)
fi

mkdir -p "$OUT_DIR"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

for arch in "${archs[@]}"; do
  case "$arch" in
    amd64) rid=linux-x64 ;;
    arm64) rid=linux-arm64 ;;
    *) echo "error: unsupported architecture '$arch' (amd64, arm64)" >&2; exit 1 ;;
  esac

  echo "==> TreeUsage $VERSION for $arch ($rid)"
  pkg="$work/$arch"
  app="$pkg/opt/treeusage"

  dotnet publish "$ROOT/src/TreeUsage.App/TreeUsage.App.csproj" \
    -c Release -r "$rid" --self-contained true \
    -p:DebugType=None -p:DebugSymbols=false \
    -o "$app" --nologo -v quiet

  # Launcher, menu entry, icons, license
  mkdir -p "$pkg/usr/bin" "$pkg/usr/share/applications" "$pkg/usr/share/doc/treeusage" \
           "$pkg/usr/share/icons/hicolor/scalable/apps"
  ln -s /opt/treeusage/TreeUsage.App "$pkg/usr/bin/treeusage"
  install -m 644 "$ROOT/packaging/linux/treeusage.desktop" "$pkg/usr/share/applications/treeusage.desktop"
  install -m 644 "$ROOT/packaging/linux/icons/treeusage.svg" "$pkg/usr/share/icons/hicolor/scalable/apps/treeusage.svg"
  for size in 16 24 32 48 64 128 256; do
    dir="$pkg/usr/share/icons/hicolor/${size}x${size}/apps"
    mkdir -p "$dir"
    install -m 644 "$ROOT/packaging/linux/icons/treeusage-$size.png" "$dir/treeusage.png"
  done
  install -m 644 "$ROOT/packaging/linux/copyright" "$pkg/usr/share/doc/treeusage/copyright"
  {
    echo "treeusage ($VERSION) unstable; urgency=medium"
    echo
    echo "  * Release $VERSION. The changes are listed in CHANGELOG.md of the source."
    echo
    echo " -- $MAINTAINER  $(date -u -R -d "@$SOURCE_DATE_EPOCH")"
  } | gzip -9n > "$pkg/usr/share/doc/treeusage/changelog.gz"

  # Normalized permissions: directories 755, files 644, executables 755.
  find "$pkg" -type d -exec chmod 755 {} +
  find "$pkg" -type f -exec chmod 644 {} +
  chmod 755 "$app/TreeUsage.App"
  [[ -f "$app/createdump" ]] && chmod 755 "$app/createdump"

  installed_size="$(du -sk --exclude=DEBIAN "$pkg" | cut -f1)"
  mkdir -p "$pkg/DEBIAN"
  cat > "$pkg/DEBIAN/control" <<CONTROL
Package: treeusage
Version: $VERSION
Architecture: $arch
Maintainer: $MAINTAINER
Installed-Size: $installed_size
Depends: $DEPENDS
Section: utils
Priority: optional
Description: disk usage analyzer with tree, pie, bar and treemap views
 TreeUsage scans a folder or drive and shows which folders and files use
 the space: a directory tree with sizes and percentages, pie, bar and
 treemap charts, statistics by file type and age, the largest files and a
 history of earlier scans. Files can be moved to the trash.
 .
 The package contains its own .NET runtime.
CONTROL
  chmod 644 "$pkg/DEBIAN/control"

  # Reproducible file times.
  find "$pkg" -exec touch -h -d "@$SOURCE_DATE_EPOCH" {} +

  deb="$OUT_DIR/treeusage_${VERSION}_${arch}.deb"
  dpkg-deb --root-owner-group -Zxz --build "$pkg" "$deb" >/dev/null
  echo "    $deb ($(du -h "$deb" | cut -f1))"
done
