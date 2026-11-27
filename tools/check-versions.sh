#!/usr/bin/env bash
# The SDK pin lives in global.json (for MSBuild) and eng/Versions.props (for
# documentation and future package pins). They must agree.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
sdk="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["msbuild-sdks"]["LibreWPF.Sdk"])' "${repo}/global.json")"
props="$(sed -n 's:.*<LibreWpfVersion>\(.*\)</LibreWpfVersion>.*:\1:p' "${repo}/eng/Versions.props" | head -1)"

if [[ -z "${sdk}" || "${sdk}" != "${props}" ]]; then
  echo "LibreWPF.Sdk version mismatch: global.json='${sdk}' eng/Versions.props='${props}'" >&2
  exit 1
fi

echo "LibreWPF.Sdk ${sdk}"
