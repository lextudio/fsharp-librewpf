module Pulse.App.Settings

open System
open System.IO
open System.Text.Json

type AppearanceMode =
    | Auto = 0
    | Light = 1
    | Dark = 2

let appearanceIndex (mode: AppearanceMode) = int mode

let appearanceOfIndex (index: int) =
    match index with
    | 1 -> AppearanceMode.Light
    | 2 -> AppearanceMode.Dark
    | _ -> AppearanceMode.Auto

/// ~/Library/Application Support/Pulse/settings.json, or PULSE_SETTINGS when set.
let path () =
    match Environment.GetEnvironmentVariable "PULSE_SETTINGS" with
    | null
    | "" ->
        let home = Environment.GetEnvironmentVariable "HOME"
        Path.Combine((if String.IsNullOrEmpty home then Path.GetTempPath() else home), "Library", "Application Support", "Pulse", "settings.json")
    | value -> value

let load () =
    try
        let file = path ()

        if File.Exists file then
            use document = JsonDocument.Parse(File.ReadAllText file)
            let root = document.RootElement

            if root.GetProperty("version").GetInt32() = 1 then
                match root.GetProperty("appearance").GetString() with
                | "light" -> AppearanceMode.Light
                | "dark" -> AppearanceMode.Dark
                | _ -> AppearanceMode.Auto
            else
                AppearanceMode.Auto
        else
            AppearanceMode.Auto
    with _ ->
        AppearanceMode.Auto

let save (mode: AppearanceMode) =
    try
        let file = path ()
        Directory.CreateDirectory(Path.GetDirectoryName file) |> ignore
        use stream = File.Create file
        use writer = new Utf8JsonWriter(stream)
        writer.WriteStartObject()
        writer.WriteNumber("version", 1)

        writer.WriteString(
            "appearance",
            (match mode with
             | AppearanceMode.Light -> "light"
             | AppearanceMode.Dark -> "dark"
             | _ -> "auto")
        )

        writer.WriteEndObject()
        writer.Flush()
    with _ ->
        ()
