module Pulse.App.Record

open System
open System.Globalization
open System.IO
open System.Windows
open System.Windows.Threading
open Pulse.Metrics

/// Records the live metrics for a fixed interval, writes the snapshot stream,
/// and exits. The same JSON can be loaded by `Pulse replay`.
let run (app: Application) (controller: DashboardController) (recorder: RecordingSource) (path: string) (seconds: int) =
    let write () =
        let directory = Path.GetDirectoryName(Path.GetFullPath path)

        if not (String.IsNullOrEmpty directory) then
            Directory.CreateDirectory directory |> ignore

        let snapshots = recorder.Snapshots
        SnapshotCodec.save path snapshots
        Console.WriteLine(String.Format(CultureInfo.InvariantCulture, "recorded {0} snapshots -> {1}", snapshots.Length, path))
        app.Shutdown 0
        Console.Out.Flush()
        Environment.Exit 0

    let measure = DispatcherTimer(Interval = TimeSpan.FromSeconds(float (max 1 seconds)))
    measure.Tick.Add(fun _ ->
        measure.Stop()
        write ())

    let watchdog = DispatcherTimer(Interval = TimeSpan.FromSeconds(float (max 30 (seconds + 30))))
    watchdog.Tick.Add(fun _ ->
        watchdog.Stop()
        Console.Error.WriteLine("record: no rendered frame before the watchdog; run with the window on an active display")
        app.Shutdown 1
        Console.Out.Flush()
        Environment.Exit 1)

    let warmup = DispatcherTimer(Interval = TimeSpan.FromMilliseconds 500.0)
    warmup.Tick.Add(fun _ ->
        if controller.StartupMilliseconds > 0.0 && controller.RenderTicks > 0 then
            warmup.Stop()
            watchdog.Stop()
            measure.Start())

    watchdog.Start()
    warmup.Start()
