module Pulse.App.Capture

open System
open System.Windows
open System.Windows.Threading
open Pulse.App.Views

/// Lets the live dashboard settle for a few frames, saves its own window, and
/// exits. Used for README screenshots and release artifacts.
let run (app: Application) (window: Dashboard) (controller: DashboardController) (path: string) (freeze: bool) =
    if freeze then
        controller.Freeze ()

    let activate = DispatcherTimer(Interval = TimeSpan.FromMilliseconds 700.0)

    activate.Tick.Add(fun _ ->
        activate.Stop()
        window.Activate() |> ignore)

    activate.Start()

    let timer = DispatcherTimer(Interval = TimeSpan.FromSeconds 8.0)

    timer.Tick.Add(fun _ ->
        timer.Stop()

        match MacWindowCapture.save path window.Title with
        | Ok size ->
            Console.WriteLine("captured " + size + " -> " + path)
            app.Shutdown 0
            Console.Out.Flush()
            Environment.Exit 0
        | Error reason ->
            Console.WriteLine("capture failed: " + reason)
            app.Shutdown 1
            Console.Out.Flush()
            Environment.Exit 1)

    timer.Start()
