namespace Pulse.UI

open System.Windows.Media

/// Design tokens as CLR values. XAML reads them with {x:Static}, which keeps
/// the generated F# free of integer-to-byte Color.FromArgb conversions (a
/// current printer limitation).
type Palette =
    static member Background = Color.FromRgb(5uy, 7uy, 13uy)
    static member Panel = Color.FromRgb(13uy, 20uy, 36uy)
    static member Border = Color.FromRgb(28uy, 43uy, 69uy)
    static member Text = Color.FromRgb(230uy, 241uy, 255uy)
    static member Dim = Color.FromRgb(108uy, 131uy, 158uy)
    static member Accent = Color.FromRgb(34uy, 211uy, 238uy)
