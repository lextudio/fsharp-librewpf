module Pulse.App.SelfCheck

open System
open System.Globalization
open System.Runtime.CompilerServices
open System.Windows
open System.Windows.Controls
open System.Windows.Data
open System.Windows.Media
open System.Windows.Threading
open Pulse.App.Views
open Pulse.Metrics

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
            check "runtime badge" (window.BadgeValue.Text = "JIT" || window.BadgeValue.Text = "AOT")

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

            finish ()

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
