namespace Pulse.Theme

open System.Windows
open System.Windows.Media

/// Spacing tokens (px). The only values layout code may use; see docs/design-system.md section 3.
module Space =
    [<Literal>]
    let S4 = 4.0

    [<Literal>]
    let S6 = 6.0

    [<Literal>]
    let S8 = 8.0

    [<Literal>]
    let S12 = 12.0

    [<Literal>]
    let S20 = 20.0

module Radius =
    [<Literal>]
    let Sm = 4.0

    [<Literal>]
    let Md = 8.0

/// Font families. SF Pro and SF Mono are only reachable under these file-level names in LibreWPF
/// (docs/design-system.md section 2); the second entry is the verified fallback.
module Fonts =
    [<Literal>]
    let Sans = "System Font, Helvetica Neue"

    [<Literal>]
    let Mono = ".SF NS Mono, Menlo"

/// A named text style: family, size and line height in px.
type TextStyleSpec =
    { Family: string
      Size: float
      LineHeight: float }

module TextStyles =
    let Hero = { Family = Fonts.Mono; Size = 34.0; LineHeight = 40.0 }
    let Metric = { Family = Fonts.Mono; Size = 22.0; LineHeight = 26.0 }
    let Body = { Family = Fonts.Sans; Size = 13.0; LineHeight = 16.0 }
    let Subhead = { Family = Fonts.Sans; Size = 11.0; LineHeight = 14.0 }
    let PanelTitle = { Family = Fonts.Sans; Size = 11.0; LineHeight = 14.0 }
    let Caption = { Family = Fonts.Mono; Size = 10.0; LineHeight = 13.0 }

/// The colour roles of one appearance/accent combination.
type Roles =
    { WindowBackground: Color
      PanelBackground: Color
      Raised: Color
      Separator: Color
      Label: Color
      SecondaryLabel: Color
      Ok: Color
      Warn: Color
      Hot: Color
      Accent: Color
      AccentText: Color
      OnAccent: Color }

module Roles =
    let private toColor (value: uint32) =
        Color.FromRgb(byte ((value >>> 16) &&& 0xFFu), byte ((value >>> 8) &&& 0xFFu), byte (value &&& 0xFFu))

    /// AppleAccentColor: -1 graphite, 0 red, 1 orange, 2 yellow, 3 green, 4 blue, 5 purple, 6 pink.
    /// Absent or unknown values are system blue.
    let accentRow (accentIndex: int) =
        match accentIndex with
        | -1 -> 0
        | index when index >= 0 && index <= 6 -> index + 1
        | _ -> 5

    /// The accent index the roles actually use: unknown values are system blue (4).
    let normalizeAccent (accentIndex: int) =
        if accentIndex >= -1 && accentIndex <= 6 then accentIndex else 4

    let resolve (appearance: Appearance) (accentIndex: int) : Roles =
        let neutrals = Generated.neutrals appearance
        let accent = (Generated.accents appearance)[accentRow accentIndex]

        { WindowBackground = toColor neutrals[0]
          PanelBackground = toColor neutrals[1]
          Raised = toColor neutrals[2]
          Separator = toColor neutrals[3]
          Label = toColor neutrals[4]
          SecondaryLabel = toColor neutrals[5]
          Ok = toColor neutrals[6]
          Warn = toColor neutrals[7]
          Hot = toColor neutrals[8]
          Accent = toColor accent[0]
          AccentText = toColor accent[1]
          OnAccent = toColor accent[2] }

/// The live token set. Brushes are shared, unfrozen instances that are updated in place when the
/// appearance or accent changes (docs/design-system.md section 4); custom-drawn controls read
/// `Tokens.current` and redraw on `Tokens.changed`.
type TokenBrushes private () =
    static let make (color: Color) = SolidColorBrush(color)
    static let initial = Roles.resolve Appearance.Dark 4
    static member val WindowBackground = make initial.WindowBackground
    static member val PanelBackground = make initial.PanelBackground
    static member val Raised = make initial.Raised
    static member val Separator = make initial.Separator
    static member val Label = make initial.Label
    static member val SecondaryLabel = make initial.SecondaryLabel
    static member val Ok = make initial.Ok
    static member val Warn = make initial.Warn
    static member val Hot = make initial.Hot
    static member val Accent = make initial.Accent
    static member val AccentText = make initial.AccentText
    static member val OnAccent = make initial.OnAccent

module Tokens =
    let mutable private resources: ResourceDictionary = null
    let mutable private appearance = Appearance.Dark
    let mutable private accentIndex = 4
    let mutable private roles = Roles.resolve Appearance.Dark 4
    let private changedEvent = Event<unit>()

    /// Styles and templates freeze the brushes they hold, so their colours are read through
    /// `{DynamicResource Pulse.<Role>}` and a new brush is published here on every change.
    let private publish (r: Roles) =
        if not (isNull resources) then
            let set (key: string) (color: Color) = resources[key] <- SolidColorBrush color
            set "Pulse.WindowBackground" r.WindowBackground
            set "Pulse.PanelBackground" r.PanelBackground
            set "Pulse.Raised" r.Raised
            set "Pulse.Separator" r.Separator
            set "Pulse.Label" r.Label
            set "Pulse.SecondaryLabel" r.SecondaryLabel
            set "Pulse.Accent" r.Accent
            set "Pulse.AccentText" r.AccentText
            set "Pulse.OnAccent" r.OnAccent

    /// Publishes the current roles into the application resources and keeps them current.
    let attach (dictionary: ResourceDictionary) =
        resources <- dictionary
        publish roles

    let current () = roles
    let currentAppearance () = appearance
    let currentAccentIndex () = accentIndex

    /// Raised on the UI thread after the brushes have been updated.
    let changed = changedEvent.Publish

    let apply (nextAppearance: Appearance) (requestedAccentIndex: int) =
        let nextAccentIndex = Roles.normalizeAccent requestedAccentIndex
        let next = Roles.resolve nextAppearance nextAccentIndex

        if nextAppearance <> appearance || nextAccentIndex <> accentIndex || next <> roles then
            appearance <- nextAppearance
            accentIndex <- nextAccentIndex
            roles <- next
            TokenBrushes.WindowBackground.Color <- next.WindowBackground
            TokenBrushes.PanelBackground.Color <- next.PanelBackground
            TokenBrushes.Raised.Color <- next.Raised
            TokenBrushes.Separator.Color <- next.Separator
            TokenBrushes.Label.Color <- next.Label
            TokenBrushes.SecondaryLabel.Color <- next.SecondaryLabel
            TokenBrushes.Ok.Color <- next.Ok
            TokenBrushes.Warn.Color <- next.Warn
            TokenBrushes.Hot.Color <- next.Hot
            TokenBrushes.Accent.Color <- next.Accent
            TokenBrushes.AccentText.Color <- next.AccentText
            TokenBrushes.OnAccent.Color <- next.OnAccent
            publish next
            changedEvent.Trigger()
