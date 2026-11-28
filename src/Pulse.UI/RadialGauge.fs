namespace Pulse.UI

open System
open System.Windows
open System.Windows.Media
open Pulse.Theme

/// A segmented 270-degree gauge. The value is read once per second; the
/// control redraws only when it changes.
type RadialGauge() as this =
    inherit TokenElement()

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

            let roles = Tokens.current ()
            dc.DrawEllipse(null, Ink.pen roles.Separator 1.0, center, outer + Space.S4, outer + Space.S4)

            for index in 0 .. ticks - 1 do
                let angle = start + sweep * float index / float (ticks - 1)
                let radians = angle * Math.PI / 180.0
                let dx = Math.Cos radians
                let dy = Math.Sin radians

                let from = Point(center.X + dx * inner, center.Y + dy * inner)
                let toPoint = Point(center.X + dx * outer, center.Y + dy * outer)

                let pen =
                    if index < activeTicks then
                        // The arc is the load ramp; its leading tick is drawn in the label colour.
                        if index = activeTicks - 1 then Ink.pen roles.Label 3.0
                        else Ink.pen (Ink.ramp roles (100.0 * float index / float (ticks - 1))) 3.0
                    else
                        Ink.pen roles.Separator 3.0

                dc.DrawLine(pen, from, toPoint)
