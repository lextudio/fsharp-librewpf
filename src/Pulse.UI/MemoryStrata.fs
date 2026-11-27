namespace Pulse.UI

open System
open System.Windows
open System.Windows.Media

module private MemoryPalette =
    let track =
        let brush = SolidColorBrush(Color.FromRgb(20uy, 29uy, 48uy))
        brush.Freeze()
        brush

    let wired =
        let brush = SolidColorBrush(Color.FromRgb(0xFBuy, 0xBFuy, 0x24uy))
        brush.Freeze()
        brush

    let compressed =
        let brush = SolidColorBrush(Color.FromRgb(0xA7uy, 0x8Buy, 0xFAuy))
        brush.Freeze()
        brush

    let other =
        let brush = SolidColorBrush(Color.FromRgb(0x22uy, 0xD3uy, 0xEEuy))
        brush.Freeze()
        brush

    let free =
        let brush = SolidColorBrush(Color.FromRgb(0x1Cuy, 0x2Buy, 0x45uy))
        brush.Freeze()
        brush

/// A compact stacked bar for memory classes. The labels live in XAML; this
/// control is only the proportion bar.
type MemoryStrata() as this =
    inherit FrameworkElement()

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
            let radius = height / 2.0
            let track = Rect(0.0, 0.0, width, height)
            dc.DrawRoundedRectangle(MemoryPalette.track, null, track, radius, radius)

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

                segment MemoryPalette.wired wiredWidth
                segment MemoryPalette.compressed compressedWidth
                segment MemoryPalette.other usedWidth
                segment MemoryPalette.free (width - left)
                dc.Pop()
