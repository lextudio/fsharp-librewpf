namespace Pulse.App

open System
open System.Diagnostics
open System.Globalization
open System.Runtime.CompilerServices
open System.Runtime.InteropServices
open System.Windows
open System.Windows.Input
open System.Windows.Media
open System.Windows.Media.Animation
open Pulse.Metrics
open Pulse.UI
open Pulse.App.Views

/// Imperative glue between the sampler and the XAML shell. The render tick,
/// not a DispatcherTimer, drives both sampling and the frame meter: changes
/// made here are part of the frame that is about to be presented.
type DashboardController(window: Dashboard) =
    let vm = DashboardVm()
    let reader = MetricsReader()
    let history = ResizeArray<float>()
    let frameHistory = ResizeArray<float>()
    let startup = Stopwatch.StartNew()
    let mutable frames = 0
    let mutable renderTicks = 0
    let mutable dropped = 0
    let mutable firstFrame = true
    let mutable frameElapsed = 0.0
    let mutable scroll = 0.0
    let mutable paused = false
    let mutable lastFrame = Stopwatch.GetTimestamp()
    let trace = Environment.GetEnvironmentVariable "PULSE_TRACE" = "1"
    let mutable samples = 0
    let mutable lastSnapshot : Snapshot option = None

    let renderer =
        match AppContext.GetData "LibreWPF.RequestedRendererMode" with
        | :? string as value when not (String.IsNullOrWhiteSpace value) -> value
        | _ -> "ManagedPortable"

    let badge = if RuntimeFeature.IsDynamicCodeSupported then "JIT" else "AOT"

    let sample () =
        try
            samples <- samples + 1
            let snapshot = reader.Read()
            lastSnapshot <- Some snapshot
            vm.Apply snapshot

            if history.Count = 0 then
                // A flat line is better than an empty chart while the first
                // second of samples is collected.
                for _ in 1 .. 90 do
                    history.Add(float snapshot.Cpu.Total)
            else
                history.Add(float snapshot.Cpu.Total)

            while history.Count > 90 do
                history.RemoveAt 0

            window.Trace.SetValues(history.ToArray())
            window.Gauge.SetValue(float snapshot.Cpu.Total)
            window.Die.SetValues(snapshot.Cpu.PerCore |> Array.map float, snapshot.Topology.PerformanceCores)

            let memory = snapshot.Memory
            let used = max 0L<B> (memory.TotalBytes - memory.FreeBytes - memory.InactiveBytes)
            window.MemoryBar.SetValues(float memory.WiredBytes, float memory.CompressedBytes, float used, float memory.TotalBytes)

            if trace then
                Console.WriteLine(
                    String.Format(
                        CultureInfo.InvariantCulture,
                        "sample {0} cpu={1} status='{2}'",
                        samples,
                        vm.CpuText,
                        vm.StatusText
                    )
                )
        with ex ->
            if trace then
                Console.WriteLine("sample failed: " + ex.ToString())

    let breathe =
        let animation = DoubleAnimation(0.72, 1.0, Duration(TimeSpan.FromSeconds 1.4))
        animation.AutoReverse <- true
        animation.RepeatBehavior <- RepeatBehavior.Forever
        animation

    let onRender =
        EventHandler(fun _ _ ->
            let now = Stopwatch.GetTimestamp()
            let elapsed = float (now - lastFrame) / float Stopwatch.Frequency
            lastFrame <- now

            if paused then
                ()
            else
              renderTicks <- renderTicks + 1
              frames <- frames + 1
              frameElapsed <- frameElapsed + elapsed
              scroll <- scroll + elapsed

              if firstFrame then
                  firstFrame <- false
                  vm.StartupText <- String.Format(CultureInfo.InvariantCulture, "startup {0:F0} ms", startup.Elapsed.TotalMilliseconds)

              let elapsedMs = elapsed * 1000.0
              if elapsedMs > 25.0 then
                  dropped <- dropped + 1

              frameHistory.Add elapsedMs

              while frameHistory.Count > 120 do
                  frameHistory.RemoveAt 0

              window.FrameGraph.SetValues(frameHistory.ToArray())

              if frameElapsed >= 1.0 then
                  sample ()
                  scroll <- 0.0

                  let sorted = frameHistory |> Seq.sort |> Seq.toArray

                  let percentile p =
                      if sorted.Length = 0 then 0.0
                      else sorted[int (Math.Round(p * float (sorted.Length - 1)))]

                  vm.FpsText <- String.Format(CultureInfo.InvariantCulture, "{0:F1} fps", float frames / frameElapsed)
                  vm.FrameText <-
                      String.Format(
                          CultureInfo.InvariantCulture,
                          "p50 {0:F1}  p95 {1:F1}  p99 {2:F1} ms  ·  {3} dropped",
                          percentile 0.50,
                          percentile 0.95,
                          percentile 0.99,
                          dropped
                      )

                  frames <- 0
                  frameElapsed <- 0.0

              window.Trace.Scroll <- scroll)
    let togglePause () =
        paused <- not paused
        vm.PauseText <- if paused then "PAUSED" else "LIVE"
        lastFrame <- Stopwatch.GetTimestamp()

        if paused then
            window.PulseTitle.BeginAnimation(UIElement.OpacityProperty, null)
        else
            window.PulseTitle.BeginAnimation(UIElement.OpacityProperty, breathe)

    let handleKey (key: Key) (isRepeat: bool) =
        if key = Key.Space && not isRepeat then
            togglePause ()
            true
        else
            false

    let onKey (e: KeyEventArgs) =
        if handleKey e.Key e.IsRepeat then
            e.Handled <- true

    do
        window.DataContext <- vm
        vm.RuntimeBadge <- badge
        vm.RuntimeText <-
            String.Format(
                CultureInfo.InvariantCulture,
                "{0} · {1} · {2}",
                badge,
                RuntimeInformation.ProcessArchitecture,
                renderer
            )

        // A continuous animation keeps the portable compositor presenting
        // frames while the dashboard is idle. Without it the first frame can
        // remain on screen after the text/chart invalidations.
        window.PulseTitle.BeginAnimation(UIElement.OpacityProperty, breathe)

        CompositionTarget.Rendering.AddHandler onRender
        window.KeyDown.Add onKey

        window.Closed.Add(fun _ ->
            CompositionTarget.Rendering.RemoveHandler onRender)

        sample ()

    member _.Vm = vm
    member _.LastSnapshot = lastSnapshot
    member _.Paused = paused
    member _.SampleCount = samples
    member _.RenderTicks = renderTicks
    member _.FrameCount = frameHistory.Count
    member _.Scroll = scroll
    member _.TogglePause() = togglePause ()
    member _.HandleKey(key: Key, isRepeat: bool) = handleKey key isRepeat
