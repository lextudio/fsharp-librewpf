#!/usr/bin/env python3
"""Generates src/Pulse.Tokens/Tokens.Generated.fs from measured macOS colours.

  gen-tokens.py --dump    re-measure with tools/dump-system-colors.swift (needs
                          Xcode command line tools), write tokens.system.json
                          and Tokens.Generated.fs
  gen-tokens.py           regenerate Tokens.Generated.fs from tokens.system.json
  gen-tokens.py --check   verify Tokens.Generated.fs matches tokens.system.json
                          and that every contrast gate passes (no swift needed)

Nothing here is hand-typed colour: every role is either a measured system value
or derived by the formulas in docs/design-system.md section 4.
"""
import colorsys
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
JSON_PATH = ROOT / "src/Pulse.Tokens/tokens.system.json"
FS_PATH = ROOT / "src/Pulse.Tokens/Tokens.Generated.fs"
ACCENTS = ["Graphite", "Red", "Orange", "Yellow", "Green", "Blue", "Purple", "Pink"]
ACCENT_INDEX = {"Graphite": -1, "Red": 0, "Orange": 1, "Yellow": 2, "Green": 3, "Blue": 4, "Purple": 5, "Pink": 6}

TEXT_MIN = 4.5
LARGE_MIN = 3.0


def srgb_to_linear(value):
    value /= 255.0
    return value / 12.92 if value <= 0.04045 else ((value + 0.055) / 1.055) ** 2.4


def luminance(rgb):
    r, g, b = (srgb_to_linear(c) for c in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(a, b):
    la, lb = luminance(a), luminance(b)
    hi, lo = max(la, lb), min(la, lb)
    return (hi + 0.05) / (lo + 0.05)


def composite(color, background):
    alpha = color["a"]
    return tuple(round(color[k] * alpha + background[i] * (1 - alpha)) for i, k in enumerate("rgb"))


def rgb_of(color):
    return (round(color["r"]), round(color["g"]), round(color["b"]))


def blend(a, b, amount):
    return tuple(round(a[i] + (b[i] - a[i]) * amount) for i in range(3))


def shift_lightness(rgb, step):
    h, l, s = colorsys.rgb_to_hls(*(c / 255.0 for c in rgb))
    l = min(1.0, max(0.0, l + step))
    return tuple(round(c * 255) for c in colorsys.hls_to_rgb(h, l, s))


def correct_until(rgb, surfaces, minimum, direction):
    """Moves lightness in 2 % steps (direction -1 darker, +1 lighter) until all surfaces pass."""
    current = rgb
    for _ in range(60):
        if all(contrast(current, s) >= minimum for s in surfaces):
            return current
        current = shift_lightness(current, 0.02 * direction)
    return None


def build(system):
    result = {}
    for appearance in ("light", "dark"):
        table = system[appearance]
        direction = -1 if appearance == "light" else 1
        window = rgb_of(table["windowBackground"])
        panel = rgb_of(table["panelBackground"])
        label = composite(table["label"], panel)
        raised = blend(panel, label, 0.06)
        surfaces = [panel, window, raised]
        secondary = composite(table["secondaryLabel"], panel)
        secondary_fixed = correct_until(secondary, surfaces, TEXT_MIN, direction)
        if secondary_fixed is None:
            raise SystemExit(f"{appearance}: SecondaryLabel cannot reach {TEXT_MIN}:1")
        neutrals = {
            "WindowBackground": window,
            "PanelBackground": panel,
            "Raised": raised,
            "Separator": composite(table["separator"], panel),
            "Label": label,
            "SecondaryLabel": secondary_fixed,
            "Ok": rgb_of(table["ok"]),
            "Warn": rgb_of(table["warn"]),
            "Hot": rgb_of(table["hot"]),
        }
        accents = []
        for name in ACCENTS:
            accent = rgb_of(table["accent" + name])
            on_accent = (255, 255, 255) if contrast((255, 255, 255), accent) >= contrast((0, 0, 0), accent) else (0, 0, 0)
            accent_text = correct_until(accent, [panel], LARGE_MIN, direction) or label
            accents.append({"name": name, "Accent": accent, "AccentText": accent_text, "OnAccent": on_accent})
        result[appearance] = {"neutrals": neutrals, "accents": accents}
    return result


def gates(built):
    failures = []
    for appearance, data in built.items():
        n = data["neutrals"]
        for surface in ("PanelBackground", "WindowBackground", "Raised"):
            for role in ("Label", "SecondaryLabel"):
                ratio = contrast(n[role], n[surface])
                if ratio < TEXT_MIN:
                    failures.append(f"{appearance}: {role} on {surface} {ratio:.2f} < {TEXT_MIN}")
        for accent in data["accents"]:
            on = contrast(accent["OnAccent"], accent["Accent"])
            if on < TEXT_MIN:
                failures.append(f"{appearance}/{accent['name']}: OnAccent on Accent {on:.2f} < {TEXT_MIN}")
            text = contrast(accent["AccentText"], n["PanelBackground"])
            if text < LARGE_MIN:
                failures.append(f"{appearance}/{accent['name']}: AccentText on Panel {text:.2f} < {LARGE_MIN}")
    return failures


def packed(rgb):
    return "0x%02X%02X%02Xu" % rgb


def emit(built):
    lines = [
        "// <auto-generated> by tools/gen-tokens.py from src/Pulse.Tokens/tokens.system.json.",
        "// Do not edit. Colours are 0xRRGGBB, measured from macOS or derived (docs/design-system.md section 4).",
        "namespace Pulse.Theme",
        "",
        "type Appearance =",
        "    | Light = 0",
        "    | Dark = 1",
        "",
        "module Generated =",
        "    /// WindowBackground, PanelBackground, Raised, Separator, Label, SecondaryLabel, Ok, Warn, Hot",
        "    let neutrals (appearance: Appearance) : uint32[] =",
        "        if appearance = Appearance.Dark then",
        "            [|",
    ]
    order = ["WindowBackground", "PanelBackground", "Raised", "Separator", "Label", "SecondaryLabel", "Ok", "Warn", "Hot"]
    for key in order:
        lines.append(f"                {packed(built['dark']['neutrals'][key])} // {key}")
    lines += ["            |]", "        else", "            [|"]
    for key in order:
        lines.append(f"                {packed(built['light']['neutrals'][key])} // {key}")
    lines += [
        "            |]",
        "",
        "    /// Accent names in AppleAccentColor order after graphite: Graphite(-1), Red(0), Orange(1), Yellow(2), Green(3), Blue(4), Purple(5), Pink(6).",
        "    /// Each row is Accent, AccentText, OnAccent.",
        "    let accents (appearance: Appearance) : uint32[][] =",
        "        if appearance = Appearance.Dark then",
        "            [|",
    ]
    for accent in built["dark"]["accents"]:
        lines.append(f"                [| {packed(accent['Accent'])}; {packed(accent['AccentText'])}; {packed(accent['OnAccent'])} |] // {accent['name']}")
    lines += ["            |]", "        else", "            [|"]
    for accent in built["light"]["accents"]:
        lines.append(f"                [| {packed(accent['Accent'])}; {packed(accent['AccentText'])}; {packed(accent['OnAccent'])} |] // {accent['name']}")
    lines += ["            |]", ""]
    return "\n".join(lines)


def report(built):
    for appearance, data in built.items():
        n = data["neutrals"]
        print(f"{appearance}: panel {n['PanelBackground']} window {n['WindowBackground']} raised {n['Raised']}")
        print(f"  label {n['Label']} secondary {n['SecondaryLabel']} "
              f"(on panel {contrast(n['SecondaryLabel'], n['PanelBackground']):.2f}, "
              f"raised {contrast(n['SecondaryLabel'], n['Raised']):.2f})")
        for accent in data["accents"]:
            print(f"  {accent['name']:9} accent {accent['Accent']} text {accent['AccentText']} "
                  f"({contrast(accent['AccentText'], n['PanelBackground']):.2f}) on {accent['OnAccent']} "
                  f"({contrast(accent['OnAccent'], accent['Accent']):.2f})")


def main():
    args = sys.argv[1:]
    if "--dump" in args:
        output = subprocess.run(["xcrun", "swift", str(ROOT / "tools/dump-system-colors.swift")],
                                check=True, capture_output=True, text=True).stdout
        JSON_PATH.write_text(output)
    system = json.loads(JSON_PATH.read_text())
    built = build(system)
    failures = gates(built)
    if "--check" in args:
        if not FS_PATH.exists() or FS_PATH.read_text() != emit(built):
            failures.append("Tokens.Generated.fs is stale: run tools/gen-tokens.py")
        for failure in failures:
            print("FAIL " + failure)
        print("design colour gates: " + ("FAIL" if failures else "PASS"))
        sys.exit(1 if failures else 0)
    if failures:
        for failure in failures:
            print("FAIL " + failure)
        sys.exit(1)
    FS_PATH.write_text(emit(built))
    report(built)
    print(f"wrote {FS_PATH.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
