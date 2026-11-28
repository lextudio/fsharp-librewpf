namespace Pulse.UI

open System
open System.Windows
open System.Windows.Automation
open System.Windows.Automation.Peers
open System.Windows.Automation.Provider
open System.Windows.Input
open System.Windows.Media
open Pulse.Theme

/// The selected label exposed as a value: assistive technology reads it and can set it by label.
/// The control has no item peers, so it is a custom control with the Value pattern rather than a
/// selection container it could not honestly describe.
type SegmentedControlAutomationPeer(owner: FrameworkElement, read: unit -> string, write: string -> bool) =
    inherit FrameworkElementAutomationPeer(owner)

    override _.GetAutomationControlTypeCore() = AutomationControlType.Custom
    override _.GetLocalizedControlTypeCore() = "segmented control"
    override _.GetClassNameCore() = "SegmentedControl"
    override _.IsKeyboardFocusableCore() = true

    override this.GetPattern(pattern: PatternInterface) =
        if pattern = PatternInterface.Value then box this else base.GetPattern pattern

    interface IValueProvider with
        member _.Value = read ()
        member _.IsReadOnly = false

        member _.SetValue(value: string) =
            if not (write value) then
                raise (ArgumentException("No segment is labelled that way.", nameof value))

/// A macOS-style segmented control: a raised track, the selected segment filled with the accent
/// and labelled with OnAccent, the others in SecondaryLabel. Labels are set as "A|B|C".
type SegmentedControl() as this =
    inherit TokenElement()

    let selectionChanged = Event<int>()
    let mutable labels: string[] = Array.empty<string>
    let mutable selected = 0
    let mutable renders = 0
    let mutable showFocusRing = false

    do
        this.Cursor <- Cursors.Hand
        this.Focusable <- true

    let segmentWidths (pixelsPerDip: float) =
        let roles = Tokens.current ()

        labels
        |> Array.map (fun label -> (Ink.text label TextStyles.Subhead roles.Label pixelsPerDip).Width + 2.0 * Space.S12)

    /// Raised when the user picks a segment.
    [<CLIEvent>]
    member _.SelectionChanged = selectionChanged.Publish

    member _.RenderCount = renders

    /// Draws the keyboard focus ring without keyboard focus (captures and design review).
    member this.ShowFocusRing
        with get () = showFocusRing
        and set (value: bool) =
            if value <> showFocusRing then
                showFocusRing <- value
                this.InvalidateVisual()

    member this.Labels
        with get () = String.Join("|", labels)
        and set (value: string) =
            labels <- if String.IsNullOrEmpty value then Array.empty<string> else value.Split '|'
            AutomationProperties.SetName(this, String.Join(", ", labels))
            this.InvalidateMeasure()
            this.InvalidateVisual()

    member this.SelectedIndex
        with get () = selected
        and set (value: int) =
            let next = max 0 (min (max 0 (labels.Length - 1)) value)

            if next <> selected then
                selected <- next
                this.InvalidateVisual()

    /// Moves the selection for a navigation key (arrows, Home, End), as a keyboard user would.
    /// Returns true when the key is one the control handles.
    member this.HandleKey(key: Key) =
        let last = labels.Length - 1

        match key with
        | Key.Left
        | Key.Up -> this.Select(max 0 (selected - 1)); last >= 0
        | Key.Right
        | Key.Down -> this.Select(min last (selected + 1)); last >= 0
        | Key.Home -> this.Select 0; last >= 0
        | Key.End -> this.Select last; last >= 0
        | _ -> false

    /// Selects a segment as a user click would, raising SelectionChanged.
    member this.Select(index: int) =
        if index >= 0 && index < labels.Length && index <> selected then
            selected <- index
            this.InvalidateVisual()
            selectionChanged.Trigger index

    override this.MeasureOverride(_: Size) =
        let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip
        Size(Array.sum (segmentWidths pixelsPerDip), Sizes.Control)

    override this.OnRender(dc: DrawingContext) =
        renders <- renders + 1
        let width = this.ActualWidth
        let height = this.ActualHeight

        if width > 0.0 && height > 0.0 && labels.Length > 0 then
            let roles = Tokens.current ()
            let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip
            let widths = segmentWidths pixelsPerDip
            dc.DrawRoundedRectangle(Ink.brush roles.Raised, null, Rect(0.0, 0.0, width, height), Radius.Sm, Radius.Sm)
            let mutable left = 0.0

            for index in 0 .. labels.Length - 1 do
                let segment = Rect(left, 0.0, widths[index], height)
                let isSelected = index = selected

                if isSelected then
                    dc.DrawRoundedRectangle(Ink.brush roles.Accent, null, segment, Radius.Sm, Radius.Sm)

                let text =
                    Ink.text labels[index] TextStyles.Subhead (if isSelected then roles.OnAccent else roles.SecondaryLabel) pixelsPerDip

                dc.DrawText(text, Point(segment.X + (segment.Width - text.Width) / 2.0, segment.Y + (segment.Height - text.Height) / 2.0))
                left <- left + widths[index]

            // The keyboard focus ring; a mouse click never focuses the control, as in AppKit.
            if this.IsKeyboardFocused || showFocusRing then
                // The stroke is centred on its rectangle, so inset by half of it to keep the ring inside.
                let ring = Space.S4 / 2.0
                let inset = ring / 2.0
                dc.DrawRoundedRectangle(null, Ink.pen roles.Accent ring, Rect(inset, inset, width - ring, height - ring), Radius.Sm, Radius.Sm)

    override this.OnCreateAutomationPeer() =
        SegmentedControlAutomationPeer(
            this,
            (fun () -> if selected >= 0 && selected < labels.Length then labels[selected] else String.Empty),
            fun value ->
                match Array.tryFindIndex ((=) value) labels with
                | Some index -> this.Select index; true
                | None -> false
        )
        :> AutomationPeer

    override this.OnGotKeyboardFocus(e: KeyboardFocusChangedEventArgs) =
        this.InvalidateVisual()
        base.OnGotKeyboardFocus e

    override this.OnLostKeyboardFocus(e: KeyboardFocusChangedEventArgs) =
        this.InvalidateVisual()
        base.OnLostKeyboardFocus e

    override this.OnKeyDown(e: KeyEventArgs) =
        if this.HandleKey e.Key then
            e.Handled <- true

        base.OnKeyDown e

    override this.OnMouseLeftButtonUp(e: MouseButtonEventArgs) =
        let pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip
        let x = e.GetPosition(this).X
        let widths = segmentWidths pixelsPerDip
        let mutable left = 0.0
        let mutable hit = -1

        for index in 0 .. widths.Length - 1 do
            if hit < 0 && x >= left && x < left + widths[index] then
                hit <- index

            left <- left + widths[index]

        if hit >= 0 then
            this.Select hit

        base.OnMouseLeftButtonUp e
