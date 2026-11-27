module Pulse.App.Program

open System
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
    // The XSG-compiled theme must be in the generated-resource registry before
    // the first Window asks SystemResources for Aero2.
    Pulse.Theme.Registration.register()

    let app = Pulse.App.App()

#if PULSE_DEVFLOW
    startDevFlow app
#endif

    let window = Dashboard()
    let controller = DashboardController(window)

    match argv with
    | [| "check" |] -> SelfCheck.run app window controller
    | [| "capture"; path |] -> Capture.run app window path
    | _ -> ()

    let exitCode = app.Run(window)
    GC.KeepAlive controller
    exitCode
