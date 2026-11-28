// Resolves the macOS semantic colours Pulse uses under the Aqua (Light) and
// Dark Aqua appearances and prints them as JSON (sRGB, 0-255 plus alpha 0-1).
// Run through tools/gen-tokens.py; do not hand-copy values.
import AppKit

func rgba(_ color: NSColor) -> [String: Double] {
    let c = color.usingColorSpace(.sRGB) ?? color
    return [
        "r": (Double(c.redComponent) * 255).rounded(),
        "g": (Double(c.greenComponent) * 255).rounded(),
        "b": (Double(c.blueComponent) * 255).rounded(),
        "a": Double(c.alphaComponent),
    ]
}

let roles: [(String, NSColor)] = [
    ("windowBackground", .windowBackgroundColor),
    ("panelBackground", .controlBackgroundColor),
    ("separator", .separatorColor),
    ("label", .labelColor),
    ("secondaryLabel", .secondaryLabelColor),
    ("ok", .systemGreen),
    ("warn", .systemYellow),
    ("hot", .systemRed),
    ("liveAccent", .controlAccentColor),
    ("accentGraphite", .systemGray),
    ("accentRed", .systemRed),
    ("accentOrange", .systemOrange),
    ("accentYellow", .systemYellow),
    ("accentGreen", .systemGreen),
    ("accentBlue", .systemBlue),
    ("accentPurple", .systemPurple),
    ("accentPink", .systemPink),
]

var result: [String: Any] = [:]
for (name, appearanceName) in [("light", NSAppearance.Name.aqua), ("dark", NSAppearance.Name.darkAqua)] {
    var table: [String: Any] = [:]
    NSAppearance(named: appearanceName)!.performAsCurrentDrawingAppearance {
        for (role, color) in roles {
            table[role] = rgba(color)
        }
    }
    result[name] = table
}

let data = try JSONSerialization.data(withJSONObject: result, options: [.prettyPrinted, .sortedKeys])
print(String(data: data, encoding: .utf8)!)
