namespace Pulse.UI

open System
open System.Collections.Generic
open System.Globalization
open System.Windows
open System.Windows.Media

/// Per-core load over the last 60 seconds. Each row is one core, each column a
/// one-second sample; the newest sample is on the right. No template and no
/// binding path: the controller pushes arrays once per second.
type CoreHeatmap() as this =
    inherit FrameworkElement()

    let capacity = 60
    let history = List<float[]>()
    let mutable performanceCores = 0
    let mutable renders = 0

    do
        this.MinHeight <- 120.0

    member _.RenderCount = renders
    member _.SampleCount = history.Count

    member _.Push(values: float[], performance: int) =
        history.Add(if isNull values then Array.empty else Array.copy values)
        performanceCores <- max 0 performance

        while history.Count > capacity do
            history.RemoveAt 0

        this.InvalidateVisual()

    member _.SetHistory(samples: float[][], performance: int) =
        history.Clear()
        performanceCores <- max 0 performance

        if not (isNull samples) then
            for sample in samples do
                if history.Count < capacity then
                    history.Add(if isNull sample then Array.empty else Array.copy sample)

        this.InvalidateVisual()

    override _.MeasureOverride(availableSize: Size) =
        let width =
            if Double.IsNaN availableSize.Width || Double.IsInfinity availableSize.Width then
                600.0
            else
                availableSize.Width

        Size(width, 220.0)

    override _.OnRender(dc: DrawingContext) =
        renders <- renders + 1
        let width = this.ActualWidth
        let height = this.ActualHeight

        if width > 40.0 && height > 20.0 then
            let gutter = 26.0
            let plot = Rect(gutter, 2.0, max 1.0 (width - gutter - 4.0), max 1.0 (height - 6.0))

            let rows =
                history
                |> Seq.map (fun values -> values.Length)
                |> Seq.fold max 0

            if rows > 0 && history.Count > 0 then
                let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip
                let cellWidth = plot.Width / float capacity
                let cellHeight = plot.Height / float rows
                let gap = max 0.5 (min 2.0 (cellWidth * 0.14))
                let first = capacity - history.Count
                let performance = min performanceCores rows

                for row in 0 .. rows - 1 do
                    let name =
                        if performance <= 0 then
                            "C" + string row
                        elif row < performance then
                            "P" + string row
                        else
                            "E" + string (row - performance)

                    let label =
                        FormattedText(
                            name,
                            CultureInfo.InvariantCulture,
                            FlowDirection.LeftToRight,
                            SiliconPalette.typeface,
                            8.0,
                            SiliconPalette.label,
                            pixelsPerDip
                        )

                    dc.DrawText(
                        label,
                        Point(2.0, plot.Top + float row * cellHeight + max 0.0 ((cellHeight - label.Height) / 2.0))
                    )

                    for column in 0 .. history.Count - 1 do
                        let values = history[column]
                        let x = plot.Left + float (first + column) * cellWidth
                        let y = plot.Top + float row * cellHeight

                        let cell =
                            Rect(
                                x + gap / 2.0,
                                y + gap / 2.0,
                                max 0.5 (cellWidth - gap),
                                max 0.5 (cellHeight - gap)
                            )

                        let brush =
                            if row < values.Length then
                                let color = SiliconPalette.loadColor values[row]
                                let value = SolidColorBrush(color)
                                value.Freeze()
                                value :> Brush
                            else
                                SiliconPalette.empty

                        dc.DrawRectangle(brush, null, cell)
