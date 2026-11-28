module Pulse.App.SelfCheck

open System
open System.Globalization
open System.IO
open System.Runtime.CompilerServices
open System.Windows
open System.Windows.Automation
open System.Windows.Automation.Peers
open System.Windows.Automation.Provider
open System.Windows.Controls
open System.Windows.Data
open System.Windows.Input
open System.Windows.Media
open System.Windows.Threading
open Pulse.App.Views
open Pulse.Metrics
open Pulse.Theme

/// The M0 acceptance check. It runs after the dispatcher has presented the
/// first frames, then asserts the pieces the F# XSG/AOT path must keep
/// working. It does not rely on ContentRendered: the portable run loop shows
/// the window, but that WPF event is not a portable contract.
let run (app: Application) (window: Dashboard) (controller: DashboardController) =
    let results = ResizeArray<string * bool>()
    let mutable finished = false

    let check name condition =
        results.Add(name, condition)
        Console.WriteLine((if condition then "ok   " else "FAIL ") + name)

    let watchdog =
        DispatcherTimer(Interval = TimeSpan.FromSeconds 10.0)

    let finish () =
        if not finished then
            finished <- true
            watchdog.Stop()
            let failed = results |> Seq.exists (fun (_, ok) -> not ok)
            Console.WriteLine(if failed then "FAIL" else "PASS")
            app.Shutdown(if failed then 1 else 0)
            Console.Out.Flush()
            // The portable run loop is not required to return promptly from a
            // timer callback; a check process exits deterministically.
            Environment.Exit(if failed then 1 else 0)

    let verify (_: obj) (_: EventArgs) =
        if not finished then
            watchdog.Stop()

            let template = VisualTreeHelper.GetChildrenCount window > 0
            let root = if template then VisualTreeHelper.GetChild(window, 0) else null
            check "window template: Border" (root :? Border)
            check "window has layout" (window.ActualWidth > 0.0 && window.ActualHeight > 0.0)

            let trace = window.Trace
            check "named chart field exists" (not (isNull (box trace)))
            check "named chart has layout" (not (isNull (box trace)) && trace.ActualWidth > 0.0)
            check "chart rendered" (not (isNull (box trace)) && trace.RenderCount > 0)
            check "gauge rendered" (window.Gauge.RenderCount > 0)
            check "die rendered" (window.Die.RenderCount > 0)
            check "memory bar rendered" (window.MemoryBar.RenderCount > 0)
            check "frame graph rendered" (window.FrameGraph.RenderCount > 0)
            let expectedBadge =
                if RuntimeFeature.IsDynamicCodeSupported then "JIT" else "AOT"

            // Design tokens: appearance and accent switch the shared brushes in place, an unknown accent
            // falls back to system blue, and the SF font names resolve (no silent fallback).
            let originalAppearance = Tokens.currentAppearance ()
            let originalAccent = Tokens.currentAccentIndex ()
            let panelBrush = TokenBrushes.PanelBackground
            Tokens.apply Appearance.Dark 4
            let darkPanel = panelBrush.Color
            let darkBlue = TokenBrushes.Accent.Color
            Tokens.apply Appearance.Light 4
            check "tokens appearance switch" (panelBrush.Color <> darkPanel && Object.ReferenceEquals(panelBrush, TokenBrushes.PanelBackground))
            Tokens.apply Appearance.Dark 0
            check "tokens accent switch" (TokenBrushes.Accent.Color <> darkBlue)
            Tokens.apply Appearance.Dark 42
            check "tokens unknown accent is blue" (TokenBrushes.Accent.Color = darkBlue && Tokens.currentAccentIndex () = 4)
            Tokens.apply originalAppearance originalAccent

            let settingsAppearance = SystemSettings.appearance ()
            let settingsAccent = SystemSettings.accentIndex ()
            // AppleLocale exists in the global domain of every macOS user, so a read that always
            // returned Missing (broken P/Invoke) fails here instead of looking like "Light, blue".
            let globalReadWorks =
                match SystemSettings.read "AppleLocale" with
                | SystemSettings.Text value -> value.Length > 0
                | _ -> false

            check "system settings read global domain" globalReadWorks
            check "system settings readable" (
                (settingsAppearance = Appearance.Light || settingsAppearance = Appearance.Dark)
                && settingsAccent >= -1
                && settingsAccent <= 6
            )

            let widthOf (family: string) =
                let block = TextBlock(Text = "Hamburgefonstiv 0123456789", FontFamily = FontFamily(family), FontSize = 13.0)
                block.Measure(Size(Double.PositiveInfinity, Double.PositiveInfinity))
                block.DesiredSize.Width

            let unknown = widthOf "Pulse Not A Font"
            check "sf sans resolves" (abs (widthOf "System Font" - unknown) > 0.01)
            check "sf mono resolves" (abs (widthOf ".SF NS Mono" - unknown) > 0.01)
            // The shipped comma chains must resolve to their first entry, not to a later fallback.
            check "font chain sans" (abs (widthOf Fonts.Sans - widthOf "System Font") < 0.01)
            check "font chain mono" (abs (widthOf Fonts.Mono - widthOf ".SF NS Mono") < 0.01)

            check "runtime badge" (
                window.BadgeValue.Text = expectedBadge
                && controller.Vm.RuntimeText.Contains(expectedBadge)
            )

            let binding = BindingOperations.GetBinding(window.CpuValue, TextBlock.TextProperty)
            let path = if isNull binding || isNull binding.Path then "" else binding.Path.Path
            let parameters =
                if isNull binding || isNull binding.Path || isNull binding.Path.PathParameters then 0
                else binding.Path.PathParameters.Count

            check "compiled binding path" (parameters > 0)
            check "compiled binding descriptor" (path.Contains("(0)"))

            check "cpu text updated" (controller.Vm.CpuText <> "—")
            check "memory text updated" (controller.Vm.MemoryText <> "—")
            check "network text updated" (controller.Vm.NetworkText <> "network —")
            check "storage text updated" (controller.Vm.StorageText <> "storage —")

            match controller.LastSnapshot with
            | Some snapshot ->
                check "network counters read" (snapshot.Network.InterfaceCount > 0)
                check "storage capacity read" (snapshot.Storage.TotalBytes > 0L<B>)
            | None ->
                check "network counters read" false
                check "storage capacity read" false
            check "cpu binding applied" (String.Equals(window.CpuValue.Text, controller.Vm.CpuText, StringComparison.Ordinal))
            check "memory binding applied" (String.Equals(window.MemoryValue.Text, controller.Vm.MemoryText, StringComparison.Ordinal))
            check "status binding applied" (String.Equals(window.StatusValue.Text, controller.Vm.StatusText, StringComparison.Ordinal))
            check "fps binding applied" (String.Equals(window.FpsValue.Text, controller.Vm.FpsText, StringComparison.Ordinal))

            let missingWindowPath =
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pulse-missing-window.png")

            let missingWindowFailed =
                match MacWindowCapture.save missingWindowPath "Pulse window that does not exist" with
                | Error _ -> true
                | Ok _ -> false

            check "capture missing-window fail path" missingWindowFailed

            let beforeRepeat = controller.Paused
            controller.HandleKey(Key.Space, true) |> ignore
            check "space repeat ignored" (controller.Paused = beforeRepeat)

            match PresentationSource.FromVisual window with
            | null -> check "space routes to window" false
            | source ->
                let args = KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Space)
                args.RoutedEvent <- Keyboard.KeyDownEvent
                window.RaiseEvent args
                check "space routes to window" (controller.Paused <> beforeRepeat)

                if controller.Paused <> beforeRepeat then
                    controller.TogglePause()

            let roundTrip =
                { CapturedAt = DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero)
                  Cpu = { Total = 42.0<pct>; PerCore = [| 10.0<pct>; 20.0<pct>; 30.0<pct> |] }
                  Topology = { PerformanceCores = 2; EfficiencyCores = 1 }
                  Memory = { TotalBytes = 16L<B>; FreeBytes = 1L<B>; ActiveBytes = 2L<B>; InactiveBytes = 3L<B>; WiredBytes = 4L<B>; CompressedBytes = 5L<B> }
                  Network = { ReceiveBytesPerSecond = 12.5; TransmitBytesPerSecond = 2.5; InterfaceCount = 2 }
                  Storage = { TotalBytes = 100L<B>; FreeBytes = 25L<B> }
                  Load1 = 1.5
                  Load5 = 2.5
                  Load15 = 3.5
                  ProcessRssBytes = 64L<B> }

            let roundTripPath = Path.Combine(Path.GetTempPath(), "pulse-round-trip.json")
            SnapshotCodec.save roundTripPath [ roundTrip ]
            let loaded = SnapshotCodec.load roundTripPath |> List.head
            File.Delete roundTripPath
            check "record round-trip" (
                loaded.CapturedAt = roundTrip.CapturedAt
                && loaded.Cpu.Total = roundTrip.Cpu.Total
                && loaded.Cpu.PerCore = roundTrip.Cpu.PerCore
                && loaded.Topology = roundTrip.Topology
                && loaded.Memory = roundTrip.Memory
                && loaded.Network = roundTrip.Network
                && loaded.Storage = roundTrip.Storage
                && loaded.Load1 = roundTrip.Load1
                && loaded.ProcessRssBytes = roundTrip.ProcessRssBytes
            )

            controller.HandleKey(Key.D2, false) |> ignore
            check "silicon view" (
                window.SiliconView.Visibility = Visibility.Visible
                && window.VitalsView.Visibility = Visibility.Collapsed
                && window.ProofView.Visibility = Visibility.Collapsed
            )
            check "heatmap history" (window.Heatmap.SampleCount > 0)
            controller.HandleKey(Key.D3, false) |> ignore
            check "proof view" (
                window.ProofView.Visibility = Visibility.Visible
                && window.VitalsView.Visibility = Visibility.Collapsed
                && window.SiliconView.Visibility = Visibility.Collapsed
            )
            controller.HandleKey(Key.D1, false) |> ignore
            check "vitals view" (
                window.VitalsView.Visibility = Visibility.Visible
                && window.ProofView.Visibility = Visibility.Collapsed
                && window.SiliconView.Visibility = Visibility.Collapsed
            )
            check "proof facts" (controller.Vm.ProofKeys.Contains("Native AOT") && controller.Vm.ProofValues.Contains("XSG"))

            // The appearance switch applies the tokens and persists to the redirected settings file
            // (Program points PULSE_SETTINGS at a temp file for `check`).
            check "settings are redirected" (Settings.path().EndsWith("pulse-check-settings.json", StringComparison.Ordinal))
            window.AppearanceSwitch.Select 2
            check "appearance switch dark" (Tokens.currentAppearance () = Appearance.Dark && Settings.load () = Settings.AppearanceMode.Dark)
            window.AppearanceSwitch.Select 1
            check "appearance switch light" (Tokens.currentAppearance () = Appearance.Light && Settings.load () = Settings.AppearanceMode.Light)
            window.AppearanceSwitch.Select 0
            check "appearance switch auto" (Settings.load () = Settings.AppearanceMode.Auto)
            Tokens.apply originalAppearance originalAccent

            window.ViewSwitch.Select 1
            check "silicon tab" (
                window.SiliconView.Visibility = Visibility.Visible
                && window.VitalsView.Visibility = Visibility.Collapsed
                && window.ProofView.Visibility = Visibility.Collapsed
            )
            window.ViewSwitch.Select 2
            check "proof tab" (
                window.ProofView.Visibility = Visibility.Visible
                && window.VitalsView.Visibility = Visibility.Collapsed
                && window.SiliconView.Visibility = Visibility.Collapsed
            )
            window.ViewSwitch.Select 0
            window.ViewSwitch.HandleKey Key.Right |> ignore
            check "segmented right arrow" (window.ViewSwitch.SelectedIndex = 1 && window.SiliconView.Visibility = Visibility.Visible)
            window.ViewSwitch.HandleKey Key.End |> ignore
            check "segmented end" (window.ViewSwitch.SelectedIndex = 2)
            window.ViewSwitch.HandleKey Key.Right |> ignore
            check "segmented right clamps" (window.ViewSwitch.SelectedIndex = 2)
            window.ViewSwitch.HandleKey Key.Home |> ignore
            check "segmented home" (window.ViewSwitch.SelectedIndex = 0)
            window.ViewSwitch.HandleKey Key.Left |> ignore
            check "segmented left clamps" (window.ViewSwitch.SelectedIndex = 0)
            check "segmented ignores other keys" (not (window.ViewSwitch.HandleKey Key.A))
            match PresentationSource.FromVisual window.ViewSwitch with
            | null -> check "segmented key routes to the control" false
            | source ->
                let args = KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Right)
                args.RoutedEvent <- Keyboard.KeyDownEvent
                window.ViewSwitch.RaiseEvent args
                check "segmented key routes to the control" (window.ViewSwitch.SelectedIndex = 1 && args.Handled)
                window.ViewSwitch.Select 0
                let other = KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.A)
                other.RoutedEvent <- Keyboard.KeyDownEvent
                window.ViewSwitch.RaiseEvent other
                check "segmented leaves other keys unhandled" (not other.Handled && window.ViewSwitch.SelectedIndex = 0)
            match UIElementAutomationPeer.CreatePeerForElement window.ViewSwitch with
            | null -> check "segmented automation peer" false
            | peer ->
                check "segmented automation peer role" (
                    peer.GetAutomationControlType() = AutomationControlType.Custom
                    && peer.GetClassName() = "SegmentedControl"
                    && peer.GetLocalizedControlType() = "segmented control"
                    && peer.IsKeyboardFocusable()
                )
                match peer.GetPattern PatternInterface.Value with
                | :? IValueProvider as value ->
                    check "segmented value reads the selection" (value.Value = "Vitals" && not value.IsReadOnly)
                    value.SetValue "Silicon"
                    check "segmented value sets by label" (window.ViewSwitch.SelectedIndex = 1)
                    let rejected = try value.SetValue "Nope"; false with :? ArgumentException -> true
                    check "segmented value rejects an unknown label" (rejected && window.ViewSwitch.SelectedIndex = 1)
                    window.ViewSwitch.Select 0
                | _ -> check "segmented value pattern" false
            check "segmented has an accessible name" (System.Windows.Automation.AutomationProperties.GetName window.ViewSwitch = "Vitals, Silicon, Proof")
            check "segmented is a tab stop" (window.ViewSwitch.Focusable && KeyboardNavigation.GetIsTabStop window.ViewSwitch)
            check "vitals tab" (
                window.VitalsView.Visibility = Visibility.Visible
                && window.ProofView.Visibility = Visibility.Collapsed
                && window.SiliconView.Visibility = Visibility.Collapsed
            )

            controller.Freeze()
            check "freeze state" (controller.Vm.PauseText = "FROZEN")
            check "freeze silicon" (window.Heatmap.SampleCount = 60 && controller.Vm.SiliconText.Contains("10 cores"))
            controller.TogglePause()

            let beforePause = controller.Vm.PauseText
            let samplesAtPause = controller.SampleCount
            let renderTicksAtPause = controller.RenderTicks
            let scrollAtPause = controller.Scroll
            controller.TogglePause()
            check "pause toggles" (controller.Vm.PauseText <> beforePause)
            check "pause freezes state" controller.Paused

            let pauseProbe =
                DispatcherTimer(Interval = TimeSpan.FromMilliseconds 250.0)

            pauseProbe.Tick.Add(fun _ ->
                pauseProbe.Stop()
                check "pause freezes samples" (controller.SampleCount = samplesAtPause)
                check "pause freezes scroll" (Math.Abs(controller.Scroll - scrollAtPause) < 1e-9)
                check "pause freezes frame history" (controller.RenderTicks = renderTicksAtPause)
                controller.TogglePause()
                check "pause resumes" (controller.Vm.PauseText = beforePause)
                finish ())

            pauseProbe.Start()

            Console.WriteLine(
                String.Format(
                    CultureInfo.InvariantCulture,
                    "vm cpu='{0}' memory='{1}' status='{2}' fps='{3}'",
                    controller.Vm.CpuText,
                    controller.Vm.MemoryText,
                    controller.Vm.StatusText,
                    controller.Vm.FpsText
                )
            )

            Console.WriteLine(
                String.Format(
                    CultureInfo.InvariantCulture,
                    "ui cpu='{0}' memory='{1}' status='{2}' fps='{3}' renders={4}",
                    window.CpuValue.Text,
                    window.MemoryValue.Text,
                    window.StatusValue.Text,
                    window.FpsValue.Text,
                    window.Trace.RenderCount
                )
            )

            Console.WriteLine(String.Format(CultureInfo.InvariantCulture, "binding path='{0}' parameters={1}", path, parameters))
            Console.WriteLine(
                String.Format(
                    CultureInfo.InvariantCulture,
                    "dynamic-code-supported={0} dynamic-code-compiled={1}",
                    RuntimeFeature.IsDynamicCodeSupported,
                    RuntimeFeature.IsDynamicCodeCompiled
                )
            )

    watchdog.Tick.Add(fun _ ->
        watchdog.Stop()
        Console.WriteLine("FAIL timeout waiting for the first frames")
        app.Shutdown 1
        Console.Out.Flush()
        Environment.Exit 1)

    let settle =
        DispatcherTimer(Interval = TimeSpan.FromSeconds 2.5)

    settle.Tick.Add(fun _ ->
        settle.Stop()
        verify null EventArgs.Empty)

    settle.Start()
    watchdog.Start()
