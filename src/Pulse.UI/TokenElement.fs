namespace Pulse.UI

open System.Windows
open Pulse.Theme

/// Base class of the custom-drawn controls: redraws when the appearance or accent changes.
[<AbstractClass>]
type TokenElement() as this =
    inherit FrameworkElement()

    do Tokens.changed.Add(fun () -> this.InvalidateVisual())
