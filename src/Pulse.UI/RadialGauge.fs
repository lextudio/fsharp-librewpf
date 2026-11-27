namespace Pulse.UI

open System
open System.Windows
open System.Windows.Media

module private GaugePalette =
    let track =
        let brush = SolidColorBrush(Color.FromArgb(0x30uy, 0x6Cuy, 0x83uy, 0x9Euy))
        brush.Freeze()
        brush

    let active =
        let brush = SolidColorBrush(Palette.Accent)
        brush.Freeze()
        brush

    let hot =
        let brush = SolidColorBrush(Color.FromRgb(0xA3uy, 0xE6uy, 0x35uy))
        brush.Freeze()
        brush

    let ring =
        let brush = SolidColorBrush(Color.FromArgb(0x20uy, 0xE6uy, 0xF1uy, 0xFFuy))
        let pen = Pen(brush, 1.0)
        pen.Freeze()
        pen

    let trackPen =
        let pen = Pen(track, 3.0)
        pen.StartLineCap <- PenLineCap.Round
        pen.EndLineCap <- PenLineCap.Round
        pen.Freeze()
        pen

    let activePen =
        let pen = Pen(active, 3.0)
        pen.StartLineCap <- PenLineCap.Round
        pen.EndLineCap <- PenLineCap.Round
        pen.Freeze()
        pen

    let hotPen =
        let pen = Pen(hot, 3.0)
        pen.StartLineCap <- PenLineCap.Round
        pen.EndLineCap <- PenLineCap.Round
        pen.Freeze()
        pen

/// A segmented 270-degree gauge. The value is read once per second; the
/// control redraws only when it changes.
type RadialGauge() as this =
    inherit FrameworkElement()

    let mutable value = 0.0
    let mutable ticks = 48
    let mutable renders = 0

    do
        this.MinWidth <- 140.0
        this.MinHeight <- 140.0

    member _.SetValue(next: float) =
        let clamped = max 0.0 (min 100.0 next)

        if abs (clamped - value) > 0.01 then
            value <- clamped
            this.InvalidateVisual()

    member _.Value = value
    member _.RenderCount = renders

    override _.MeasureOverride(availableSize: Size) =
        let width =
            if Double.IsNaN availableSize.Width || Double.IsInfinity availableSize.Width then 160.0
            else availableSize.Width

        let height =
            if Double.IsNaN availableSize.Height || Double.IsInfinity availableSize.Height then 160.0
            else availableSize.Height

        Size(min width height, min width height)

    override _.OnRender(dc: DrawingContext) =
        renders <- renders + 1
        let width = this.ActualWidth
        let height = this.ActualHeight
        let size = min width height

        if size > 0.0 then
            let center = Point(width / 2.0, height / 2.0)
            let outer = size / 2.0 - 8.0
            let inner = outer - 12.0
            let start = 135.0
            let sweep = 270.0
            let activeTicks = int (Math.Round(value / 100.0 * float ticks))

            dc.DrawEllipse(null, GaugePalette.ring, center, outer + 4.0, outer + 4.0)

            for index in 0 .. ticks - 1 do
                let angle = start + sweep * float index / float (ticks - 1)
                let radians = angle * Math.PI / 180.0
                let dx = Math.Cos radians
                let dy = Math.Sin radians

                let from = Point(center.X + dx * inner, center.Y + dy * inner)
                let toPoint = Point(center.X + dx * outer, center.Y + dy * outer)

                let pen =
                    if index < activeTicks then
                        if index = activeTicks - 1 then GaugePalette.hotPen
                        else GaugePalette.activePen
                    else
                        GaugePalette.trackPen

                dc.DrawLine(pen, from, toPoint)
