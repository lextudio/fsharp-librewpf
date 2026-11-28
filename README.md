<p align="center">
  <img src="assets/logo-1024.png" width="112" alt="Pulse logo" />
</p>

<h1 align="center">Pulse</h1>

<p align="center">
  <b>A native F# instrument for LibreWPF.</b><br />
  System vitals on top, LibreWPF's own runtime and rendering vitals below.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/F%23-22D3EE?style=flat-square" alt="F#" />
  <img src="https://img.shields.io/badge/XSG-compiled-A78BFA?style=flat-square" alt="XSG" />
  <img src="https://img.shields.io/badge/NativeAOT-macOS%20arm64-0EA5E9?style=flat-square" alt="NativeAOT" />
  <img src="https://img.shields.io/badge/LibreWPF-preview.69.70.1-6C839E?style=flat-square" alt="LibreWPF" />
  <img src="https://img.shields.io/badge/license-MIT-A3E635?style=flat-square" alt="MIT" />
</p>

This repository is both a showcase and an acceptance application: if F# XAML
compilation, compiled bindings, an XSG theme, custom drawing, or NativeAOT
regress, `Pulse check` should say so.

> Status: **Vitals, Silicon and Proof views on a macOS design system.** The F# app
> builds, publishes with NativeAOT on macOS arm64, and `Pulse check` passes in both
> builds. The UI follows [`docs/design-system.md`](docs/design-system.md): measured macOS
> system colours, your accent colour, SF Pro / SF Mono, an instrument-panel layout, and
> Auto / Light / Dark appearance. Also in place: continuous chart scrolling, hover
> readouts, pause-on-Space, the F#-compiled Aero2 micro-theme, deterministic frozen
> captures, record/replay JSON, a JIT/AOT benchmark, and a JIT/AOT pixel parity gate.
> Local iteration uses `artifacts/local-feed`; the published closure still predates the F#
> target fixes and the macOS window work (title-bar fusion, material backdrop, real font
> weights), so Pulse keeps a normal title bar and Regular weight until the next LibreWPF
> publish. See [`docs/design.md`](docs/design.md),
> [`docs/design-system.md`](docs/design-system.md),
> [`docs/fsharp-xsg-notes.md`](docs/fsharp-xsg-notes.md), and
> [`docs/pixels.md`](docs/pixels.md).

![Pulse Vitals](docs/screenshots/vitals-frozen.png)

## Branding

- `assets/logo.svg` — vector mark; `assets/logo-1024.png` — rendered mark.
- `assets/social-preview.png` — 1280×640 repository preview.
- `assets/Pulse.icns` — macOS app icon for the future `.app` bundle.
- `tools/make-assets.sh` — regenerate all of the above with `rsvg-convert`,
  `sips`, and `iconutil`.

## Why this exists

LibreWPF can run a WPF-style application on macOS without a JIT, without BAML,
and without `System.Xaml` at run time. F# is the newest language on that path:
`LibreWPF.Xaml.FSharp.Tool` runs the XAML source generator over the project's
references and emits F# classes that build their trees in their constructors.

Pulse makes those claims visible:

- **F# everywhere**: metrics, view models, charts, P/Invoke, entry point.
- **XSG**: every XAML file compiles to F#; bindings under `x:DataType` are
  early-bound descriptors, not reflection.
- **NativeAOT**: one native executable, no JIT, measured startup, memory, and
  frame time.
- **ProGPU**: custom-drawn 60/120 Hz charts, no chart library.
- **macOS**: Mach, `sysctl`, and interface counters read directly.

## The dashboard

A toolbar with a segmented view switch (**Vitals | Silicon | Proof**), a status chip
(`LIVE` / `PAUSED` / `FROZEN`), the runtime mode (`JIT` / `AOT`), the frame rate and an
`Auto | Light | Dark` appearance switch; panels below on a 12-column grid; a 22 pt status
bar at the bottom.

- **Vitals**: CPU gauge, CPU history, memory strata, a compact per-core Silicon map, frame
  time and runtime facts.
- **Silicon**: a large per-core die map plus a 60-second per-core heatmap.
- **Proof**: runtime facts and the self-check, including the AOT verdict.

Keys: `1` / `2` / `3` switch views, `Tab` to a switch then arrows / Home / End move it,
`Space` pauses. The switches are custom controls with the Value pattern (read the selected
label, set it by label) and an accessible name. The appearance follows the system by default; your choice is saved in
`~/Library/Application Support/Pulse/settings.json`, and the system accent colour and
appearance are re-read on every sensor sample, so changing them while Pulse runs recolours
the app.

![Pulse Silicon](docs/screenshots/silicon-frozen.png)

![Pulse Proof](docs/screenshots/proof-frozen.png)

## Build

Requirements: macOS on Apple silicon, .NET 11 SDK at
`/usr/local/share/dotnet`, and access to the LibreWPF preview packages.

The preview closure is currently consumed from the OpenDevelop local feed on
this workstation:

```bash
# from this repository
../OpenDevelop/artifacts/openavalon-feed
```

`NuGet.config` points there. A GitHub Packages configuration for CI and public
contributors is in `NuGet.github.config`.

The published SDK package predates the F# tool and target fixes. For local
iteration, pack the current LibreWPF SDK into `artifacts/local-feed` at the
version pinned in `global.json`:

```bash
./tools/pack-local-sdk.sh
dotnet build
dotnet publish src/Pulse.App -c Release -r osx-arm64 -p:PublishAot=true
```

`pack-local-sdk.sh` builds the F# tool, packs the SDK, installs it into the
repository-local package cache through a normal restore, and forces the app
restore. `NuGet.config` maps `LibreWPF.Sdk` only to that local feed; the other
closure packages still come from OpenDevelop's feed. `tools/check.sh` always
runs the packer before the JIT/AOT checks, so it cannot reuse a stale local SDK.

Two F# path gaps found while building this app are fixed in LibreWPF commit
`52ba6e5cc` and covered by its translation tests: byte arguments in
`Color.FromArgb`/`FromRgb` are now cast, and the tool receives the XSG feature
and theme properties through `--properties`. The published
`LibreWPF.Sdk 0.1.0-preview.69.70.1` predates both. The local SDK pack carries
the fixes now, so `LibreWpfXsgAotStrict` and the F#-registered Aero2 Window
template are active in local JIT and AOT builds; the public
`NuGet.github.config` path waits for the next publish.

`tools/build-local-fsharp-tool.sh` is only a fallback tool-only bridge now. The
local SDK package already contains `tools/xsg-fsharp`; the next LibreWPF publish
makes both bridges unnecessary.

## App bundle

After an AOT publish, wrap the output in a minimal `.app` with the Pulse icon:

```bash
./tools/make-app.sh
open artifacts/Pulse.app
```

The bundle is for local use: the apphost is linker-signed ad-hoc by the
toolchain, and the bundle is not notarized. The icon is `assets/Pulse.icns`;
the bundle identifier is `com.lextudio.pulse`. A release bundle should prune
the static libraries and build-only files from the publish output.

## DevFlow

The LibreWPF DevFlow agent is opt-in and comes from lextudio GitHub Packages:

```bash
export GITHUB_TOKEN=$(gh auth token)      # needs read:packages
./tools/restore-devflow.sh
dotnet build src/Pulse.App -c Release -p:UseDevFlow=true --no-restore
PULSE_DEVFLOW=5123 src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App
```

It serves the live UI tree and a real window screenshot:

```bash
curl http://127.0.0.1:5123/api/v1/ui/tree
curl -o pulse-devflow.png http://127.0.0.1:5123/api/v1/ui/screenshot
```

Verified in both the JIT and the 48 MB NativeAOT build: the tree and
screenshot endpoints return 200. See [`docs/devflow.md`](docs/devflow.md) for
the AOT publish and the known `agent/status` gap.

![DevFlow screenshot of the AOT build](docs/screenshots/vitals-aot-devflow.png)

## Measure it

```bash
./tools/bench.sh
```

It packs the local SDK, runs the same Vitals scene in JIT and NativeAOT for
`BENCH_SECONDS` (default 10), writes `artifacts/bench/{jit,aot}.json`, and
prints a Markdown table. Use an active display; an occluded window reports
startup-sized frame intervals.

## Frozen capture

For deterministic screenshots and pixel comparison, `capture` accepts a frozen
scene where sampling, scroll, and the breathe animation are stopped, CPU/frame/
memory values are set to a deterministic sample, and the window is borderless:

```bash
src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App \
  capture docs/screenshots/vitals-frozen.png --freeze

src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App \
  capture docs/screenshots/silicon-frozen.png --freeze --view silicon
```

`--view vitals|silicon|proof` selects the view (default Vitals). `--focus` forces the keyboard
focus ring on the view switch so it can be captured and gated:

![Keyboard focus ring on the view switch](docs/screenshots/vitals-focus-frozen.png) The same
command works on the AOT publish output.

## Pixel parity

```bash
./tools/pixel-parity.sh
```

Builds and captures the frozen scene in JIT and NativeAOT. Two runs of the same
mode must be exactly identical; JIT vs AOT may differ only by the runtime-mode
label (`JIT`/`AOT` badge and subtitle), within a documented pixel/RMSE
allowance. The same script also captures the frozen scene with the focus ring forced on and
requires it to change a few pixels, all inside the toolbar. See `docs/pixels.md`.

## Record and replay

```bash
Pulse.App record --out artifacts/recording.json --seconds 10
Pulse.App replay artifacts/recording.json
```

The recording is a versioned JSON stream of `MetricsSnapshot` values written
with `Utf8JsonWriter`; replay feeds them through the same controller without
sensors. This is the base for deterministic runs and future pixel comparison.

## Verify

```bash
dotnet run --project src/Pulse.App -c Release -- check
```

The AOT build is the one that matters:

```bash
dotnet publish src/Pulse.App -c Release -r osx-arm64 -p:PublishAot=true
src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/publish/Pulse.App check
```

Capturing the app's own window (no Screen Recording permission needed):

```bash
src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App capture /tmp/pulse.png
```

Full gate:

```bash
./tools/check.sh          # design gate + JIT + NativeAOT self-check
./tools/bench.sh          # JIT/AOT benchmark table
./tools/pixel-parity.sh   # deterministic frozen-scene parity
```

M0 check output (AOT, 2026-11-27):

```text
ok   window template: Border
ok   window has layout
ok   named chart field exists
ok   named chart has layout
ok   chart rendered
ok   gauge rendered
ok   die rendered
ok   memory bar rendered
ok   frame graph rendered
ok   runtime badge
ok   compiled binding path
ok   compiled binding descriptor
ok   cpu text updated
ok   memory text updated
binding path='(0)' parameters=1
dynamic-code-supported=False dynamic-code-compiled=False
PASS
```

## Layout

| Path | Purpose |
| --- | --- |
| `docs/design.md` | Product, architecture, constraints, milestones. |
| `docs/fsharp-xsg-notes.md` | What the F# XSG path does and does not support today. |
| `docs/benchmarks.md` | Measurement method and recorded results. |
| `src/Pulse.Metrics/` | macOS sensors and pure metric types; no WPF. |
| `src/Pulse.UI/` | View models and custom-drawn controls; referenced by XAML. |
| `src/Pulse.Theme/` | F#-compiled Aero2 micro-theme, registered as `PresentationFramework.Aero2`. |
| `src/Pulse.App/` | XAML shell, F# entry point, `check` / `bench` / `capture`. |
| `tests/Pulse.Tests/` | Unit tests for the metric layer. |

## Licence

MIT. LibreWPF, LibreWinForms, ProGPU, and FSharp.Core are consumed as packages;
see their own licences. The theme in this repository is original and does not
copy the in-box Aero2 dictionaries.
