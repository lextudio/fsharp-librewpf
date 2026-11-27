# Benchmarks

No measured results yet. This file defines the method so results are
reproducible and comparable when M0/M4 produce them.

## Method

Machine, macOS build, .NET SDK, `LibreWPF.Sdk` version, and renderer mode are
recorded with every run.

The benchmark uses the same F# source and the same XSG output in both builds:

```bash
# JIT
dotnet build src/Pulse.App -c Release
dotnet run --project src/Pulse.App -c Release --no-build -- bench --seconds 20 --json

# AOT
dotnet publish src/Pulse.App -c Release -r osx-arm64
src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/publish/Pulse bench --seconds 20 --json
```

`bench` uses a synthetic, seeded metric source, a fixed window size, one second
of warm-up, then the requested interval. It reports:

- `startup_ms`: `main` to first rendered frame;
- `rss_mb`: resident set after the run;
- `heap_mb`: managed heap;
- `frame_p50_ms`, `frame_p95_ms`, `frame_p99_ms`;
- `dropped_frames`;
- `ui_ms`: frame callback time;
- `draw_ms`: accumulated `OnRender` time;
- `alloc_kb_per_frame`;
- `aot`, `arch`, `renderer`.

The JSON is written with `Utf8JsonWriter`; there is no reflection serializer.

## Rules

- Do not compare runs from different machines or power modes without saying so.
- Do not report a single run; use at least five runs and report the median.
- Separate startup from steady-state rendering.
- Do not claim GPU frame time; the app measures submission/CPU-side work only.
- A locked macOS session is not a valid rendering environment.

## Results

_To be filled by M0._
