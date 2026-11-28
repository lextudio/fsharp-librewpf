module Pulse.App.StartupClock

open System.Diagnostics

let mutable private clock: Stopwatch = null

/// Called at the first line of main, before the theme/app/window are created.
let start () =
    if isNull clock then
        clock <- Stopwatch.StartNew()

let stop () =
    if not (isNull clock) then
        clock.Stop()

let elapsedMilliseconds () =
    if isNull clock then 0.0 else clock.Elapsed.TotalMilliseconds
