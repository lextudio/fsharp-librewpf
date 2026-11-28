#!/usr/bin/env bash
# Pixel parity for the deterministic frozen scene.
#
# The same capture must be byte-identical between two runs of the same mode,
# and JIT vs NativeAOT must differ only by the runtime-mode label (the badge in
# the header and the "JIT · Arm64 · …" line). Everything else is compared
# exactly, with a small allowance for those two labels.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
dotnet="${DOTNET:-/usr/local/share/dotnet/dotnet}"
export SDKROOT="${SDKROOT:-$(xcrun --sdk macosx --show-sdk-path)}"

cd "${repo}"

if ! command -v magick >/dev/null 2>&1 || ! command -v compare >/dev/null 2>&1; then
    echo "pixel-parity: ImageMagick (magick, compare) is required" >&2
    exit 2
fi

out="${PIXEL_OUT:-artifacts/pixels}"
max_diff="${PIXEL_MAX_DIFF:-2000}"
max_rmse="${PIXEL_MAX_RMSE:-0.02}"
mkdir -p "${out}"

./tools/check-versions.sh
./tools/pack-local-sdk.sh

"${dotnet}" build src/Pulse.App/Pulse.App.fsproj -c Release -v:minimal

jit="src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App"
"${jit}" capture "${out}/jit.png" --freeze
"${jit}" capture "${out}/jit2.png" --freeze
"${jit}" capture "${out}/jit-focus.png" --freeze --focus

"${dotnet}" publish src/Pulse.App/Pulse.App.fsproj \
    -c Release -r osx-arm64 -p:PublishAot=true -v:minimal

aot="src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/publish/Pulse.App"
"${aot}" capture "${out}/aot.png" --freeze

# ImageMagick's compare exits 1 when the images differ, which is the normal
# case here, and 0 when they match. Anything else, or empty/non-numeric output,
# is a real failure and must not be read as "0 differing pixels".
metric_line () {
    local metric="$1" a="$2" b="$3" output status
    output="$(compare -metric "${metric}" "${a}" "${b}" null: 2>&1)"
    status=$?

    if [ "${status}" -ge 2 ] || [ -z "${output}" ]; then
        echo "pixel-parity: ${metric} comparison failed (status ${status}): ${output}" >&2
        exit 1
    fi

    printf '%s\n' "${output}"
}

image_size () {
    local value
    value="$(identify -format '%w %h' "$1" 2>/dev/null || true)"

    if ! [[ "${value}" =~ ^[0-9]+\ [0-9]+$ ]]; then
        echo "pixel-parity: cannot read image size: $1" >&2
        exit 1
    fi

    printf '%s\n' "${value}"
}

pixels () {
    local line value
    line="$(metric_line AE "$1" "$2")" || exit 1
    value="$(printf '%s\n' "${line}" | awk 'NR == 1 { print $1 }')"

    if ! [[ "${value}" =~ ^[0-9]+([.][0-9]+)?([eE][+-]?[0-9]+)?$ ]]; then
        echo "pixel-parity: unexpected AE output: ${line}" >&2
        exit 1
    fi

    printf '%s\n' "${value}"
}

rmse () {
    local line value
    line="$(metric_line RMSE "$1" "$2")" || exit 1
    value="$(printf '%s\n' "${line}" | sed -n 's/.*(\([0-9.eE+-]*\)).*/\1/p')"

    if [ -z "${value}" ]; then
        echo "pixel-parity: unexpected RMSE output: ${line}" >&2
        exit 1
    fi

    printf '%s\n' "${value}"
}

jit_size="$(image_size "${out}/jit.png")"
jit2_size="$(image_size "${out}/jit2.png")"
aot_size="$(image_size "${out}/aot.png")"

if [ "${jit_size}" != "${jit2_size}" ] || [ "${jit_size}" != "${aot_size}" ]; then
    echo "FAIL: capture sizes differ: jit=${jit_size} jit2=${jit2_size} aot=${aot_size}" >&2
    exit 1
fi

same="$(pixels "${out}/jit.png" "${out}/jit2.png")"
diff="$(pixels "${out}/jit.png" "${out}/aot.png")"
error="$(rmse "${out}/jit.png" "${out}/aot.png")"

echo "same-mode differing pixels: ${same} (require 0)"
echo "JIT/AOT differing pixels:   ${diff} (limit ${max_diff})"
echo "JIT/AOT RMSE:               ${error} (limit ${max_rmse})"

if ! awk -v value="${same}" 'BEGIN { exit !(value == 0) }'; then
    echo "FAIL: repeated captures of the same mode are not pixel-identical" >&2
    exit 1
fi

if ! awk -v value="${diff}" -v limit="${max_diff}" 'BEGIN { exit !(value <= limit) }' ||
    ! awk -v value="${error}" -v limit="${max_rmse}" 'BEGIN { exit !(value <= limit) }'; then
    echo "FAIL: JIT/AOT captures differ beyond the runtime-label allowance" >&2
    magick "${out}/jit.png" "${out}/aot.png" \
        -compose difference -composite -alpha off \
        -threshold 2% -trim -format 'difference bbox: %wx%h+%X+%Y\n' info: >&2 || true
    exit 1
fi

# The keyboard focus ring: forced on with --focus, it must change some pixels, only a few of
# them, and only inside the toolbar (the top fifth of the image).
focus_max="${PIXEL_FOCUS_MAX:-4000}"
focus="$(pixels "${out}/jit.png" "${out}/jit-focus.png")"
read -r width height <<< "${jit_size}"
focus_box="$(magick "${out}/jit.png" "${out}/jit-focus.png" \
    -compose difference -composite -alpha off -threshold 2% -trim \
    -format '%h %Y' info: 2>/dev/null || true)"
read -r box_height box_top <<< "${focus_box}"
echo "focus ring differing pixels: ${focus} (1..${focus_max}), box height ${box_height:-?}, top ${box_top:-?}"

if ! awk -v value="${focus}" -v limit="${focus_max}" 'BEGIN { exit !(value >= 1 && value <= limit) }'; then
    echo "FAIL: the focus ring changed ${focus} pixels" >&2
    exit 1
fi

if [ -z "${box_height:-}" ] || ! awk -v h="${box_height}" -v y="${box_top}" -v total="${height}" \
    'BEGIN { exit !(y + h <= total / 5) }'; then
    echo "FAIL: the focus ring changed pixels outside the toolbar" >&2
    exit 1
fi

echo "PASS"
