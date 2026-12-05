module Pulse.App.Program

open System
open Pulse.Metrics
open Pulse.App.Views

#if PULSE_DEVFLOW
let private startDevFlow (app: System.Windows.Application) =
    match Environment.GetEnvironmentVariable "PULSE_DEVFLOW" with
    | null
    | "" -> ()
    | value ->
        match Int32.TryParse value with
        | true, port ->
            let options = Microsoft.Maui.DevFlow.Agent.Core.AgentOptions()
            options.Port <- port
            LeXtudio.DevFlow.Agent.Wpf.WpfAgentServiceExtensions.AddWpfDevFlowAgent(app, options)
            |> ignore

            Console.WriteLine("devflow=" + string port)
        | _ ->
            Console.WriteLine("PULSE_DEVFLOW must be a TCP port number")
#endif

[<EntryPoint; STAThread>]
let main argv =
    StartupClock.start ()

    // The XSG-compiled theme must be in the generated-resource registry before
    // the first Window asks SystemResources for Aero2.
    Pulse.Theme.Registration.register()

    let mode = if argv.Length > 0 then argv[0] else ""

    // The self-check must never read or write the user's settings file; the redirect has to be in
    // place before the controller loads its settings.
    if mode = "check" then
        Environment.SetEnvironmentVariable("PULSE_SETTINGS", IO.Path.Combine(IO.Path.GetTempPath(), "pulse-check-settings.json"))

    let argValue name =
        let index = Array.IndexOf(argv, name)

        if index >= 0 && index + 1 < argv.Length then Some argv[index + 1]
        else None

    let parseSeconds fallback =
        match argValue "--seconds" with
        | Some value ->
            match Int32.TryParse value with
            | true, seconds -> seconds
            | _ -> fallback
        | None -> fallback

    let replaySnapshots =
        if mode = "replay" && argv.Length > 1 then
            try
                Some(SnapshotCodec.load argv[1])
            with ex ->
                Console.Error.WriteLine("replay: " + ex.Message)
                None
        else
            None

    if mode = "replay" && replaySnapshots.IsNone then
        Environment.Exit 1

    let recording =
        if mode = "record" then
            Some(RecordingSource(MetricsReader() :> IMetricsSource))
        else
            None

    let replay =
        replaySnapshots
        |> Option.map (fun snapshots -> ReplaySource(Array.ofList snapshots))

    let source: IMetricsSource =
        match recording, replay with
        | Some recorder, _ -> recorder :> IMetricsSource
        | _, Some player -> player :> IMetricsSource
        | _ -> MetricsReader() :> IMetricsSource

    let app = Pulse.App.App()
    Pulse.Theme.Tokens.attach app.Resources

#if PULSE_DEVFLOW
    startDevFlow app
#endif

    let window = Dashboard()
    MacShell.apply window
    let controller = DashboardController(window, source)

    match argv with
    | [| "check" |] -> SelfCheck.run app window controller
    | args when args.Length >= 2 && args[0] = "capture" ->
        let freeze = Array.contains "--freeze" args
        let view = argValue "--view" |> Option.defaultValue "vitals"
        window.ViewSwitch.ShowFocusRing <- Array.contains "--focus" args
        Capture.run app window controller args[1] freeze view
    | args when args.Length > 0 && args[0] = "bench" ->
        Bench.run app controller (parseSeconds 10) (Array.contains "--json" args)
    | args when args.Length > 0 && args[0] = "record" ->
        match recording with
        | Some recorder ->
            let path = argValue "--out" |> Option.defaultValue "artifacts/recording.json"
            Record.run app controller recorder path (parseSeconds 10)
        | None -> ()
    | args when args.Length >= 2 && args[0] = "replay" ->
        match replay with
        | Some player -> Replay.run app (parseSeconds player.Count)
        | None -> ()
    | _ -> ()

    let exitCode = app.Run(window)
    GC.KeepAlive controller
    exitCode
