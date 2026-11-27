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

> Status: **M0 core proven, M1 Vitals shell + M2 sensors in progress**. The F#
> app builds, publishes with NativeAOT on macOS arm64, and `Pulse check` passes
> in both builds. The Vitals layout, CPU gauge, silicon die, memory bar, CPU
> history, frame panel, network, and root-volume storage are in place. The
> Aero2 micro-theme and the next package publish are still open; see
> [`docs/design.md`](docs/design.md) and
> [`docs/fsharp-xsg-notes.md`](docs/fsharp-xsg-notes.md).

![Pulse Vitals](docs/screenshots/vitals-m1.png)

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

```text
┌────────────────────────────────────────────────────────────────────────────┐
│ PULSE   SYSTEM VITALS      [XSG] [AOT] [arm64]        14:32:07  up 3d 04h │
├──────────────────────┬────────────────────────────────┬────────────────────┤
│  CPU  42%            │  CPU HISTORY                   │  MEMORY 11.2/16 GB │
│  ◜◝◜◝  gauge          │  ╭──────────────────────────╮  │  ███████░░░        │
│  load 2.4 1.9 1.7    │  │      ╱╲    ╱╲            │  │  wired 3.1 GB      │
│                      │  │  ╱╲╱  ╲╱╲╱  ╲           │  │  compressed 0.8 GB │
│  SILICON             │  ╰──────────────────────────╯  │  NETWORK           │
│  ┌───┐ ┌───┐         │  P0 P1 P2 P3 P4 P5  E0..E3     │  ↓ 12.4 MB/s       │
│  │P0 │ │P1 │  ...    │  ██ ██ ██ ██ ██ ██  ██ ██     │  ↑  0.8 MB/s       │
│  └───┘ └───┘         │                                │                    │
│                      │  FRAME TIME                    │  APP / GC          │
│                      │  ╱╲╱╲╱╲╱╲ 16.7ms ─────────    │  RSS 52 MB         │
│                      │  p50 3.1  p95 5.4  p99 8.2    │  alloc 0.4 KB/fr   │
├──────────────────────┴────────────────────────────────┴────────────────────┤
│ 60.0 fps · 0 dropped · UI 1.8 ms · draw 2.3 ms · no BAML                   │
└────────────────────────────────────────────────────────────────────────────┘
```

Three views: **Vitals**, **Silicon** (large per-core die map), and **Proof**
(runtime facts and self-check). See the design document for the full
experience.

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

The F# tool is not yet present in the published SDK package, so M0 builds it
from the LibreWPF checkout and points the SDK at it:

```bash
./tools/build-local-fsharp-tool.sh
dotnet build
dotnet publish src/Pulse.App -c Release -r osx-arm64 -p:PublishAot=true
```

Two F# path gaps found while building this app are fixed in LibreWPF commit
`52ba6e5cc` and covered by its translation tests: byte arguments in
`Color.FromArgb`/`FromRgb` are now cast, and the tool receives the XSG feature
and theme properties through `--properties`. The published
`LibreWPF.Sdk 0.1.0-preview.69.70.1` predates both; the local tool override
carries the printer fix until the next publish, while the strict AOT switch and
an F#-registered Aero2 theme wait for that publish.

`tools/build-local-fsharp-tool.sh` writes a git-ignored `local.props` with the
tool path. This is a temporary M0 bridge; the next LibreWPF publish should
carry `tools/xsg-fsharp` and the override can go away.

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
| `src/Pulse.App/` | XAML shell, F# entry point, `check` / `bench` / `capture`. |
| `tests/Pulse.Tests/` | Unit tests for the metric layer. |

## Licence

MIT. LibreWPF, LibreWinForms, ProGPU, and FSharp.Core are consumed as packages;
see their own licences. The theme in this repository is original and does not
copy the in-box Aero2 dictionaries.
