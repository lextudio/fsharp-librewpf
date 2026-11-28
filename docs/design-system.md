# Pulse design system

Status: **v2 approved; steps 0–5 done (the shell, views and charts run on the tokens; the literal baseline is empty).**

v1 invented its own scale. v2 is derived from Apple's macOS conventions
(Human Interface Guidelines: Typography, Color, Layout; Mario Guzman's Mac
Layout/Toolbar guidelines) and adapted to a dense instrument panel. Where Pulse
deviates from the HIG, the deviation is named and justified.

Why this exists: an audit of the first UI found 7 font sizes (10, 11, 12, 13,
22, 26, 38) with no hierarchy, 20+ margin/padding values (4, 6, 7, 8, 10, 12,
14, 16, 18, 20, 24, 26…), hard-coded colours inside chart controls, and a
custom all-caps header that no Mac app uses. **No view, control, or drawing
code may use a raw number or colour for type, space, radius, or colour. It uses
a token.**

## 1. Principles

1. **Be a Mac app.** System font, system semantic colours, the user's accent,
   the user's appearance, native-feeling metrics. Where a Mac convention exists,
   follow it.
2. **Utility-window density.** The HIG allows *small* controls and tighter
   margins for utility windows, HUDs, and inspectors. Pulse is one: it uses the
   small-control metrics throughout and never mixes sizes.
3. **Numbers are the hero.** Values are large and monospaced; labels recede.
4. **Colour is the user's and meaning's.** Neutrals and accent come from the
   system; the only colours Pulse adds are semantic (ok/warn/hot) and they are
   the system colours.
5. **Consistency over cleverness.** Users do not notice an 18 vs 20 margin;
   they do notice unequal left/right margins. Everything on the spacing set,
   everything centre-equalised.

## 2. Typography (macOS built-in text styles)

Font: **SF Pro** (system UI font) for text; **SF Mono** (the system
monospaced design) for numbers that change. Never a third family. macOS default
text size is **13 pt**, minimum **10 pt**.

Apple's macOS styles (size / line height; emphasised weight):

| HIG style | Size / line | Emphasised |
| --- | --- | --- |
| Large Title | 26 / 32 | Bold |
| Title 1 | 22 / 26 | Bold |
| Title 2 | 17 / 22 | Bold |
| Title 3 | 15 / 20 | Semibold |
| Headline | 13 / 16 | Heavy |
| Body | 13 / 16 | Semibold |
| Callout | 12 / 15 | Semibold |
| Subheadline | 11 / 14 | Semibold |
| Footnote | 10 / 13 | Semibold |
| Caption 1 | 10 / 13 | Medium |
| Caption 2 | 10 / 13 (Medium) | Semibold |

Pulse uses six, named for their job, each mapped to a HIG style:

| Pulse token | HIG style | Family | Weight | Colour role | Use |
| --- | --- | --- | --- | --- | --- |
| `Hero` | *(extension)* 34 / 40 | SF Mono | Regular | `AccentText` | the one hero number per view |
| `Metric` | Title 1 22 / 26 | SF Mono | Regular | `Label` | panel primary value |
| `Body` | Body 13 / 16 | SF Pro | Regular | `Label` | prose, Proof values |
| `Subhead` | Subheadline 11 / 14 | SF Pro | Regular | `SecondaryLabel` | secondary readouts, sub-lines |
| `PanelTitle` | Subheadline 11 / 14 | SF Pro | Regular (Semibold once G1 ships) | `SecondaryLabel` | panel titles |
| `Caption` | Caption 1 10 / 13 | SF Mono | Regular | `SecondaryLabel` | axes, thresholds, in-chart text |

### Font resolution (spike 0a, measured on this machine, JIT)

LibreWPF discovers fonts from `/System/Library/Fonts` by the family name stored
in the font file, so the usual macOS names do not work:

| Wanted | Works as `FontFamily` | Not found (silently falls back) |
| --- | --- | --- |
| SF Pro (`SFNS.ttf`) | `System Font` | `.SF NS`, `SF Pro`, `SF Pro Text` |
| SF Mono (`SFNSMono.ttf`) | `.SF NS Mono` | `SF Mono` |
| SF Pro Rounded | `.SF NS Rounded` | — |

Tokens therefore use the family chains `System Font, Helvetica Neue` and
`.SF NS Mono, Menlo` (`Menlo` is the verified-good mono fallback).

**Gap G1 — no weight axis (fixed in LibreWPF, not yet released).** SF Pro and SF
Mono ship as variable fonts, and the published LibreWPF closure renders Light,
Regular, Semibold, Bold identically (widths and glyphs are the same); Helvetica
Neue and Menlo do have real weights.

The fix exists in the local LibreWPF checkout (`26561b925`, unpushed): the
portable text pipeline works from font bytes, so each requested weight of a
variable TrueType font is generated once as a static font file (outlines and
advances from the managed variation engine), cached under
`~/Library/Caches/LibreWPF/FontInstances`, and exposed as an ordinary face
through both face-selection paths (`GetFirstMatchingFont` and the text
formatter's `MapGlyphTypeface`). Measured: SF Pro, SF Mono and SF Rounded render
distinct Light, Regular, Semibold, Bold and Black, and text widths grow with
weight; a blocked cache directory falls back to the default instance without
failing text. First use of a weight costs about 0.2–1.3 s, then it is cached.
Limits: kerning (GPOS) stays at the default instance, other axes (`opsz`,
`wdth`) stay at their defaults, and weights snap to 100–900 in steps of 100.

Until a published LibreWPF contains that commit, **Pulse uses Regular only**:
hierarchy comes from size, tone (`Label` → `SecondaryLabel`) and family. An
overlay build (`openavalon/dev-overlay.sh`) can show weights in a JIT build, but
the NativeAOT publish cannot be overlaid, so weights must not ship in a view
that the JIT/AOT pixel gate compares. When the closure is bumped, `PanelTitle`
becomes Semibold and `Tokens` gains the emphasised weights from the HIG table.

Rules:

- **Deviation:** `Hero` (34) is not a macOS style; it matches iOS Large Title and
  is allowed because a dashboard hero numeral is a deliberate poster element.
  At most **one `Hero` per view**, one `Metric` per panel.
- Panel titles are sentence case ("CPU history"), not ALL CAPS. Apple's sidebars
  and group titles use sentence/title case with `SecondaryLabel`.
- Numbers use the mono family so digits do not jitter between samples.
- Secondary text uses the `SecondaryLabel` role, never an arbitrary
  grey, and never carries something the user must act on.
- Minimum size 10 (Caption). The 8 pt die labels in v1 are removed.

## 3. Space and shape (HIG metrics)

Pulse uses the small-control layout from the Mac guidelines. The allowed
spacing set is a subset of the HIG numbers (the 16 pt group-box margin is
dropped: the small-control layout allows 10–12 pt panel padding, and Pulse uses
12 everywhere):

| Token | px | HIG source / use |
| --- | ---: | --- |
| `Space4` | 4 | related items (label ↔ sub-line, checkbox groups) |
| `Space6` | 6 | stacked controls / rows |
| `Space8` | 8 | section title → first control |
| `Space12` | 12 | between sections; toolbar → content; **panel gutter**; **panel padding** |
| `Space20` | 20 | **window margin** (left/right/bottom) |

Nothing else (no 7, 10, 14, 16, 18, 24, 26). If a layout seems to need another
value, change the layout.

Radii: `RadiusSm` 4 (chips, heat cells), `RadiusMd` 8 (panels, die). Borders are
1 px `Separator`. No panel shadows; depth is the surface steps in section 4.

Hit targets: segmented-control segments 24 high (small-control size).

## 4. Colour (system semantic roles)

Pulse does not own a palette. It owns **roles** whose values come from macOS:

| Role | macOS source | Use |
| --- | --- | --- |
| `WindowBackground` | `windowBackgroundColor` | window |
| `PanelBackground` | `controlBackgroundColor` | panel |
| `Raised` | **derived** (below) | chips, die body, segmented track |
| `Separator` | `separatorColor` | all 1 px lines |
| `Label` | `labelColor` | primary text |
| `SecondaryLabel` | `secondaryLabelColor`, **contrast-corrected** (below) | titles, sub-lines, axes, captions |
| `Accent` | **user's accent colour** (below) | fills: selected segment, live dot, strata tints, selection |
| `AccentText` | **derived** (below) | `Hero` text only (the one accent-coloured text style) |
| `OnAccent` | **derived** (below) | text drawn on an `Accent` fill |
| `Ok` / `Warn` / `Hot` | `systemGreen` / `systemYellow` / `systemRed` | semantics |

**Contrast-corrected `SecondaryLabel`.** macOS `secondaryLabelColor` is a
semi-transparent colour (about 50 % alpha) that composites to roughly 3.9:1 on
a light panel, below the 4.5:1 this system requires for 10–13 pt text. The tool
composites it over every surface that carries it (`PanelBackground`,
`WindowBackground`, and `Raised`, which is lower-contrast than the panel), and if
any result is under 4.5:1 it moves the HSL lightness (darker in Light, lighter in
Dark) in 2 % steps until all pass. The role therefore stays as close to the
system value as the gate allows. `Label` is measured as-is (it passes).

**Derived roles.** Three roles have no `NSColor` of their own and are computed
by the same tool from the measured roles, with these formulas (nothing is typed
by hand):

- `Raised` = `PanelBackground` blended 6 % toward `Label`
  (lighter in Dark, darker in Light).
- `OnAccent` = white or black, whichever has the higher contrast on `Accent`.
  This is a deliberate deviation: macOS itself draws white text on a selected
  control, but white fails 4.5:1 on most system accents (it picks black on blue,
  for example), and the gate wins over the system look.
- `AccentText` = `Accent` with its HSL lightness moved (darker in Light,
  lighter in Dark) in 2 % steps until it reaches 3:1 against `PanelBackground`
  (large text: `Hero`, 34 pt). If no lightness works, it falls back to `Label`.

**Values are measured, not guessed.** `tools/dump-system-colors.swift` resolves
each role under both the Aqua and Dark Aqua appearances (a small script over
`NSColor`); `tools/gen-tokens.py` turns that measurement (`tokens.system.json`)
into `Tokens.Generated.fs`, applying the corrections and derivations above and
failing on any contrast gate. `gen-tokens.py --check` (no Swift needed) runs in
`tools/check-design.sh`. Hand-typed hex for a "system colour" is forbidden.

### Accent: read from the user's setting

- Source: the user's **Accent colour** in System Settings (global preference
  `AppleAccentColor`). Absent value = *Multicolor* = system blue (the app's
  default accent when the user has not chosen one).
- Mapping: `-1` graphite, `0` red, `1` orange, `2` yellow, `3` green,
  `4` blue, `5` purple, `6` pink; each resolved to the measured system colour
  for the current appearance.
- **Accent is a fill, not body text.** System accents such as yellow, green and
  orange cannot give 4.5:1 text on a panel in every appearance, so Pulse never
  sets small text in `Accent`. Selected segments are `Accent` fills with
  `OnAccent` text (the macOS selected-control look); chips are `Raised` with
  `SecondaryLabel` text and an `Accent` dot (section 6). Only `Hero` is set in
  an accent colour, via `AccentText` (≥ 3:1, large text); `Metric` stays `Label`.
- Any `AppleAccentColor` value that is absent or not in the mapping (including
  future values) resolves to system blue. `AppleHighlightColor` is the text
  selection colour, not the accent; Pulse has no selectable text and does not
  use it.
- Graphite accent is a neutral grey; the same rules apply and the derived roles
  keep it legible.
- Read with CoreFoundation `CFPreferences` P/Invoke (AOT-safe), re-read when the
  window activates and on the existing 1 Hz sample tick, so changing the accent
  while Pulse is open updates it without a restart.

### Appearance: Auto / Light / Dark

- A three-state **Appearance** control: *Auto* (follow macOS, global preference
  `AppleInterfaceStyle`), *Light*, *Dark*. Default Auto.
- Choice persists in `~/Library/Application Support/Pulse/settings.json`
  (`Utf8JsonWriter`, versioned, no reflection).
- Switching is live. Primary path: brushes are `DynamicResource`s sourced from
  the active token set; the custom-drawn charts read `Tokens.Current` and are
  invalidated by a single `TokensChanged` event.
- **Fallback if `DynamicResource` swapping fails under XSG (spike 0c):** the
  brushes stay `StaticResource`, are *not* frozen, and `TokensChanged` updates
  their `Color` in place. The behaviour is identical for views and charts; only
  the plumbing differs. `check` asserts the outcome (resolved brush colours
  change when appearance or accent changes), so it passes on either path.
- Every pair must meet WCAG contrast in **both** appearances and for **every**
  accent: body/secondary text on its surface ≥ **4.5:1**; `AccentText` ≥ **3:1**
  (large text only); `OnAccent` on `Accent` ≥ **4.5:1**. `tools/check-design.sh`
  computes this and fails below. `SecondaryLabel` is checked on
  `PanelBackground`, `WindowBackground` and `Raised`; `Label` on the same three.

### Data colour

- One continuous **load ramp** `Ok → Warn → Hot` (0 → 50 → 100 %), using the
  semantic roles, is the only multi-colour encoding: die, heatmap, gauge arc,
  frame threshold.
- Memory strata use four **tints of `Accent`**: `Accent` composited over
  `PanelBackground` at 100 %, `Alpha70`, `Alpha45`, `Alpha25`, so categories read
  by lightness and follow the user's accent.
- Colour never carries meaning alone; each value also has a number or label.
- Opacity is a token, not an inline byte: `Alpha20` (die glow), `Alpha25`,
  `Alpha45`, `Alpha70` (strata tints).

## 5. Layout

- **Window:** native title bar showing "Pulse" (HIG window title; the in-window
  `PULSE` wordmark is removed). Designed at 1360 × 860, minimum 1080 × 720.
- **Toolbar row** (52 high, custom-drawn to match a unified Mac toolbar):
  a **segmented control** `Vitals | Silicon | Proof` centred (HIG: a toolbar
  segmented control switches views, not custom text tabs); at the trailing edge
  the state chips (`LIVE/PAUSED/FROZEN`, `JIT/AOT`, fps) and the Appearance
  control. Keyboard: `⌘1/⌘2/⌘3` (plus bare `1/2/3` as aliases), `Space` pauses.
  A native `NSToolbar` is out of scope for LibreWPF; the row mimics it.
- **Content:** `Space12` below the toolbar, `Space20` margins left/right/bottom.
- **Grid:** 12 columns, gutter `Space12`. Panels span whole columns/rows and are
  **centre-equalised** (balanced visual weight left/right).
- **Panel anatomy** (every panel, never nested):

  ```text
  ┌────────────────────────────┐  padding Space12
  │ Panel title                │  PanelTitle
  │ (Space8)                   │
  │ Metric / chart / content   │
  │ (Space4)                   │
  │ Subhead                    │
  └────────────────────────────┘  RadiusMd, 1 px Separator, PanelBackground
  ```

- **Bottom bar:** a 22 pt small bottom bar with `Caption` text in
  `SecondaryLabel`. The HIG says not to put critical information at the bottom
  of a window, so the bar holds only secondary facts (last sample time, RSS);
  state and fps live in the toolbar.
- **Vitals** (12 × 2): CPU 3 · CPU history 6 · Memory 3; Silicon 3 · Frame time
  6 · Runtime 3. **Silicon:** die 5 · heatmap 7. **Proof:** facts 8 · results 4.
- One `Hero` per view: Vitals = CPU %, Silicon = total load, Proof = the NativeAOT
  verdict.

## 6. Components

| Component | Rules |
| --- | --- |
| Panel | anatomy above |
| Segmented control | 24 high, `Raised` track, selected segment = `Accent` fill with `OnAccent` text, `RadiusSm`; the only navigation |
| Chip | `Caption`, `Raised`, `RadiusSm`, padding `Space4`×`Space8`, `SecondaryLabel` text; a live/AOT chip adds a 6 px `Accent` dot, the text never turns accent-coloured |
| Appearance control | three-segment `Auto | Light | Dark`, same segmented style |
| Readout | `Metric` value over a `Subhead` unit/sub-line |
| Chart | no own title (the panel title is the title); `Caption` axes; plot inset `Space8`; hover crosshair stays |
| Table row (Proof) | key `Subhead` fixed 120, value `Body`; row gap `Space6` |

## 7. Motion

- Chart scroll: continuous, linear, 1 s/sample.
- View switch: instant; no cross-fade.
- Appearance/accent change: instant (no animation).
- The compositor keep-alive animation moves off the removed wordmark to the
  `LIVE` chip dot (opacity 0.6–1.0), still stopped in frozen/capture mode.

## 8. Implementation and enforcement

1. **One token home.** `Pulse.Tokens` (its own assembly: the XAML source generator compiles
   generated code before an assembly's own sources, so XAML can only name types from referenced
   assemblies): `Tokens.fs`: type styles, spacing, radii, and
   two role→colour tables (Light, Dark) per accent, plus `Tokens.Current` and
   `TokensChanged`. `Themes/Aero2.NormalColor.xaml` exposes the brushes and the
   six `TextBlock` styles, as `DynamicResource` (primary path) or as unfrozen
   `StaticResource` brushes updated in place on `TokensChanged` (the section 4
   fallback, chosen by spike 0c). `Pulse.UI` reads
   `Tokens.Current`; no `Color.From*` outside `Tokens.fs`.
2. **Views use styles.** `Dashboard.xaml` may not contain `FontSize`,
   `FontFamily`, `FontWeight`, or numeric `Margin`/`Padding`/`CornerRadius`; it
   uses styles and spacing resources. If XSG cannot bind a `Thickness` or style
   resource, the fallback is an `x:Static` token (`Palette` already does this).
3. **`tools/check-design.sh`** fails on:
   - raw type/space/radius/colour literals outside the token files;
   - any spacing not in `{4, 6, 8, 12, 20}`;
   - any pair below its threshold from section 4 (4.5:1 text and `OnAccent`;
     3:1 only for large `AccentText`) in any appearance × accent combination.
4. **`check`** asserts the styles resolve (family/size/weight) and that switching
   appearance and accent in-process changes the resolved brushes, JIT and
   NativeAOT.
5. **Pixel gates:** `pixel-parity` and screenshots are produced for Light and
   Dark (frozen scenes pin a fixed accent and appearance, so they stay
   deterministic regardless of the machine's settings).

## 9. Rebuild plan (after approval)

0. **Spikes (each a PASS/FAIL check; they decide the fallback, not the rules):**
   a. **Done (JIT).** `System Font` / `.SF NS Mono` resolve; SF family names and
      weights as in section 2, including gap G1. NativeAOT font discovery is
      asserted by `check` (`sf sans resolves`, `sf mono resolves`) in JIT and
      NativeAOT.
   b. **PASS (JIT and NativeAOT).** `CFPreferences` P/Invoke reads
      `AppleAccentColor` (int; here 4 = blue), `AppleInterfaceStyle` (absent =
      Light) and `AppleHighlightColor`, and a re-read after
      `CFPreferencesSynchronize` sees a value changed by another process.
   c. **PASS (JIT).** The in-place fallback of section 4 works under LibreWPF:
      a shared, unfrozen `SolidColorBrush` whose `Color` is updated repaints a live
      window (panel pixel 30,30,30 → 255,255,255 after `Tokens.apply`). Pulse uses
      this path; `DynamicResource` swapping was not needed and is not used.

1. **Tokens (done):** `Tokens.fs`, `SystemSettings.fs`, `tools/dump-system-colors.swift`
   → `tokens.system.json` → `Tokens.Generated.fs` (`tools/gen-tokens.py`),
   `tools/check-design.sh` (colour gates plus a literal ratchet with
   `tools/design-baseline.txt`), and `check` assertions in JIT and NativeAOT.
   Theme text styles come with the shell in step 2.
2. **Shell (done):** toolbar row, segmented control, chips, appearance control, bottom
   bar, panel template.
3. **Vitals (done)** on the grid with the new panel anatomy.
4. **Charts (done):** `PulseLine`, `RadialGauge`, `SiliconDie`, `MemoryStrata`,
   `CoreHeatmap` to tokens, load ramp, accent tints.
5. **Silicon** and **Proof** views (done).
6. **Re-baseline** Light/Dark screenshots and parity; update README.

## 10. Decisions (closed) and tracked gaps

1. `Hero` is 34 pt, the single non-HIG size.
2. Numerals are SF Mono (`.SF NS Mono`, fallback Menlo): deterministic digits.
3. The toolbar is a custom row that mimics a Mac toolbar; a native `NSToolbar`
   bridge is later work.
4. **G1** (above): fixed locally in LibreWPF, waiting for a published closure; Regular only until then.
5. **G2:** `AppleInterfaceStyle` change is polled (activation + 1 Hz), not
   observed through `AppleInterfaceThemeChangedNotification`.

## 11. Sources

- Apple HIG — Typography (macOS built-in text styles, default 13 / minimum 10).
- Apple HIG — Color (system colours, accent colours, `controlAccentColor`).
- Apple HIG — Layout (macOS: avoid critical information at the window bottom).
- Mario Guzman, *Layout Guidelines*, *Toolbar Guidelines*: 20 pt window margin,
  12–14 pt below toolbar, 6 pt stacked control spacing, 8 pt title→control,
  12 pt between sections and around separators, 16 pt group-box margin, small
  controls with 10–20 pt margins, 22/32 pt bottom bars, centre equalisation.
