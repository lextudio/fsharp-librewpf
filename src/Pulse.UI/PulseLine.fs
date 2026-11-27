namespace Pulse.UI

open System
open System.Globalization
open System.Windows
open System.Windows.Input
open System.Windows.Media

module private LinePalette =
    let accentColor = Color.FromRgb(0x22uy, 0xD3uy, 0xEEuy)

    let accent =
        let brush = SolidColorBrush accentColor
        brush.Freeze()
        brush

    let grid =
        let brush = SolidColorBrush(Color.FromArgb(0x24uy, 0x6Cuy, 0x83uy, 0x9Euy))
        brush.Freeze()
        brush

    let gridPen =
        let pen = Pen(grid, 1.0)
        pen.Freeze()
        pen

    let accentPen =
        let pen = Pen(accent, 1.6)
        pen.StartLineCap <- PenLineCap.Round
        pen.EndLineCap <- PenLineCap.Round
        pen.Freeze()
        pen

    let glowPen =
        let brush = SolidColorBrush(Color.FromArgb(0x38uy, 0x22uy, 0xD3uy, 0xEEuy))
        let pen = Pen(brush, 6.0)
        pen.StartLineCap <- PenLineCap.Round
        pen.EndLineCap <- PenLineCap.Round
        pen.Freeze()
        pen

    let thresholdPen =
        let brush = SolidColorBrush(Color.FromArgb(0x88uy, 0xFBuy, 0xBFuy, 0x24uy))
        let pen = Pen(brush, 1.0)
        pen.DashStyle <- DashStyles.Dash
        pen.Freeze()
        pen

    let hoverPen =
        let brush = SolidColorBrush(Color.FromArgb(0x66uy, 0xE6uy, 0xF1uy, 0xFFuy))
        let pen = Pen(brush, 1.0)
        pen.DashStyle <- DashStyles.Dot
        pen.Freeze()
        pen

    let hoverBackground =
        let brush = SolidColorBrush(Color.FromArgb(0xE6uy, 0x0Duy, 0x14uy, 0x24uy))
        brush.Freeze()
        brush

    let typeface =
        Typeface(FontFamily("Menlo"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal)

    let fill =
        let stops = GradientStopCollection()
        stops.Add(GradientStop(Color.FromArgb(0x66uy, 0x22uy, 0xD3uy, 0xEEuy), 0.0))
        stops.Add(GradientStop(Color.FromArgb(0x00uy, 0x22uy, 0xD3uy, 0xEEuy), 1.0))
        let brush = LinearGradientBrush(stops, Point(0.5, 0.0), Point(0.5, 1.0))
        brush.Freeze()
        brush

/// A deliberately small custom-drawn line/area chart. It has no template and
/// no XAML-derived state: the controller calls SetValues once per sample.
type PulseLine() as this =
    inherit FrameworkElement()

    let mutable values: float[] = Array.empty<float>
    let mutable maximum = 100.0
    let mutable threshold = Double.NaN
    let mutable scroll = 0.0
    let mutable unit = "%"
    let mutable decimals = 0
    let mutable hover: float option = None
    let mutable hoverLabel: (string * FormattedText) option = None
    let mutable renders = 0

    do
        this.ClipToBounds <- true
        this.SnapsToDevicePixels <- true
        this.MinHeight <- 80.0

    member _.RenderCount = renders

    member this.Maximum
        with get () = maximum
        and set value =
            maximum <- max 1.0 value
            this.InvalidateVisual()

    member this.Threshold
        with get () = threshold
        and set value =
            threshold <- value
            this.InvalidateVisual()

    member this.Scroll
        with get () = scroll
        and set value =
            scroll <- max 0.0 (min 1.0 value)
            this.InvalidateVisual()

    member this.Unit
        with get () = unit
        and set value =
            unit <- value
            this.InvalidateVisual()

    member this.Decimals
        with get () = decimals
        and set value =
            decimals <- max 0 (min 3 value)
            this.InvalidateVisual()

    member _.SetValues(next: float[]) =
        values <- if isNull next then Array.empty<float> else next
        this.InvalidateVisual()

    override _.MeasureOverride(availableSize: Size) =
        let width =
            if Double.IsNaN availableSize.Width || Double.IsInfinity availableSize.Width then 0.0
            else availableSize.Width

        Size(width, 140.0)

    override _.OnRender(dc: DrawingContext) =
        renders <- renders + 1
        let width = this.ActualWidth
        let height = this.ActualHeight

        if width > 0.0 && height > 0.0 then
            dc.PushClip(RectangleGeometry(Rect(0.0, 0.0, width, height)))

            for index in 1 .. 3 do
                let y = height * float index / 4.0
                dc.DrawLine(LinePalette.gridPen, Point(0.0, y), Point(width, y))

            if values.Length >= 2 then
                let top = 10.0
                let bottom = max top (height - 10.0)
                let plotHeight = bottom - top
                let last = values.Length - 1

                let step = width / float last

                let xAt index =
                    float index * step - scroll * step

                let yAt index =
                    let value = max 0.0 (min maximum values[index])
                    bottom - value / maximum * plotHeight

                let area = StreamGeometry()

                do
                    use context = area.Open()
                    context.BeginFigure(Point(xAt 0, height), true, true)

                    for index in 0 .. last do
                        context.LineTo(Point(xAt index, yAt index), true, false)

                    context.LineTo(Point(xAt last, height), true, false)

                let line = StreamGeometry()

                do
                    use context = line.Open()
                    context.BeginFigure(Point(xAt 0, yAt 0), false, false)

                    for index in 1 .. last do
                        context.LineTo(Point(xAt index, yAt index), true, false)

                if not (Double.IsNaN threshold) then
                    let thresholdY = bottom - max 0.0 (min maximum threshold) / maximum * plotHeight
                    dc.DrawLine(LinePalette.thresholdPen, Point(0.0, thresholdY), Point(width, thresholdY))

                dc.DrawGeometry(LinePalette.fill, null, area)
                dc.DrawGeometry(null, LinePalette.glowPen, line)
                dc.DrawGeometry(null, LinePalette.accentPen, line)

                let lastY = yAt last
                let lastX = max 3.0 (min (width - 3.0) (xAt last))
                dc.DrawEllipse(LinePalette.accent, null, Point(lastX, lastY), 3.0, 3.0)

                match hover with
                | Some mouseX ->
                    let index =
                        max 0 (min last (int (Math.Round((mouseX + scroll * step) / step))))

                    let value = max 0.0 (min maximum values[index])
                    let x = xAt index
                    let y = yAt index

                    dc.DrawLine(LinePalette.hoverPen, Point(x, 0.0), Point(x, height))
                    dc.DrawEllipse(LinePalette.accent, null, Point(x, y), 3.0, 3.0)

                    let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip

                    let label =
                        String.Format(CultureInfo.InvariantCulture, "{0:F" + string decimals + "}{1}", value, unit)

                    let text =
                        match hoverLabel with
                        | Some (cached, text) when cached = label -> text
                        | _ ->
                            let text =
                                FormattedText(
                                    label,
                                    CultureInfo.InvariantCulture,
                                    FlowDirection.LeftToRight,
                                    LinePalette.typeface,
                                    10.0,
                                    LinePalette.accent,
                                    pixelsPerDip
                                )

                            hoverLabel <- Some(label, text)
                            text

                    let boxWidth = text.Width + 10.0
                    let boxHeight = text.Height + 4.0
                    let boxX = max 0.0 (min (width - boxWidth) (x + 6.0))
                    let boxY = max 0.0 (min (height - boxHeight) (y - boxHeight - 6.0))

                    dc.DrawRoundedRectangle(LinePalette.hoverBackground, null, Rect(boxX, boxY, boxWidth, boxHeight), 3.0, 3.0)
                    dc.DrawText(text, Point(boxX + 5.0, boxY + 2.0))
                | None -> ()

            dc.Pop()

    override this.OnMouseMove(e: MouseEventArgs) =
        hover <- Some(e.GetPosition(this).X)
        this.InvalidateVisual()
        base.OnMouseMove e

    override this.OnMouseLeave(e: MouseEventArgs) =
        hover <- None
        this.InvalidateVisual()
        base.OnMouseLeave e
