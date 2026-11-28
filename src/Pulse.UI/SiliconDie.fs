namespace Pulse.UI

open System
open System.Globalization
open System.Windows
open System.Windows.Media

module SiliconPalette =
    let die =
        let brush = SolidColorBrush(Color.FromRgb(9uy, 13uy, 24uy))
        brush.Freeze()
        brush

    let border =
        let brush = SolidColorBrush(Color.FromRgb(40uy, 61uy, 92uy))
        let pen = Pen(brush, 1.0)
        pen.Freeze()
        pen

    let pin =
        let brush = SolidColorBrush(Color.FromArgb(0x66uy, 0x6Cuy, 0x83uy, 0x9Euy))
        let pen = Pen(brush, 1.0)
        pen.Freeze()
        pen

    let label =
        let brush = SolidColorBrush(Color.FromRgb(0x6Cuy, 0x83uy, 0x9Euy))
        brush.Freeze()
        brush

    let empty =
        let brush = SolidColorBrush(Color.FromRgb(0x12uy, 0x18uy, 0x26uy))
        brush.Freeze()
        brush

    let typeface = Typeface(FontFamily("Menlo"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal)

    let loadColor (load: float) =
        let t = max 0.0 (min 1.0 (load / 100.0))

        let fromColor, toColor, u =
            if t < 0.5 then
                Color.FromRgb(0x22uy, 0xD3uy, 0xEEuy), Color.FromRgb(0xFBuy, 0xBFuy, 0x24uy), t * 2.0
            else
                Color.FromRgb(0xFBuy, 0xBFuy, 0x24uy), Color.FromRgb(0xFBuy, 0x71uy, 0x85uy), (t - 0.5) * 2.0

        Color.FromRgb(
            byte (float fromColor.R + (float toColor.R - float fromColor.R) * u),
            byte (float fromColor.G + (float toColor.G - float fromColor.G) * u),
            byte (float fromColor.B + (float toColor.B - float fromColor.B) * u)
        )

/// The per-core die map. It has no template and no binding path: the
/// controller hands it the latest per-core array once per second.
type SiliconDie() as this =
    inherit FrameworkElement()

    let mutable values: float[] = Array.empty<float>
    let mutable performanceCores = 0
    let mutable renders = 0

    do
        this.MinHeight <- 150.0

    member _.RenderCount = renders

    member _.SetValues(next: float[], performance: int) =
        values <- if isNull next then Array.empty<float> else Array.copy next
        performanceCores <- max 0 performance
        this.InvalidateVisual()

    override _.MeasureOverride(availableSize: Size) =
        let width =
            if Double.IsNaN availableSize.Width || Double.IsInfinity availableSize.Width then 360.0
            else availableSize.Width

        Size(width, 210.0)

    override _.OnRender(dc: DrawingContext) =
        renders <- renders + 1
        let width = this.ActualWidth
        let height = this.ActualHeight

        if width > 8.0 && height > 8.0 then
            let dieRect = Rect(4.0, 4.0, width - 8.0, height - 8.0)
            dc.DrawRoundedRectangle(SiliconPalette.die, SiliconPalette.border, dieRect, 8.0, 8.0)

            // Package pins.
            let mutable x = dieRect.Left + 12.0

            while x < dieRect.Right - 8.0 do
                dc.DrawLine(SiliconPalette.pin, Point(x, dieRect.Top - 4.0), Point(x, dieRect.Top))
                dc.DrawLine(SiliconPalette.pin, Point(x, dieRect.Bottom), Point(x, dieRect.Bottom + 4.0))
                x <- x + 12.0

            let mutable y = dieRect.Top + 12.0

            while y < dieRect.Bottom - 8.0 do
                dc.DrawLine(SiliconPalette.pin, Point(dieRect.Left - 4.0, y), Point(dieRect.Left, y))
                dc.DrawLine(SiliconPalette.pin, Point(dieRect.Right, y), Point(dieRect.Right + 4.0, y))
                y <- y + 12.0

            let total = values.Length
            let perf = min total performanceCores

            let drawCluster (label: string) (offset: int) (count: int) (area: Rect) =
                if count > 0 then
                    let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip

                    let title =
                        FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, SiliconPalette.typeface, 9.0, SiliconPalette.label, pixelsPerDip)

                    dc.DrawText(title, Point(area.Left, area.Top))

                    let columns = min count 4
                    let rows = int (Math.Ceiling(float count / float columns))
                    let gap = 6.0
                    let gridTop = area.Top + 16.0
                    let gridHeight = area.Height - 18.0
                    let cellWidth = (area.Width - gap * float (columns - 1)) / float columns
                    let cellHeight = (gridHeight - gap * float (rows - 1)) / float rows

                    for index in 0 .. count - 1 do
                        let column = index % columns
                        let row = index / columns
                        let cell =
                            Rect(
                                area.Left + float column * (cellWidth + gap),
                                gridTop + float row * (cellHeight + gap),
                                cellWidth,
                                cellHeight
                            )

                        let load = if offset + index < total then values[offset + index] else 0.0
                        let color = SiliconPalette.loadColor load

                        let glow =
                            SolidColorBrush(Color.FromArgb(0x33uy, color.R, color.G, color.B))

                        glow.Freeze()
                        dc.DrawRoundedRectangle(glow, null, Rect(cell.X - 2.0, cell.Y - 2.0, cell.Width + 4.0, cell.Height + 4.0), 5.0, 5.0)

                        let brush = SolidColorBrush color
                        brush.Freeze()
                        dc.DrawRoundedRectangle(brush, null, cell, 3.0, 3.0)

                        let name = if offset = 0 then "P" else "E"

                        let number =
                            FormattedText(
                                name + string index,
                                CultureInfo.InvariantCulture,
                                FlowDirection.LeftToRight,
                                SiliconPalette.typeface,
                                8.0,
                                SolidColorBrush(Color.FromArgb(0xCCuy, 0x05uy, 0x07uy, 0x0Duy)),
                                pixelsPerDip
                            )

                        number.TextAlignment <- TextAlignment.Center
                        dc.DrawText(number, Point(cell.X + cell.Width / 2.0, cell.Y + cell.Height / 2.0 - number.Height / 2.0))

            let inner = Rect(dieRect.Left + 14.0, dieRect.Top + 12.0, dieRect.Width - 28.0, dieRect.Height - 26.0)

            if perf > 0 && perf < total then
                let gap = 12.0
                let perfWidth = (inner.Width - gap) * 0.58
                let effWidth = inner.Width - gap - perfWidth
                drawCluster "P-CORE" 0 perf (Rect(inner.Left, inner.Top, perfWidth, inner.Height))
                drawCluster "E-CORE" perf (total - perf) (Rect(inner.Left + perfWidth + gap, inner.Top, effWidth, inner.Height))
            else
                drawCluster "CORES" 0 total inner
