#!/usr/bin/env bash
# Restore the opt-in DevFlow packages from lextudio GitHub Packages. The token
# needs read:packages: `gh auth refresh -h github.com -s read:packages`.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
dotnet="${DOTNET:-/usr/local/share/dotnet/dotnet}"
export GITHUB_TOKEN="${GITHUB_TOKEN:-$(gh auth token)}"

if [[ -z "${GITHUB_TOKEN}" ]]; then
  echo "GITHUB_TOKEN is not set; run: gh auth refresh -h github.com -s read:packages" >&2
  exit 1
fi

cd "${repo}"
"${dotnet}" restore src/Pulse.App/Pulse.App.fsproj \
  --configfile NuGet.github.config \
  -p:UseDevFlow=true \
  -p:DevFlowVersion="${DevFlowVersion:-0.3.2-preview.13}"
