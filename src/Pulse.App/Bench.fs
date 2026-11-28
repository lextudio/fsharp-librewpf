module Pulse.App.Bench

open System
open System.Diagnostics
open System.Globalization
open System.IO
open System.Runtime.CompilerServices
open System.Runtime.InteropServices
open System.Text.Json
open System.Windows
open System.Windows.Threading

/// Runs the live dashboard for a fixed interval, then prints one deterministic
/// JSON object (or a human summary) and exits. The scene is the real Vitals
/// view; use a visible, active window for meaningful frame numbers.
let run (app: Application) (controller: DashboardController) (seconds: int) (json: bool) =
    let finish () =
        let stats = controller.BenchmarkStats()

        if stats.Frames = 0 then
            Console.Error.WriteLine("bench: no frames measured; run with the window on an active display")
            app.Shutdown 1
            Console.Out.Flush()
            Environment.Exit 1

        let proc = Process.GetCurrentProcess()

        try
            proc.Refresh()
        with _ ->
            ()

        let rssMb = float proc.WorkingSet64 / (1024.0 * 1024.0)

        if json then
            use stream = Console.OpenStandardOutput()
            use writer = new Utf8JsonWriter(stream, JsonWriterOptions(Indented = true))
            writer.WriteStartObject()
            writer.WriteNumber("startup_ms", controller.StartupMilliseconds)
            writer.WriteNumber("rss_mb", rssMb)
            writer.WriteNumber("frame_p50_ms", stats.P50)
            writer.WriteNumber("frame_p95_ms", stats.P95)
            writer.WriteNumber("frame_p99_ms", stats.P99)
            writer.WriteNumber("fps", stats.Fps)
            writer.WriteNumber("dropped_frames", stats.Dropped)
            writer.WriteBoolean("aot", not RuntimeFeature.IsDynamicCodeSupported)
            writer.WriteString("arch", RuntimeInformation.ProcessArchitecture.ToString())
            writer.WriteString("renderer", controller.RendererName)
            writer.WriteBoolean("xsg", true)
            writer.WriteNumber("seconds", stats.Seconds)
            writer.WriteNumber("frames", stats.Frames)
            writer.WriteEndObject()
            writer.Flush()
            Console.WriteLine()
        else
            Console.WriteLine(
                String.Format(
                    CultureInfo.InvariantCulture,
                    "startup {0:F0} ms · rss {1:F1} MB · p50 {2:F1} ms · p95 {3:F1} ms · p99 {4:F1} ms · {5} dropped · {6:F1} fps",
                    controller.StartupMilliseconds,
                    rssMb,
                    stats.P50,
                    stats.P95,
                    stats.P99,
                    stats.Dropped,
                    stats.Fps
                )
            )

        app.Shutdown 0
        Console.Out.Flush()
        Environment.Exit 0

    let measurement = DispatcherTimer(Interval = TimeSpan.FromSeconds(float (max 1 seconds)))
    measurement.Tick.Add(fun _ ->
        measurement.Stop()
        finish ())

    // A display-less/occluded session must not hang bench.sh forever.
    // The watchdog must outlive the requested measurement as well as the
    // warmup; it is stopped when the measurement starts and when it finishes.
    let watchdog = DispatcherTimer(Interval = TimeSpan.FromSeconds(float (max 30 (seconds + 30))))
    watchdog.Tick.Add(fun _ ->
        watchdog.Stop()
        Console.Error.WriteLine("bench: no rendered frame before the watchdog; run with the window on an active display")
        app.Shutdown 1
        Console.Out.Flush()
        Environment.Exit 1)

    // Do not count the startup gap: wait until the first real frame and a
    // frame tick have happened, then measure for the requested interval.
    let warmup = DispatcherTimer(Interval = TimeSpan.FromMilliseconds 500.0)
    warmup.Tick.Add(fun _ ->
        if controller.StartupMilliseconds > 0.0 && controller.RenderTicks > 0 then
            warmup.Stop()
            watchdog.Stop()
            controller.StartBenchmark()
            measurement.Start())

    watchdog.Start()

    if Environment.GetEnvironmentVariable "PULSE_BENCH_NO_RENDER" <> "1" then
        warmup.Start()
