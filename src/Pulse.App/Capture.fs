module Pulse.App.Capture

open System
open System.Windows
open System.Windows.Threading
open Pulse.App.Views

/// Lets the live dashboard settle for a few frames, saves its own window, and
/// exits. Used for README screenshots and release artifacts.
let run
    (app: Application)
    (window: Dashboard)
    (controller: DashboardController)
    (path: string)
    (freeze: bool)
    (view: string)
    =
    if freeze then
        window.WindowStyle <- WindowStyle.None
        window.ResizeMode <- ResizeMode.NoResize

    controller.ShowView(view, freeze)

    let activate = DispatcherTimer(Interval = TimeSpan.FromMilliseconds 700.0)

    activate.Tick.Add(fun _ ->
        activate.Stop()
        window.Activate() |> ignore)

    activate.Start()

    // The window can take a moment to become visible, and the first launch of a
    // freshly published AOT app is slower than later runs. Try once after the
    // scene settles and then retry for a few more seconds before failing.
    let mutable attempts = 0

    let timer = DispatcherTimer(Interval = TimeSpan.FromSeconds 1.0)

    timer.Tick.Add(fun _ ->
        attempts <- attempts + 1

        match MacWindowCapture.save path window.Title with
        | Ok size ->
            timer.Stop()
            Console.WriteLine("captured " + size + " -> " + path)
            app.Shutdown 0
            Console.Out.Flush()
            Environment.Exit 0
        | Error reason ->
            if attempts >= 12 then
                timer.Stop()
                Console.Error.WriteLine("capture failed: " + reason)
                app.Shutdown 1
                Console.Out.Flush()
                Environment.Exit 1)

    let settle = DispatcherTimer(Interval = TimeSpan.FromSeconds 7.0)

    settle.Tick.Add(fun _ ->
        settle.Stop()
        timer.Start())

    settle.Start()
