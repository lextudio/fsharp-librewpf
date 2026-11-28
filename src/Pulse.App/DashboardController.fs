namespace Pulse.App

open System
open System.Diagnostics
open System.Globalization
open System.IO
open System.Runtime.CompilerServices
open System.Runtime.InteropServices
open System.Windows
open System.Windows.Input
open System.Windows.Media
open System.Windows.Media.Animation
open Pulse.Metrics
open Pulse.UI
open Pulse.App.Views

type BenchmarkStats =
    { P50: float
      P95: float
      P99: float
      Fps: float
      Dropped: int
      Seconds: float
      Frames: int }

/// Imperative glue between the sampler and the XAML shell. The render tick,
/// not a DispatcherTimer, drives both sampling and the frame meter: changes
/// made here are part of the frame that is about to be presented.
type DashboardController(window: Dashboard, ?source: IMetricsSource) =
    let vm = DashboardVm()
    let reader = defaultArg source (MetricsReader() :> IMetricsSource)
    let history = ResizeArray<float>()
    let frameHistory = ResizeArray<float>()
    let benchHistory = ResizeArray<float>()
    let mutable frames = 0
    let mutable renderTicks = 0
    let mutable dropped = 0
    let mutable frameP50 = 0.0
    let mutable frameP95 = 0.0
    let mutable frameP99 = 0.0
    let mutable fpsValue = 0.0
    let mutable benchmarking = false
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

    let rebuildProof () =
        let aot =
            if RuntimeFeature.IsDynamicCodeSupported then "no (JIT)"
            else "yes (JIT disabled)"

        let rss =
            match lastSnapshot with
            | Some snapshot -> Format.bytes snapshot.ProcessRssBytes
            | None -> "—"

        let binary =
            match Environment.ProcessPath with
            | null -> "—"
            | path ->
                try
                    let file = FileInfo(path)
                    Format.bytes (int64 file.Length * 1L<B>)
                with _ ->
                    "—"

        let version =
            match typeof<Dashboard>.Assembly.GetName().Version with
            | null -> "—"
            | value -> value.ToString()

        let startupText =
            if firstFrame then "—"
            else String.Format(CultureInfo.InvariantCulture, "{0:F0} ms", StartupClock.elapsedMilliseconds ())

        vm.ProofText <-
            String.Format(
                CultureInfo.InvariantCulture,
                "NativeAOT     {0}\nXAML          XSG compiled, early-bound bindings\nTheme         Aero2 micro-theme (XSG)\nRenderer      {1}\nArchitecture  {2}\nVersion       {3}\nStartup       {4}\nWorking set   {5}\nBinary        {6}",
                aot,
                renderer,
                RuntimeInformation.ProcessArchitecture,
                version,
                startupText,
                rss,
                binary
            )

    let sample () =
        try
            samples <- samples + 1
            let snapshot = reader.Read()
            lastSnapshot <- Some snapshot
            vm.Apply snapshot
            rebuildProof ()

            if history.Count = 0 then
                // A flat line is better than an empty chart while the first
                // second of samples is collected.
                for _ in 1 .. 90 do
                    history.Add(float snapshot.Cpu.Total)
            else
                history.Add(float snapshot.Cpu.Total)

            while history.Count > 90 do
                history.RemoveAt 0

            let perCore = snapshot.Cpu.PerCore |> Array.map float
            window.Trace.SetValues(history.ToArray())
            window.Gauge.SetValue(float snapshot.Cpu.Total)
            window.Die.SetValues(perCore, snapshot.Topology.PerformanceCores)
            window.SiliconLargeDie.SetValues(perCore, snapshot.Topology.PerformanceCores)
            window.Heatmap.Push(perCore, snapshot.Topology.PerformanceCores)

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
            elif firstFrame then
                firstFrame <- false
                StartupClock.stop ()
                vm.StartupText <- String.Format(CultureInfo.InvariantCulture, "startup {0:F0} ms", StartupClock.elapsedMilliseconds ())
                rebuildProof ()
                frameElapsed <- 0.0
                scroll <- 0.0
            else
                renderTicks <- renderTicks + 1
                frames <- frames + 1
                frameElapsed <- frameElapsed + elapsed
                scroll <- scroll + elapsed

                let elapsedMs = elapsed * 1000.0
                if elapsedMs > 25.0 then
                    dropped <- dropped + 1

                frameHistory.Add elapsedMs

                if benchmarking then
                    benchHistory.Add elapsedMs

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

                    fpsValue <- float frames / frameElapsed
                    frameP50 <- percentile 0.50
                    frameP95 <- percentile 0.95
                    frameP99 <- percentile 0.99
                    vm.FpsText <- String.Format(CultureInfo.InvariantCulture, "{0:F1} fps", fpsValue)
                    vm.FrameText <-
                        String.Format(
                            CultureInfo.InvariantCulture,
                            "p50 {0:F1}  p95 {1:F1}  p99 {2:F1} ms  ·  {3} dropped",
                            frameP50,
                            frameP95,
                            frameP99,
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

    let showVitals () =
        window.VitalsView.Visibility <- Visibility.Visible
        window.SiliconView.Visibility <- Visibility.Collapsed
        window.ProofView.Visibility <- Visibility.Collapsed

    let showSilicon () =
        window.VitalsView.Visibility <- Visibility.Collapsed
        window.SiliconView.Visibility <- Visibility.Visible
        window.ProofView.Visibility <- Visibility.Collapsed

    let showProof () =
        window.VitalsView.Visibility <- Visibility.Collapsed
        window.SiliconView.Visibility <- Visibility.Collapsed
        window.ProofView.Visibility <- Visibility.Visible

    let handleKey (key: Key) (isRepeat: bool) =
        if key = Key.Space && not isRepeat then
            togglePause ()
            true
        elif key = Key.D1 || key = Key.NumPad1 then
            showVitals ()
            true
        elif key = Key.D2 || key = Key.NumPad2 then
            showSilicon ()
            true
        elif key = Key.D3 || key = Key.NumPad3 then
            showProof ()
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
        window.VitalsTab.MouseLeftButtonUp.Add(fun _ -> showVitals ())
        window.SiliconTab.MouseLeftButtonUp.Add(fun _ -> showSilicon ())
        window.ProofTab.MouseLeftButtonUp.Add(fun _ -> showProof ())
        window.VitalsTab.Cursor <- Cursors.Hand
        window.SiliconTab.Cursor <- Cursors.Hand
        window.ProofTab.Cursor <- Cursors.Hand
        rebuildProof ()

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
    member _.FrameP50 = frameP50
    member _.FrameP95 = frameP95
    member _.FrameP99 = frameP99
    member _.Fps = fpsValue
    member _.DroppedFrames = dropped
    member _.StartupMilliseconds = if firstFrame then 0.0 else StartupClock.elapsedMilliseconds ()
    member _.RendererName = renderer

    member _.Freeze() =
        paused <- true
        vm.PauseText <- "FROZEN"
        window.PulseTitle.BeginAnimation(UIElement.OpacityProperty, null)

        let cpuHistory =
            Array.init 90 (fun index ->
                50.0 + 25.0 * Math.Sin(float index / 7.0) + 8.0 * Math.Cos(float index / 3.0))

        let frameHistory =
            Array.init 120 (fun index ->
                5.0 + 2.0 * Math.Sin(float index / 9.0) + 1.4 * Math.Cos(float index / 4.0))

        let silicon = [| 25.0; 40.0; 55.0; 70.0; 85.0; 45.0; 60.0; 75.0; 30.0; 50.0 |]

        let heat =
            Array.init 60 (fun sample ->
                Array.init 10 (fun core ->
                    60.0 + 35.0 * Math.Sin(float (sample + core * 7) / 5.0)))

        window.Trace.SetValues cpuHistory
        window.FrameGraph.SetValues frameHistory
        window.Gauge.SetValue 62.0
        window.Die.SetValues(silicon, 8)
        window.SiliconLargeDie.SetValues(silicon, 8)
        window.Heatmap.SetHistory(heat, 8)
        window.MemoryBar.SetValues(3.2e9, 4.8e9, 9.6e9, 16.0e9)

        vm.CpuText <- "62%"
        vm.MemoryText <- "9.6 GB / 16.0 GB"
        vm.LoadText <- "load 2.31  1.98  1.74"
        vm.MemoryDetail <- "wired 3.2 GB  ·  compressed 4.8 GB"
        vm.CoreText <- "8 P + 2 E"
        vm.SiliconText <- "10 cores · 8 P + 2 E · 62% total"
        vm.NetworkText <- "↓ 12.4 MB/s   ↑ 1.1 MB/s"
        vm.StorageText <- "storage 136.6 GB free / 926.4 GB"
        vm.FrameText <- "p50 8.1  p95 12.4  p99 16.2 ms  ·  0 dropped"
        vm.FpsText <- "60.0 fps"
        vm.StartupText <- "startup 41 ms"
        vm.StatusText <- "frozen snapshot · deterministic scene"
        vm.ProofText <- "Frozen deterministic scene\nNativeAOT check: compare JIT and AOT captures"
        window.InvalidateVisual()

    member _.StartBenchmark() =
        benchHistory.Clear()
        benchmarking <- true

    member _.BenchmarkStats() =
        let sorted = benchHistory |> Seq.sort |> Seq.toArray
        let totalMs = benchHistory |> Seq.sum
        let seconds = totalMs / 1000.0

        let percentile p =
            if sorted.Length = 0 then 0.0
            else sorted[int (Math.Round(p * float (sorted.Length - 1)))]

        { P50 = percentile 0.50
          P95 = percentile 0.95
          P99 = percentile 0.99
          Fps = if seconds > 0.0 then float sorted.Length / seconds else 0.0
          Dropped = benchHistory |> Seq.filter (fun ms -> ms > 25.0) |> Seq.length
          Seconds = seconds
          Frames = sorted.Length }
    member _.TogglePause() = togglePause ()
    member _.HandleKey(key: Key, isRepeat: bool) = handleKey key isRepeat

    member self.ShowView(view: string, freeze: bool) =
        if freeze then
            self.Freeze()

        let name = if isNull view then "vitals" else view.ToLowerInvariant()

        match name with
        | "silicon" -> showSilicon ()
        | "proof" -> showProof ()
        | _ -> showVitals ()
