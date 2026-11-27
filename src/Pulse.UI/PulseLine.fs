namespace Pulse.UI

open System
open System.Windows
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
            for index in 1 .. 3 do
                let y = height * float index / 4.0
                dc.DrawLine(LinePalette.gridPen, Point(0.0, y), Point(width, y))

            if values.Length >= 2 then
                let top = 10.0
                let bottom = max top (height - 10.0)
                let plotHeight = bottom - top
                let last = values.Length - 1

                let xAt index =
                    float index / float last * width

                let yAt index =
                    let value = max 0.0 (min maximum values[index])
                    bottom - value / maximum * plotHeight

                let area = StreamGeometry()

                do
                    use context = area.Open()
                    context.BeginFigure(Point(0.0, height), true, true)

                    for index in 0 .. last do
                        context.LineTo(Point(xAt index, yAt index), true, false)

                    context.LineTo(Point(width, height), true, false)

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
                dc.DrawEllipse(LinePalette.accent, null, Point(width - 3.0, lastY), 3.0, 3.0)
