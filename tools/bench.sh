#!/usr/bin/env bash
# Compare the same Vitals scene in JIT and NativeAOT. Run with the window on an
# active display for meaningful frame numbers; the output is JSON plus a
# Markdown table.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
dotnet="${DOTNET:-/usr/local/share/dotnet/dotnet}"
seconds="${BENCH_SECONDS:-10}"
out="${repo}/artifacts/bench"
export SDKROOT="${SDKROOT:-$(xcrun --sdk macosx --show-sdk-path)}"

cd "${repo}"
./tools/check-versions.sh
./tools/pack-local-sdk.sh
mkdir -p "${out}"

"${dotnet}" build src/Pulse.App/Pulse.App.fsproj -c Release -v:minimal

jit="src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App"
"${jit}" bench --seconds "${seconds}" --json > "${out}/jit.json"

if [[ "${BENCH_WATCHDOG:-0}" == "1" ]]; then
  set +e
  PULSE_BENCH_NO_RENDER=1 "${jit}" bench --seconds 1 >/dev/null 2>&1
  watchdog=$?
  set -e
  [[ ${watchdog} -eq 1 ]] || { echo "bench watchdog expected exit 1, got ${watchdog}" >&2; exit 1; }
fi

"${dotnet}" publish src/Pulse.App/Pulse.App.fsproj \
  -c Release -r osx-arm64 -p:PublishAot=true -v:minimal

aot="src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/publish/Pulse.App"
"${aot}" bench --seconds "${seconds}" --json > "${out}/aot.json"

python3 - "${out}" <<'PY'
import json, pathlib, sys
out = pathlib.Path(sys.argv[1])
jit = json.loads((out / "jit.json").read_text())
aot = json.loads((out / "aot.json").read_text())
required = {
    "startup_ms", "rss_mb", "frame_p50_ms", "frame_p95_ms", "frame_p99_ms",
    "fps", "dropped_frames", "aot", "arch", "renderer", "xsg", "seconds",
    "frames",
}
for name, data in (("jit", jit), ("aot", aot)):
    missing = required - data.keys()
    if missing:
        raise SystemExit(f"{name} bench JSON is missing: {sorted(missing)}")
    if data["frames"] <= 0 or data["seconds"] <= 0:
        raise SystemExit(f"{name} bench measured no frames")

rows = [
    ("startup", "startup_ms", "{:.0f} ms"),
    ("RSS", "rss_mb", "{:.1f} MB"),
    ("frame p50", "frame_p50_ms", "{:.2f} ms"),
    ("frame p95", "frame_p95_ms", "{:.2f} ms"),
    ("frame p99", "frame_p99_ms", "{:.2f} ms"),
    ("FPS", "fps", "{:.1f}"),
    ("dropped", "dropped_frames", "{}"),
    ("AOT", "aot", "{}"),
]
print("| Metric | JIT | NativeAOT |")
print("| --- | ---: | ---: |")
for label, key, fmt in rows:
    def value(data):
        v = data[key]
        return fmt.format(v) if key != "aot" else ("yes" if v else "no")
    print(f"| {label} | {value(jit)} | {value(aot)} |")
print()
print(f"Machine: {aot['arch']} · renderer {aot['renderer']} · {aot['seconds']} s · XSG {aot['xsg']}")
PY
