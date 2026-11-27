#!/usr/bin/env bash
# Wrap the AOT publish output in a minimal macOS .app bundle with the Pulse
# icon. Run `dotnet publish ... -p:PublishAot=true` first.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
app="${1:-${repo}/artifacts/Pulse.app}"
publish="${repo}/src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/publish"

case "${app}" in
  *.app) ;;
  *) echo "output path must end in .app: ${app}" >&2; exit 1 ;;
esac

if [[ "${app}" == "/" || "${app}" == "${HOME}" || "${app}" == "${repo}" ]]; then
  echo "refusing to remove ${app}" >&2
  exit 1
fi

if [[ ! -x "${publish}/Pulse.App" ]]; then
  echo "missing ${publish}/Pulse.App; publish the AOT build first" >&2
  exit 1
fi

rm -rf "${app}"
mkdir -p "${app}/Contents/MacOS" "${app}/Contents/Resources"
cp -R "${publish}/." "${app}/Contents/MacOS/"
cp "${repo}/assets/Pulse.icns" "${app}/Contents/Resources/Pulse.icns"

cat > "${app}/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key><string>en</string>
  <key>CFBundleDisplayName</key><string>Pulse</string>
  <key>CFBundleExecutable</key><string>Pulse.App</string>
  <key>CFBundleIconFile</key><string>Pulse</string>
  <key>CFBundleIdentifier</key><string>com.lextudio.pulse</string>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>CFBundleName</key><string>Pulse</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>0.1.0</string>
  <key>CFBundleVersion</key><string>1</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST

plutil -lint "${app}/Contents/Info.plist" >/dev/null
echo "${app}"
