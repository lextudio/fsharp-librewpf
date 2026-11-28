namespace Pulse.UI

open System
open System.Windows
open System.Windows.Media
open Pulse.Theme

/// A compact stacked bar for memory classes. The labels live in XAML; this
/// control is only the proportion bar.
type MemoryStrata() as this =
    inherit TokenElement()

    let mutable wired = 0.0
    let mutable compressed = 0.0
    let mutable used = 0.0
    let mutable total = 0.0
    let mutable renders = 0

    do
        this.MinHeight <- 14.0
        this.ClipToBounds <- true

    member _.RenderCount = renders

    member _.SetValues(wiredBytes: float, compressedBytes: float, usedBytes: float, totalBytes: float) =
        wired <- max 0.0 wiredBytes
        compressed <- max 0.0 compressedBytes
        used <- max 0.0 usedBytes
        total <- max 0.0 totalBytes
        this.InvalidateVisual()

    override _.MeasureOverride(availableSize: Size) =
        let width =
            if Double.IsNaN availableSize.Width || Double.IsInfinity availableSize.Width then 240.0
            else availableSize.Width

        Size(width, 14.0)

    override _.OnRender(dc: DrawingContext) =
        renders <- renders + 1
        let width = this.ActualWidth
        let height = this.ActualHeight

        if width > 0.0 && height > 0.0 then
            let roles = Tokens.current ()
            let radius = height / 2.0
            let track = Rect(0.0, 0.0, width, height)
            dc.DrawRoundedRectangle(Ink.brush roles.Raised, null, track, radius, radius)

            // Four tints of the accent over the panel: wired is the strongest, free the faintest.
            let tint (amount: float) = Ink.brush (Ink.blend roles.Accent roles.PanelBackground amount)

            if total > 0.0 then
                let scale = width / total
                let wiredWidth = min width (wired * scale)
                let compressedWidth = min (width - wiredWidth) (compressed * scale)
                let usedWidth = min (width - wiredWidth - compressedWidth) (max 0.0 (used - wired - compressed) * scale)

                let clip = RectangleGeometry(track, radius, radius)
                dc.PushClip clip

                let mutable left = 0.0

                let segment (brush: Brush) (segmentWidth: float) =
                    if segmentWidth > 0.0 then
                        dc.DrawRectangle(brush, null, Rect(left, 0.0, segmentWidth, height))
                        left <- left + segmentWidth

                segment (tint 1.0) wiredWidth
                segment (tint Ink.Alpha.A70) compressedWidth
                segment (tint Ink.Alpha.A45) usedWidth
                segment (tint Ink.Alpha.A25) (width - left)
                dc.Pop()
