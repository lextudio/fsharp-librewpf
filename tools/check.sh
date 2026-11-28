#!/usr/bin/env bash
# The M0 acceptance gate: JIT build + check, then NativeAOT publish + check.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
dotnet="${DOTNET:-/usr/local/share/dotnet/dotnet}"
export SDKROOT="${SDKROOT:-$(xcrun --sdk macosx --show-sdk-path)}"

cd "${repo}"
./tools/check-versions.sh
./tools/check-design.sh

# Always repack: the local SDK must reflect the current LibreWPF checkout, not
# a feed left from an earlier iteration.
./tools/pack-local-sdk.sh

"${dotnet}" build src/Pulse.App/Pulse.App.fsproj -c Release -v:minimal

jit="src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App"
"${jit}" check

"${dotnet}" publish src/Pulse.App/Pulse.App.fsproj \
  -c Release -r osx-arm64 -p:PublishAot=true -v:minimal

aot="src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/publish/Pulse.App"
"${aot}" check
