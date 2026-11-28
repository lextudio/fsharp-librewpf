namespace Pulse.UI

open System
open System.Globalization
open System.Windows
open System.Windows.Input
open System.Windows.Media
open Pulse.Theme

/// A deliberately small custom-drawn line/area chart. It has no template and
/// no XAML-derived state: the controller calls SetValues once per sample.
type PulseLine() as this =
    inherit TokenElement()

    let mutable values: float[] = Array.empty<float>
    let mutable maximum = 100.0
    let mutable threshold = Double.NaN
    let mutable scroll = 0.0
    let mutable unit = "%"
    let mutable decimals = 0
    let mutable hover: float option = None
    let mutable hoverLabel: (string * Color * FormattedText) option = None
    let mutable renders = 0

    // The geometry only depends on the data and the size, not on the scroll offset, so it is built
    // once per data set and drawn translated: a new geometry every frame made the renderer
    // re-rasterize three paths per chart per frame, which dominated the frame time.
    let mutable geometryValues: float[] = null
    let mutable geometryWidth = 0.0
    let mutable geometryHeight = 0.0
    let mutable geometryMaximum = 0.0
    let mutable areaGeometry: StreamGeometry = null
    let mutable lineGeometry: StreamGeometry = null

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
            let roles = Tokens.current ()
            let gridPen = Ink.pen roles.Separator 1.0
            dc.PushClip(RectangleGeometry(Rect(0.0, 0.0, width, height)))

            for index in 1 .. 3 do
                let y = height * float index / 4.0
                dc.DrawLine(gridPen, Point(0.0, y), Point(width, y))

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

                if not (obj.ReferenceEquals(geometryValues, values))
                   || geometryWidth <> width
                   || geometryHeight <> height
                   || geometryMaximum <> maximum then
                    let xFlat index = float index * step

                    let area = StreamGeometry()

                    do
                        use context = area.Open()
                        context.BeginFigure(Point(xFlat 0, height), true, true)

                        for index in 0 .. last do
                            context.LineTo(Point(xFlat index, yAt index), true, false)

                        context.LineTo(Point(xFlat last, height), true, false)

                    let line = StreamGeometry()

                    do
                        use context = line.Open()
                        context.BeginFigure(Point(xFlat 0, yAt 0), false, false)

                        for index in 1 .. last do
                            context.LineTo(Point(xFlat index, yAt index), true, false)

                    area.Freeze()
                    line.Freeze()
                    areaGeometry <- area
                    lineGeometry <- line
                    geometryValues <- values
                    geometryWidth <- width
                    geometryHeight <- height
                    geometryMaximum <- maximum

                if not (Double.IsNaN threshold) then
                    let thresholdY = bottom - max 0.0 (min maximum threshold) / maximum * plotHeight
                    dc.DrawLine(Ink.pen roles.Warn 1.0, Point(0.0, thresholdY), Point(width, thresholdY))

                // Scrolling is a translation of the cached geometry; no scroll draws it untransformed.
                let scrolled = scroll <> 0.0

                if scrolled then
                    dc.PushTransform(TranslateTransform(-scroll * step, 0.0))

                dc.DrawGeometry(Ink.fade roles.Accent, null, areaGeometry)
                dc.DrawGeometry(null, Ink.pen (Ink.withAlpha roles.Accent Ink.Alpha.A25) 6.0, lineGeometry)
                dc.DrawGeometry(null, Ink.pen roles.Accent 1.6, lineGeometry)

                if scrolled then
                    dc.Pop()

                let lastY = yAt last
                let lastX = max 3.0 (min (width - 3.0) (xAt last))
                dc.DrawEllipse(Ink.brush roles.Accent, null, Point(lastX, lastY), 3.0, 3.0)

                match hover with
                | Some mouseX ->
                    let index =
                        max 0 (min last (int (Math.Round((mouseX + scroll * step) / step))))

                    let value = max 0.0 (min maximum values[index])
                    let x = xAt index
                    let y = yAt index

                    dc.DrawLine(Ink.pen roles.SecondaryLabel 1.0, Point(x, 0.0), Point(x, height))
                    dc.DrawEllipse(Ink.brush roles.Accent, null, Point(x, y), 3.0, 3.0)

                    let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip

                    let label =
                        String.Format(CultureInfo.InvariantCulture, "{0:F" + string decimals + "}{1}", value, unit)

                    let text =
                        match hoverLabel with
                        | Some (cached, color, text) when cached = label && color = roles.Label -> text
                        | _ ->
                            let text = Ink.text label TextStyles.Caption roles.Label pixelsPerDip
                            hoverLabel <- Some(label, roles.Label, text)
                            text

                    let boxWidth = text.Width + 2.0 * Space.S8
                    let boxHeight = text.Height + 2.0 * Space.S4
                    let boxX = max 0.0 (min (width - boxWidth) (x + 6.0))
                    let boxY = max 0.0 (min (height - boxHeight) (y - boxHeight - 6.0))

                    dc.DrawRoundedRectangle(Ink.brush roles.Raised, Ink.pen roles.Separator 1.0, Rect(boxX, boxY, boxWidth, boxHeight), Radius.Sm, Radius.Sm)
                    dc.DrawText(text, Point(boxX + Space.S8, boxY + Space.S4))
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
