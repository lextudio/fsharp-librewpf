#!/usr/bin/env bash
# Regenerate the logo PNG, social preview, and macOS icon from the SVGs.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
cd "${repo}"

rsvg-convert -w 1024 -h 1024 assets/logo.svg -o assets/logo-1024.png
rsvg-convert -w 1280 -h 640 assets/social-preview.svg -o assets/social-preview.png

tmp="$(mktemp -d)"
trap 'rm -rf "${tmp}"' EXIT
iconset="${tmp}/Pulse.iconset"
mkdir -p "${iconset}"
for pair in \
  '16 icon_16x16' '32 icon_16x16@2x' '32 icon_32x32' '64 icon_32x32@2x' \
  '128 icon_128x128' '256 icon_128x128@2x' '256 icon_256x256' \
  '512 icon_256x256@2x' '512 icon_512x512' '1024 icon_512x512@2x'; do
  size=${pair%% *}
  name=${pair#* }
  sips -z "${size}" "${size}" assets/logo-1024.png --out "${iconset}/${name}.png" >/dev/null
done
iconutil -c icns "${iconset}" -o assets/Pulse.icns
