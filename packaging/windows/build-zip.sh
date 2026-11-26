#!/usr/bin/env bash
# Builds the portable Windows ZIP on Linux (cross publish; the installer needs Windows,
# see build-windows.ps1). Output: artifacts/TreeUsage-<version>-win-x64.zip
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT_DIR="${OUT_DIR:-$ROOT/artifacts}"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/Directory.Build.props" | head -n1)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

echo "==> TreeUsage $VERSION for win-x64 (ZIP)"
dotnet publish "$ROOT/src/TreeUsage.App/TreeUsage.App.csproj" \
  -c Release -r win-x64 --self-contained true \
  -p:DebugType=None -p:DebugSymbols=false \
  -o "$work/TreeUsage" --nologo -v quiet
cp "$ROOT/LICENSE" "$work/TreeUsage/LICENSE.txt"

mkdir -p "$OUT_DIR"
zip_file="$OUT_DIR/TreeUsage-$VERSION-win-x64.zip"
rm -f "$zip_file"
(cd "$work/TreeUsage" && zip -qrX "$zip_file" .)
echo "    $zip_file ($(du -h "$zip_file" | cut -f1))"
