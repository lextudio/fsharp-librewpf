/// macOS shell integration: title bar fusion and the native menu bar, through the published
/// LibreWPF API (System.Windows.Platform.MacOS).
module Pulse.App.MacShell

open System
open System.Windows
open System.Windows.Controls
open Pulse.App.Views
open System.Windows.Platform.MacOS

let apply (window: Dashboard) =
    // Fusion: the toolbar row sits under the transparent title bar; the window buttons stay.
    MacWindow.SetExtendsContentIntoTitleBar(window, true)

    MacMenu.ApplicationName <- "Pulse"
    let menu = Menu()
    let showView (index: int) = window.ViewSwitch.Select index

    let viewMenu = MenuItem(Header = "_View")
    for (index, title) in [ (0, "Vitals"); (1, "Silicon"); (2, "Proof") ] do
        let item = MenuItem(Header = title, InputGestureText = String.Format(System.Globalization.CultureInfo.InvariantCulture, "Cmd+{0}", index + 1))
        item.Click.Add(fun _ -> showView index)
        viewMenu.Items.Add item |> ignore

    let appearanceMenu = MenuItem(Header = "Appearance")

    let appearanceItems =
        [ for title in [ "Auto"; "Light"; "Dark" ] ->
              let item = MenuItem(Header = title, IsCheckable = true)
              appearanceMenu.Items.Add item |> ignore
              item ]

    let syncAppearance () =
        appearanceItems
        |> List.iteri (fun index item -> item.IsChecked <- (index = window.AppearanceSwitch.SelectedIndex))

    appearanceItems
    |> List.iteri (fun index item ->
        item.Click.Add(fun _ ->
            window.AppearanceSwitch.Select index
            syncAppearance ()))

    viewMenu.Items.Add(Separator()) |> ignore
    viewMenu.Items.Add appearanceMenu |> ignore
    syncAppearance ()
    window.AppearanceSwitch.SelectionChanged.Add(fun _ -> syncAppearance ())

    menu.Items.Add viewMenu |> ignore
    menu.Items.Add(MenuItem(Header = "_Window")) |> ignore

    match window.Content with
    | :? Grid as root -> root.Children.Add menu |> ignore
    | _ -> ()

    MacMenu.SetUsesNativeMenuBar(menu, true)
