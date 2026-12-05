namespace Pulse.Theme

open System.Windows
open System.Windows.Controls
open System.Windows.Media

/// The six text roles of docs/design-system.md section 2.
type TextRole =
    | None = 0
    | Hero = 1
    | Metric = 2
    | Body = 3
    | Subhead = 4
    | PanelTitle = 5
    | Caption = 6

/// `theme:Typography.Role="Metric"` applies family, size, line height and the role's colour
/// (a live token brush, so appearance and accent changes reach every text block).
type Typography private () =
    static let spec (role: TextRole) =
        match role with
        | TextRole.Hero -> TextStyles.Hero
        | TextRole.Metric -> TextStyles.Metric
        | TextRole.Subhead -> TextStyles.Subhead
        | TextRole.PanelTitle -> TextStyles.PanelTitle
        | TextRole.Caption -> TextStyles.Caption
        | _ -> TextStyles.Body

    static let brush (role: TextRole) : Brush =
        match role with
        | TextRole.Hero -> TokenBrushes.AccentText :> Brush
        | TextRole.Subhead
        | TextRole.PanelTitle
        | TextRole.Caption -> TokenBrushes.SecondaryLabel :> Brush
        | _ -> TokenBrushes.Label :> Brush

    static let apply (target: DependencyObject) (role: TextRole) =
        match target with
        | :? TextBlock as block when role <> TextRole.None ->
            let style = spec role
            block.FontFamily <- FontFamily(style.Family)
            block.FontSize <- style.Size
            block.LineHeight <- style.LineHeight
            block.Foreground <- brush role
            if role = TextRole.PanelTitle then block.FontWeight <- FontWeights.SemiBold
        | _ -> ()

    static let roleProperty =
        DependencyProperty.RegisterAttached(
            "Role",
            typeof<TextRole>,
            typeof<Typography>,
            PropertyMetadata(TextRole.None, PropertyChangedCallback(fun target args -> apply target (args.NewValue :?> TextRole)))
        )

    static member RoleProperty = roleProperty
    static member GetRole(target: DependencyObject) = target.GetValue roleProperty :?> TextRole
    static member SetRole(target: DependencyObject, role: TextRole) = target.SetValue(roleProperty, role)
