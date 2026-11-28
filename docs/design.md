# Pulse — design

Status: accepted for M0 (feasibility spike). Last updated: 2026-11-27.

Pulse is a F# WPF-style application for LibreWPF on macOS. It is a system
monitor and a LibreWPF runtime instrument at the same time: the upper half of
the window shows the machine's vitals, the lower half shows the application's
own startup, memory, frame time, allocation rate, and the fact that it is
running as NativeAOT without BAML.

The repository is deliberately also an acceptance application. `Pulse check`
must fail when the F# XAML compilation path, compiled bindings, the XSG theme,
custom drawing, or NativeAOT stops working.

## 1. Product

Name: **Pulse**. Short, fits the waveform motif, and describes the intent.

Tagline: *System vitals. Runtime proof.*

### 1.1 Vitals

- **CPU**: total utilisation, 1/5/15 minute load average, per-core load.
- **Silicon**: an Apple-silicon-inspired die map. Performance and efficiency
  cores are separate clusters; each core glows with its load. This is the
  signature visual, not a generic bar chart.
- **CPU history**: a large area chart, 180 one-second samples, continuously
  scrolling at display refresh.
- **Memory**: wired, compressed, active, inactive, free, plus swap. A compact
  donut or stacked strata.
- **Network**: receive and transmit rates from interface counters.
- **Storage**: root volume capacity. Throughput is a later, optional IOKit
  sensor.
- **Frame time**: a seismograph around the display's frame budget with
  p50/p95/p99, dropped frames, UI-thread time, and total draw time.
- **App / GC / runtime**: RSS, managed heap, GC counts, allocations per second
  and per frame, thread count, startup time, binary size, renderer mode.

### 1.2 Silicon

A larger die view and a 60-second per-core history heatmap. It exists to show
that the custom drawing pipeline can animate many independent marks without a
chart library. `CoreHeatmap` draws one row per core and one column per sample,
newest on the right, using the same load palette as `SiliconDie`.

### 1.3 Proof

A quiet grid of runtime facts:

- `RuntimeFeature.IsDynamicCodeSupported` and `IsDynamicCodeCompiled`.
- XSG: compiled bindings; a binding whose path is an early-bound descriptor.
- Theme: whether the XSG-compiled theme supplied the window template.
- Renderer mode from `LibreWPF.RequestedRendererMode`, plus whether the build
  selected `ManagedPortable` or `NativeMilWgpu`.
- Entry assembly, process path, architecture, macOS version.
- Startup time, RSS, binary size, XSG-generated file count (where available).
- A `Run self-check` action that prints PASS/FAIL into the window.

### 1.4 Interaction

- Hover a chart: crosshair and a readout drawn in the chart, not a `Popup`.
- Click a chart: freeze the scrolling window; Esc resumes.
- `Space`: pause/resume sampling.
- `1`, `2`, `3`: Vitals / Silicon / Proof.
- `C`: capture the window as PNG.
- `B`: run the deterministic benchmark.
- `F`: freeze/unfreeze animation for screenshots.

Keyboard handling is imperative F#; no XAML event attributes, because the F#
printer resolves those by reflection over the run-time type.

### 1.5 Visual language

Near-black instrument panel, one-pixel borders, small uppercase labels,
monospaced numbers, sparse accent colour.

| Token | Value |
| --- | --- |
| Background | `#05070D` |
| Panel | `#0D1424` |
| Border | `#1C2B45` |
| Text | `#E6F1FF` |
| Dim text | `#6C839E` |
| Cyan | `#22D3EE` |
| Violet | `#A78BFA` |
| Lime | `#A3E635` |
| Amber | `#FBBF24` |
| Rose | `#FB7185` |

Fonts: Helvetica Neue for labels, Menlo for values and charts. No bundled
font in M0, so font loading cannot become an AOT variable.

Motion is limited to information: value easing, continuous chart scroll, a
pulse on the newest sample, and one slow scanline. No decorative particle
systems in the monitor views. A separate stress view may come later, after the
frame instrumentation exists to judge it.

## 2. Architecture

```text
fsharp-librewpf/
├─ global.json                  SDK and LibreWPF.Sdk pin
├─ NuGet.config                 local OpenDevelop feed (M0)
├─ NuGet.github.config          GitHub Packages feed (CI / public)
├─ Directory.Build.props
├─ local.props                  git-ignored local tool/feed overrides
├─ eng/Versions.props
├─ src/
│  ├─ Pulse.Metrics/            net10.0, no WPF
│  ├─ Pulse.UI/                 net10.0-windows, controls + view models
│  ├─ Pulse.Theme/              net10.0-windows, XAML-only XSG theme (M1)
│  └─ Pulse.App/                WinExe, XAML shell + entry point
├─ tests/Pulse.Tests/
├─ tools/
├─ docs/
└─ .github/workflows/
```

### 2.1 Why these projects

The split is forced by the current F# XSG tool, not by taste.

The F# tool builds a temporary C# compilation from `@(ReferencePath)` and runs
the XAML generator over it. The project's own source is not part of that
compilation. Therefore:

- any type named by XAML (`x:DataType`, a custom control, a converter) must
  live in an assembly that is already built and referenced;
- `Pulse.App` contains only XAML and entry-point code;
- `Pulse.UI` owns view models and custom controls;
- `Pulse.Theme` is XAML-only and references no application types;
- `Pulse.Metrics` has no WPF dependency, so its tests run without a window.

The App project's XAML must not reference another App-project type. Views are
therefore laid out in one XAML file and switched with `Visibility`, or created
in F# and inserted into a `Grid`. Do not use `UserControl`, `ItemsControl`,
`TabControl`, `Popup`, or other templated controls until their styles are part
of the theme.

### 2.2 Data flow

```text
Mach / sysctl / getifaddrs
        │  1 Hz, background task
        ▼
MetricsSnapshot (immutable record, arrays never mutated after publish)
        ├──► DashboardVm   (INPC, 1 Hz text updates, compiled bindings)
        └──► RingBuffer    (180 samples)
                    │  60 Hz interpolation + scroll
                    ▼
        AreaChart / RadialGauge / SiliconDie / FrameGraph
                    │  OnRender + DrawingContext
                    ▼
        LibreWPF / ProGPU
```

The background sampler publishes an immutable snapshot with a single
`Volatile.Write`; the UI reads the latest snapshot. No locks on the render
path. The hot path between samples is F# and `DrawingContext`, not bindings.

### 2.3 Entry point

```fsharp
[<EntryPoint; STAThread>]
let main argv =
    Pulse.Theme.Registration.register()   // once the theme project exists
    let app = Pulse.App.App()
    let window = Views.Dashboard()
    let controller = DashboardController(window)
    app.Run(window)
```

`StartupUri` is not used. The F# printer registers components when a generated
class is constructed, and `Application` itself is not a registered component.
Creating the window explicitly avoids a resource-path lookup happening before
the first generated object exists.

`Application.Run(window)` is stock WPF and keeps the portable host's normal
lifetime.

### 2.4 Theme

The shipping theme is a micro-theme, not a port of Aero2. It contains the
`Window` template the application actually uses:

```xml
<Style TargetType="{x:Type Window}">
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="{x:Type Window}">
        <Border Background="{TemplateBinding Background}">
          <AdornerDecorator>
            <ContentPresenter ContentSource="Content"/>
          </AdornerDecorator>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
```

It is registered under `PresentationFramework.Aero2` (the theme name
`SystemResources` asks for on non-Windows) with
`LibreWpfXsgResourceAssemblyName=PresentationFramework.Aero2` and a file at
`Themes/Aero2.NormalColor.xaml`.

M0 uses an explicit `Window` style in `App.xaml` instead, because the current
F# tool does not forward `LibreWpfXsgResourceAssemblyName` to the generator.
The micro-theme and the forwarding fix are M1 work. The app must remain usable
without the theme so the spike cannot be blocked by packaging.

### 2.5 Event handling

No XAML event attributes. `FSharpPrinter` turns them into a run-time
`GetEvent`/`GetMethod` lookup on the object's runtime type, which is a poor fit
for NativeAOT and hides errors until run time. The controller attaches F#
handlers:

```fsharp
window.Loaded.Add(fun _ -> ...)
window.Closed.Add(fun _ -> ...)
CompositionTarget.Rendering.Add(onRender)
```

Named elements are generated `internal` fields; the controller reads them
directly. No `FindName`, no reflection.

## 3. F# and XSG constraints

These are the constraints that shape the code. They are recorded in more
detail in [`fsharp-xsg-notes.md`](fsharp-xsg-notes.md).

| Constraint | Consequence |
| --- | --- |
| XAML sees only referenced assemblies | `Pulse.UI` / `Pulse.App` split |
| No partial classes or source generators in F# | generated classes inherit the root; code lives in subclasses or the entry point |
| No `{cs:}` expressions, no hot reload | none used |
| XAML events resolve by reflection | handlers attached in F# |
| Application is not a registered component | construct a generated window before path lookups; no `StartupUri` |
| F# tool currently forwards only `OutputLanguage`, `UseXSG`, `ProjectDirectory` | theme assembly name and AOT strict mode need an upstream patch |
| No System.Text.Json source generator for F# | hand-written `Utf8JsonWriter` / `JsonDocument` for bench/replay |
| NativeAOT trims reflection | compiled bindings only; no `Activator`/`TypeDescriptor` in product code |

## 4. Sensors

All sensors are read without root privileges. Missing or unsupported values
are `Unavailable`/`nan`, never zero-filled.

### 4.1 CPU

`host_processor_info(mach_host_self(), PROCESSOR_CPU_LOAD_INFO=2, ...)` returns
four 32-bit tick counters per logical CPU (user, system, idle, nice). Keep the
previous tick array and compute deltas. Handle 32-bit wrap by unsigned
subtraction. Free the kernel array with `vm_deallocate(mach_task_self(), ...)`.

Total CPU is computed from summed deltas, not by averaging per-core
percentages. `getloadavg` provides the load averages.

### 4.2 Memory

`host_statistics64(mach_host_self(), HOST_VM_INFO64=4, ...)` with
`HOST_VM_INFO64_COUNT = 104` on the current SDK. The 416-byte structure
contains:

| Field | Offset |
| --- | --- |
| `free_count` | 0 |
| `active_count` | 4 |
| `inactive_count` | 8 |
| `wire_count` | 12 |
| `purgeable_count` | 88 |
| `compressor_page_count` | 128 |
| `external_page_count` | 136 |
| `internal_page_count` | 140 |

Read those offsets from a 416-byte buffer with `Marshal.ReadInt32`. Total
physical memory and page size come from `sysctlbyname` (`hw.memsize`,
`hw.pagesize`). Swap comes from the `vm.swapusage` `xsw_usage` structure.

The panel labels categories as VM statistics, not as Activity Monitor's
"memory used"; the exact accounting is documented in the UI.

### 4.3 Network

`getifaddrs` over `AF_LINK` entries; sum `ifi_ibytes` / `ifi_obytes` for
interfaces that are up and not loopback. `if_data` counters are 32-bit on
macOS, so rates handle wrap. A 64-bit `NET_RT_IFLIST2` reader is a later
accuracy improvement.

### 4.4 Application and rendering

- `Process.WorkingSet64`, `TotalProcessorTime`, `Threads.Count`.
- `GC.GetGCMemoryInfo`, `GC.CollectionCount`, `GC.GetTotalAllocatedBytes`.
- `CompositionTarget.Rendering` interval and callback duration.
- A per-control render stopwatch; `OnRender` accumulates ticks into a static
  counter that the UI samples once per second.
- `GC.GetAllocatedBytesForCurrentThread` around the frame callback to report
  allocations per frame.

### 4.5 Later, optional

- Metal device name and recommended working set via `MTLCreateSystemDefaultDevice`.
- GPU utilisation via IOKit `IOAccelerator` performance statistics
  (experimental; private and version-dependent).
- System disk throughput via `IOBlockStorageDriver` statistics.
- Battery and thermal state.
- All of these must degrade to `n/a`.

## 5. Rendering strategy

- Freeze every `Pen` and `Brush` at construction.
- Reuse one `StreamGeometry` per chart; `Clear()` and rebuild each frame.
- Ring buffers are `float[]` plus an index; no LINQ in the render path.
- Text: cache `FormattedText` by string; static labels use XAML `TextBlock`
  and compiled bindings.
- One `InvalidateVisual()` per control per frame.
- Prefer layered low-alpha strokes for glow over `Effect` objects.
- Decorative motion goes through WPF animations/transforms; data motion goes
  through F#.
- No visual tree walk per frame. The visual count is sampled at 1 Hz if shown.

The frame budget is measured, not assumed: UI callback time, accumulated
`OnRender` time, interval p50/p95/p99, dropped-frame count, and allocations
per frame.

## 6. Verification and benchmarks

### 6.1 `Pulse check`

Runs with a synthetic snapshot, waits for `ContentRendered` and one rendered
frame, then asserts:

1. window template is present (`Border > AdornerDecorator`);
2. named elements exist;
3. a compiled binding's `PropertyPath` is an early-bound descriptor;
4. the custom chart rendered at least once;
5. the metric sampler returns a snapshot (CPU and memory, or an explicit
   unavailable reason);
6. in an AOT publish, `IsDynamicCodeSupported` is false;
7. the XSG theme (when enabled) supplied the window template.

Prints PASS/FAIL and exits with 0/1.

### 6.2 `Pulse bench`

Deterministic synthetic data, fixed window size, warm-up, then N seconds of
frames. Writes a hand-built JSON object with startup, RSS, p50/p95/p99, dropped
frames, allocations, and runtime facts. `tools/bench.sh` runs JIT and AOT and
writes the comparison table into `docs/benchmarks.md`.

No benchmark numbers are promised in advance. The machine, macOS build, and
package version are recorded with every result.

### 6.3 `Pulse capture`

Captures this process's own window with CoreGraphics/ImageIO P/Invoke; a
process may capture its own window without Screen Recording permission. The
image is redrawn into an sRGB bitmap before PNG encoding so the result does not
depend on the display colour profile. This is a port of the technique used by
`samples/XsgNativeAot`. `--view vitals|silicon|proof` selects the captured view
and `--freeze` hides the window chrome and renders the deterministic scene.

### 6.4 Pixel comparison

`capture <path> --freeze` hides the title bar (`WindowStyle.None`) and renders a
fixed snapshot, so the PNG contains only the client area. Two runs of the same
mode must be pixel-identical; JIT and AOT are compared directly and may differ
only by the runtime-mode label, within a documented pixel/RMSE allowance. This
proves that the XSG-compiled F# tree and the NativeAOT build render the same
content. `tools/pixel-parity.sh` runs the gate; `docs/pixels.md` describes it.

### 6.5 CI

- macOS arm64 runner.
- `GITHUB_TOKEN` with `packages: read` for the LibreWPF GitHub Packages feed.
- Build and test the JIT build.
- Publish the AOT build.
- Run `Pulse check` in both builds.
- Screenshots and benchmarks are recorded locally (GitHub-hosted runners do
  not provide a reliable GUI session); the release workflow attaches the AOT
  app.

## 7. Packaging and feeds

The application consumes the published LibreWPF closure. It does not submodule
LibreWPF.

- `global.json` pins `LibreWPF.Sdk` to one preview version.
- `eng/Versions.props` records the same version and is checked by
  `tools/check-versions.sh`.
- `NuGet.config` points at the OpenDevelop local feed on this workstation.
- `NuGet.github.config` points at `https://nuget.pkg.github.com/lextudio/index.json`
  and uses `GITHUB_TOKEN` (CI) or `gh auth token` (local).
- A public binary release is provided so people without package access can
  still run Pulse.
- `tools/bump-closure.sh <version>` updates the pins and prints the diff.

### 7.1 M0 packaging findings

1. `LibreWPF.Sdk 0.1.0-preview.69.70.1` contains the F# MSBuild target but not
   `tools/xsg-fsharp/LibreWPF.Xaml.FSharp.Tool.dll`. M0 builds the tool from
   the LibreWPF checkout and sets `LibreWpfXsgFSharpTool` through a git-ignored
   `local.props`.
2. The F# tool's `Options` provider used to pass only
   `LibreWpfXsgOutputLanguage`, `UseLibreWpfXamlSourceGenerator`, and
   `MSBuildProjectDirectory`. The LibreWPF source now has a `--properties`
   channel, an MSBuild target that writes the feature/theme properties, and
   tests. The published 69.70.1 package predates it, so M1 uses a same-version
   local SDK pack (`tools/pack-local-sdk.sh` + `artifacts/local-feed`) to
   exercise `LibreWpfXsgAotStrict` and the F#-registered Aero2 theme now.
3. The F# tool registers generated components from a constructor, not a module
   initializer. `Application` is not registered. The entry point must create a
   generated object before relying on resource-path lookup.

The printer also no longer emits `Color.FromArgb(255, 5, 7, 13)` with integer
arguments: byte-taking color factories are cast, and the F# translation tests
cover `FromArgb`/`FromRgb`.

## 7.2 DevFlow

DevFlow is an opt-in diagnostic surface, not part of the product build. The
LibreWPF agent (`LeXtudio.DevFlow.Agent.LibreWpf` `0.3.2-preview.13`) comes from
lextudio GitHub Packages and is enabled with `-p:UseDevFlow=true`; at run time
`PULSE_DEVFLOW=<port>` starts it before `Application.Run`. It exposes the live
visual tree and a process-owned screenshot, which is how Pulse can be inspected
in an automated session where `screencapture` and another process cannot see the
window. Verified on 2026-11-27 in JIT and NativeAOT (48 MB binary; tree and
screenshot both HTTP 200). See [`devflow.md`](devflow.md).

## 8. Milestones

### M0 — feasibility spike

- [x] Repository and design document.
- [x] F# app with `App.xaml` + `Dashboard.xaml`, `x:DataType` compiled binding,
      one custom-drawn chart.
- [x] Local F# tool override; JIT build and AOT publish.
- [x] CPU and memory sensor read.
- [x] `check` proves template, compiled binding, render, sensor, AOT flag.
- [ ] Startup / RSS / frame-time measurement (first numbers exist; not yet a
      stable benchmark).
- [x] Write `docs/fsharp-xsg-notes.md` findings.
- [ ] Verify live presentation on an active Space: the automated captures
      show the first frame and the window is not visible in screen captures,
      while the self-check sees the VM and `TextBlock.Text` update. Check a
      normal desktop before treating it as a renderer bug.
- [x] M1 Vitals shell: CPU gauge, silicon die, memory strata, CPU history,
      frame panel, runtime badge, responsive grid.
- [x] Micro-theme registered as Aero2. It works through the local SDK feed;
      the published package still needs the next publish.
- [x] Network and root-volume storage sensors (M2).

Acceptance: the AOT binary starts, renders the chart at 60 Hz, passes `check`,
and does not need BAML or a JIT.

M0 result: both the JIT and the 45 MB NativeAOT binary pass `check`; the AOT
report is `dynamic-code-supported=False` and the compiled binding path is
`(0)` with one early-bound descriptor. The open item above is the only known
blocker to calling the live dashboard finished.

M0 samples on the render thread once per second. That is deliberate for the
spike (it keeps the first frame deterministic); M2 moves the Mach/sysctl reads
to a background task and publishes immutable snapshots, as the data-flow
section requires.

### M1 — shell and theme

- Micro-theme project registered as Aero2 (after upstream property forwarding).
- Full Vitals layout, palette, typography, responsive minimum size.
- Window template and screenshot.

### M2 — live metrics

- CPU (total + per core), memory, swap, network, storage, app/GC.
- Background sampler, immutable snapshots, 1 Hz text updates.
- `DashboardVm` with compiled bindings.

### M3 — charts and motion

- [x] `PulseLine`, `RadialGauge`, `SiliconDie`, `MemoryStrata`, `FrameGraph`.
- [x] Continuous one-second scroll offset, hover crosshair/readout, Space
      pause/resume.
- [ ] Draw-time instrumentation beyond frame intervals and allocations.
- [x] View switching (Vitals/Silicon/Proof) via `1`/`2`/`3` and header tabs.
- [ ] Freeze-on-click.

### M4 — proof

- [x] `check`, `bench --json`, `capture`.
- [x] Silicon view: large die plus 60-second per-core heatmap.
- [x] Proof view and runtime facts; `1`/`2`/`3` switches Vitals/Silicon/Proof.
- [x] `tools/bench.sh` JIT/AOT table.
- [x] `--freeze` screenshots with a deterministic scene, sRGB-normalized.
- [x] Record/replay JSON through the controller.
- [x] Pixel parity script: same-mode exact, JIT/AOT within the label allowance.
- [ ] Pixel results in CI.

### M5 — release

- `.app` bundle, icon, ad-hoc signing, README screenshots.
- CI and release workflows.
- Optional `NativeMilWgpu` build lane.

## 9. Risks

| Risk | Mitigation |
| --- | --- |
| F# XSG + NativeAOT component registration uses reflection | M0 self-check; if it fails, generate a direct registration function upstream |
| Published SDK missing the F# tool | Local tool override in M0; fix packaging before release |
| Theme property not forwarded | Explicit Window style in M0; upstream patch in M1 |
| ProGPU frame pacing or text performance | Measure in M0; keep charts to 4–6 controls and cached geometry |
| Public users cannot restore GitHub Packages | Provide an AOT release binary; document the token path |
| Live sensor data makes screenshots non-deterministic | Synthetic/replay source with frozen animation |
| F# AOT uses reflection through formatting/serialization | Avoid JSON reflection; prefer `String.Format`/`Utf8JsonWriter`; inspect ILC warnings |

## 10. Open decisions

- Keep the name **Pulse**.
- Ship all three views (Vitals, Silicon, Proof) in M1–M4; Proof is the point of
  the repository.
- Do the upstream F# tool property-forwarding patch before M1, not as a
  workaround that survives into the release.
