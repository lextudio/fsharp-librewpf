namespace Pulse.Theme

open System.Windows

/// Thickness tokens for XAML (`{x:Static theme:Spacing.All12}`): the only margins and paddings a
/// view may use. Every number comes from `Space`.
type Spacing private () =
    static member Zero = Thickness 0.0
    static member All4 = Thickness Space.S4
    static member All6 = Thickness Space.S6
    static member All8 = Thickness Space.S8
    static member All12 = Thickness Space.S12
    static member All20 = Thickness Space.S20
    static member Top4 = Thickness(0.0, Space.S4, 0.0, 0.0)
    static member Top6 = Thickness(0.0, Space.S6, 0.0, 0.0)
    static member Top8 = Thickness(0.0, Space.S8, 0.0, 0.0)
    static member Top12 = Thickness(0.0, Space.S12, 0.0, 0.0)
    static member Bottom4 = Thickness(0.0, 0.0, 0.0, Space.S4)
    static member Bottom8 = Thickness(0.0, 0.0, 0.0, Space.S8)
    static member Bottom12 = Thickness(0.0, 0.0, 0.0, Space.S12)
    static member Left4 = Thickness(Space.S4, 0.0, 0.0, 0.0)
    static member Left8 = Thickness(Space.S8, 0.0, 0.0, 0.0)
    static member Right8 = Thickness(0.0, 0.0, Space.S8, 0.0)
    static member Right12 = Thickness(0.0, 0.0, Space.S12, 0.0)
    /// Left/right window margin, 12 below the toolbar and above the bottom bar.
    static member Content = Thickness(Space.S20, Space.S12, Space.S20, Space.S12)
    static member Toolbar = Thickness(Space.S12, 0.0, Space.S20, 0.0)
    static member StatusBar = Thickness(Space.S20, 0.0, Space.S20, 0.0)
    /// Chip padding: 4 vertical, 8 horizontal.
    static member Chip = Thickness(Space.S8, Space.S4, Space.S8, Space.S4)

type Radii private () =
    static member Sm = CornerRadius Radius.Sm
    static member Md = CornerRadius Radius.Md

type Borders private () =
    /// The one border width: 1 px.
    static member Hairline = Thickness 1.0

/// Fixed sizes: the toolbar row, bottom bar, gutter track, control height and status dot.
type Sizes private () =
    static member Toolbar = GridLength 52.0
    static member StatusBar = GridLength 22.0
    static member Gutter = GridLength Space.S12
    /// Key column of the Proof facts table.
    static member KeyColumn = GridLength 120.0
    /// Line height shared by both columns of a facts table, so rows stay aligned.
    static member TableRow = 18.0
    static member Control = 24.0
    static member Dot = 6.0
