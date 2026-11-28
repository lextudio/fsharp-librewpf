# JIT/AOT pixel parity

`tools/pixel-parity.sh` proves that the frozen Vitals scene renders the same in
the JIT build and the NativeAOT build. It builds both, captures
`capture <path> --freeze` from each, and compares the PNGs with ImageMagick.

```bash
./tools/pixel-parity.sh
```

The script prints three numbers and exits non-zero on any failure:

```text
same-mode differing pixels: 0 (require 0)
JIT/AOT differing pixels:   517 (limit 2000)
JIT/AOT RMSE:               0.0047 (limit 0.02)
PASS
```

## What is compared

- The window is borderless in freeze mode (`WindowStyle.None`,
  `ResizeMode.NoResize`), so the capture contains only the client area. There is
  no title bar or window shadow to align or exclude.
- `MacWindowCapture` redraws the window image into an sRGB bitmap before writing
  the PNG, so a capture does not depend on the display's colour profile. Without
  this, two captures of the same frozen scene could differ by a few levels when
  the window server applied a different profile.
- Two JIT captures must be **exactly** identical. Their differing-pixel count
  must be 0; any nondeterminism in the frozen scene fails the gate.
- JIT and NativeAOT captures are compared directly. The only intended difference
  is the runtime-mode label: the header badge (`JIT` vs `AOT`) and the
  `JIT · Arm64 · ManagedPortable` line. At the default 2720x1720 capture size
  those labels account for roughly 500 pixels and an RMSE around 0.005, so the
  default allowance is 2000 differing pixels and an RMSE limit of 0.02 (on
  ImageMagick's 0–1 normalized scale). A layout, color, or text regression
  outside the label changes far more pixels and fails.

The runtime label itself is covered by `Pulse check` (`runtime badge`), which
asserts the badge and subtitle match `RuntimeFeature.IsDynamicCodeSupported`, so
the pixel allowance cannot hide a wrong or missing mode label.

Both `compare` metrics must be numeric and all three captures must have the same
dimensions. A failed, unreadable, or mismatched comparison is a failure; it is
never treated as zero differing pixels.

## Output and knobs

Captures go to `artifacts/pixels/{jit,jit2,aot}.png` (ignored by `.gitignore`).
Environment variables:

| Variable | Default | Meaning |
| --- | ---: | --- |
| `PIXEL_OUT` | `artifacts/pixels` | Capture directory. |
| `PIXEL_MAX_DIFF` | `2000` | Maximum JIT/AOT differing pixels. |
| `PIXEL_MAX_RMSE` | `0.02` | Maximum normalized RMSE. |

The script requires ImageMagick (`magick`, `compare`) and an active display.
Like `tools/bench.sh`, it exits 1 if no frame renders.
