module Pulse.App.Replay

open System
open System.Windows
open System.Windows.Threading

/// Lets a replayed recording run for its snapshot count, then exits.
let run (app: Application) (seconds: int) =
    let timer = DispatcherTimer(Interval = TimeSpan.FromSeconds(float (max 1 seconds) + 1.0))
    timer.Tick.Add(fun _ ->
        timer.Stop()
        app.Shutdown 0
        Console.Out.Flush()
        Environment.Exit 0)
    timer.Start()
