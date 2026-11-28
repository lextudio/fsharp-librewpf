# Benchmarks

No measured results yet. This file defines the method so results are
reproducible and comparable when M0/M4 produce them.

## Method

Run `./tools/bench.sh` with the Pulse window on an active display. It packs the
local SDK, runs the same Vitals scene in JIT and NativeAOT, and writes
`artifacts/bench/{jit,aot}.json` plus a Markdown table. Machine, macOS build,
.NET SDK, `LibreWPF.Sdk` version, and renderer mode are recorded with every run.

The benchmark uses the same F# source and the same XSG output in both builds:

```bash
BENCH_SECONDS=20 ./tools/bench.sh
```

`bench` waits for the first rendered frame and one render tick (polled every
500 ms), then measures the live Vitals scene for the requested interval. It
reports:

- `startup_ms`: first-frame time from the start of `main` (before theme/app/window creation);
- `rss_mb`: resident set after the run;
- `frame_p50_ms`, `frame_p95_ms`, `frame_p99_ms`: measured frame intervals;
- `fps`, `dropped_frames`;
- `aot`, `arch`, `renderer`, `xsg`;
- `seconds`: the actual measured interval;
- `frames`: rendered frame intervals in that interval (zero fails the run).

Future fields (`heap_mb`, UI/draw time split, allocations per frame) are not
emitted yet.

The JSON is written with `Utf8JsonWriter`; there is no reflection serializer.

## Rules

- Do not compare runs from different machines or power modes without saying so.
- Do not report a single run; use at least five runs and report the median.
- Separate startup from steady-state rendering.
- Do not claim GPU frame time; the app measures submission/CPU-side work only.
- A locked macOS session is not a valid rendering environment.

## Results

_To be filled by M0._
