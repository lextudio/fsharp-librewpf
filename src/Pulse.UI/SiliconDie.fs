namespace Pulse.UI

open System
open System.Windows
open System.Windows.Media
open Pulse.Theme

/// The per-core die map. It has no template and no binding path: the
/// controller hands it the latest per-core array once per second.
type SiliconDie() as this =
    inherit TokenElement()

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

        if width > 2.0 * Space.S12 && height > 2.0 * Space.S12 then
            let roles = Tokens.current ()
            let separator = Ink.pen roles.Separator 1.0
            let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip
            let dieRect = Rect(Space.S4, Space.S4, width - 2.0 * Space.S4, height - 2.0 * Space.S4)
            dc.DrawRoundedRectangle(Ink.brush roles.Raised, separator, dieRect, Radius.Md, Radius.Md)

            // Package pins.
            let mutable x = dieRect.Left + Space.S12

            while x < dieRect.Right - Space.S8 do
                dc.DrawLine(separator, Point(x, dieRect.Top - Space.S4), Point(x, dieRect.Top))
                dc.DrawLine(separator, Point(x, dieRect.Bottom), Point(x, dieRect.Bottom + Space.S4))
                x <- x + Space.S12

            let mutable y = dieRect.Top + Space.S12

            while y < dieRect.Bottom - Space.S8 do
                dc.DrawLine(separator, Point(dieRect.Left - Space.S4, y), Point(dieRect.Left, y))
                dc.DrawLine(separator, Point(dieRect.Right, y), Point(dieRect.Right + Space.S4, y))
                y <- y + Space.S12

            let total = values.Length
            let perf = min total performanceCores
            let cellLabel = Ink.withAlpha Colors.Black 0.8

            let drawCluster (label: string) (prefix: string) (offset: int) (count: int) (area: Rect) =
                if count > 0 then
                    dc.DrawText(Ink.text label TextStyles.Caption roles.SecondaryLabel pixelsPerDip, Point(area.Left, area.Top))

                    let columns = min count 4
                    let rows = int (Math.Ceiling(float count / float columns))
                    let gap = Space.S6
                    let gridTop = area.Top + TextStyles.Caption.LineHeight + Space.S4
                    let gridHeight = area.Bottom - gridTop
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
                        let color = Ink.ramp roles load

                        dc.DrawRoundedRectangle(
                            Ink.brush (Ink.withAlpha color Ink.Alpha.A20),
                            null,
                            Rect(cell.X - 2.0, cell.Y - 2.0, cell.Width + 4.0, cell.Height + 4.0),
                            Radius.Sm,
                            Radius.Sm
                        )

                        dc.DrawRoundedRectangle(Ink.brush color, null, cell, Radius.Sm, Radius.Sm)

                        let number = Ink.text (prefix + string index) TextStyles.Caption cellLabel pixelsPerDip
                        number.TextAlignment <- TextAlignment.Center
                        dc.DrawText(number, Point(cell.X + cell.Width / 2.0, cell.Y + cell.Height / 2.0 - number.Height / 2.0))

            let inner = Rect(dieRect.Left + Space.S12, dieRect.Top + Space.S8, dieRect.Width - 2.0 * Space.S12, dieRect.Height - Space.S20)

            if perf > 0 && perf < total then
                let gap = Space.S12
                let perfWidth = (inner.Width - gap) * 0.58
                let effWidth = inner.Width - gap - perfWidth
                drawCluster "P-cores" "P" 0 perf (Rect(inner.Left, inner.Top, perfWidth, inner.Height))
                drawCluster "E-cores" "E" perf (total - perf) (Rect(inner.Left + perfWidth + gap, inner.Top, effWidth, inner.Height))
            else
                drawCluster "Cores" "C" 0 total inner
