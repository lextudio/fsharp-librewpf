namespace Pulse.Theme

open System
open System.Collections.Generic
open System.Globalization
open System.Windows
open System.Windows.Media

/// Drawing helpers for custom controls: frozen brushes and pens cached per colour, alpha tokens,
/// the Ok -> Warn -> Hot load ramp, and typefaces for the text styles. Controls read
/// `Tokens.current ()` while rendering and redraw on `Tokens.changed`.
module Ink =
    /// Opacity tokens (docs/design-system.md section 4).
    module Alpha =
        [<Literal>]
        let A20 = 0.20

        [<Literal>]
        let A25 = 0.25

        [<Literal>]
        let A45 = 0.45

        [<Literal>]
        let A70 = 0.70

    // The caches are keyed by colour, and the load ramp feeds them continuous colours, so each one is
    // bounded: when it grows past the limit it is cleared and refilled by what is on screen.
    [<Literal>]
    let private CacheLimit = 1024

    let private brushes = Dictionary<Color, SolidColorBrush>()
    let private pens = Dictionary<struct (Color * float), Pen>()
    let private fades = Dictionary<Color, LinearGradientBrush>()
    let private typefaces = Dictionary<string, Typeface>()

    let withAlpha (color: Color) (alpha: float) =
        Color.FromArgb(byte (Math.Round(max 0.0 (min 1.0 alpha) * 255.0)), color.R, color.G, color.B)

    /// `top` composited over `bottom` at `amount` (0 = bottom, 1 = top), fully opaque.
    let blend (top: Color) (bottom: Color) (amount: float) =
        let mix (a: byte) (b: byte) = byte (Math.Round(float b + (float a - float b) * amount))
        Color.FromRgb(mix top.R bottom.R, mix top.G bottom.G, mix top.B bottom.B)

    let brush (color: Color) : Brush =
        lock brushes (fun () ->
            match brushes.TryGetValue color with
            | true, existing -> existing :> Brush
            | _ ->
                let created = SolidColorBrush color
                created.Freeze()
                if brushes.Count >= CacheLimit then brushes.Clear()
                brushes[color] <- created
                created :> Brush)

    let pen (color: Color) (thickness: float) : Pen =
        lock pens (fun () ->
            match pens.TryGetValue(struct (color, thickness)) with
            | true, existing -> existing
            | _ ->
                let created = Pen(SolidColorBrush color, thickness)
                created.StartLineCap <- PenLineCap.Round
                created.EndLineCap <- PenLineCap.Round
                created.Freeze()
                if pens.Count >= CacheLimit then pens.Clear()
                pens[struct (color, thickness)] <- created
                created)

    /// A vertical gradient from `color` at 40 % to transparent, for area fills.
    let fade (color: Color) : Brush =
        lock fades (fun () ->
            match fades.TryGetValue color with
            | true, existing -> existing :> Brush
            | _ ->
                let stops = GradientStopCollection()
                stops.Add(GradientStop(withAlpha color 0.40, 0.0))
                stops.Add(GradientStop(withAlpha color 0.0, 1.0))
                let created = LinearGradientBrush(stops, Point(0.5, 0.0), Point(0.5, 1.0))
                created.Freeze()
                if fades.Count >= CacheLimit then fades.Clear()
                fades[color] <- created
                created :> Brush)

    /// The one multi-colour encoding: 0 -> Ok, 50 -> Warn, 100 -> Hot.
    let ramp (roles: Roles) (load: float) =
        let t = max 0.0 (min 1.0 (load / 100.0))

        if t < 0.5 then blend roles.Warn roles.Ok (t * 2.0)
        else blend roles.Hot roles.Warn ((t - 0.5) * 2.0)

    let typeface (style: TextStyleSpec) : Typeface =
        lock typefaces (fun () ->
            match typefaces.TryGetValue style.Family with
            | true, existing -> existing
            | _ ->
                let created = Typeface(FontFamily(style.Family), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal)
                typefaces[style.Family] <- created
                created)

    let text (value: string) (style: TextStyleSpec) (color: Color) (pixelsPerDip: float) =
        FormattedText(
            value,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface style,
            style.Size,
            brush color,
            pixelsPerDip
        )
