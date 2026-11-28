namespace Pulse.Theme

open System
open System.Runtime.InteropServices

/// Reads the user's macOS accent colour and appearance with CoreFoundation preferences
/// (P/Invoke only, so it works under NativeAOT). The global domain is read fresh on every call, so
/// a change made in System Settings is seen the next time this is called.
module SystemSettings =
    [<Literal>]
    let private CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation"

    [<Literal>]
    let private Utf8 = 0x08000100u

    [<DllImport(CF)>]
    extern nativeint private CFStringCreateWithCString(nativeint allocator, string text, uint encoding)

    [<DllImport(CF)>]
    extern nativeint private CFPreferencesCopyValue(nativeint key, nativeint application, nativeint user, nativeint host)

    [<DllImport(CF)>]
    extern byte private CFPreferencesSynchronize(nativeint application, nativeint user, nativeint host)

    [<DllImport(CF)>]
    extern nativeint private CFGetTypeID(nativeint value)

    [<DllImport(CF)>]
    extern nativeint private CFNumberGetTypeID()

    [<DllImport(CF)>]
    extern nativeint private CFStringGetTypeID()

    [<DllImport(CF)>]
    extern byte private CFNumberGetValue(nativeint number, int numberType, int& value)

    [<DllImport(CF)>]
    extern byte private CFStringGetCString(nativeint text, byte[] buffer, nativeint size, uint encoding)

    [<DllImport(CF)>]
    extern void private CFRelease(nativeint value)

    type Reading =
        | Missing
        | Number of int
        | Text of string

    let private cf (text: string) = CFStringCreateWithCString(0n, text, Utf8)

    /// Reads one key of the global preferences domain (exposed so `check` can prove the read works).
    let read (key: string) =
        if not (OperatingSystem.IsMacOS()) then
            Missing
        else
            let application = cf "kCFPreferencesAnyApplication"
            let user = cf "kCFPreferencesCurrentUser"
            let host = cf "kCFPreferencesAnyHost"
            let name = cf key

            try
                CFPreferencesSynchronize(application, user, host) |> ignore
                let value = CFPreferencesCopyValue(name, application, user, host)

                if value = 0n then
                    Missing
                else
                    try
                        let kind = CFGetTypeID value

                        if kind = CFNumberGetTypeID() then
                            let mutable number = 0
                            CFNumberGetValue(value, 9, &number) |> ignore
                            Number number
                        elif kind = CFStringGetTypeID() then
                            let buffer = Array.zeroCreate<byte> 256
                            CFStringGetCString(value, buffer, nativeint buffer.Length, Utf8) |> ignore
                            let length = Array.IndexOf(buffer, 0uy)
                            Text(Text.Encoding.UTF8.GetString(buffer, 0, (if length < 0 then buffer.Length else length)))
                        else
                            Missing
                    finally
                        CFRelease value
            finally
                CFRelease name
                CFRelease host
                CFRelease user
                CFRelease application

    /// AppleAccentColor, or blue (4, "multicolor") when the user has not chosen one.
    let accentIndex () =
        match read "AppleAccentColor" with
        | Number value -> value
        | _ -> 4

    /// Light unless AppleInterfaceStyle is "Dark" (the key is absent in Light).
    let appearance () =
        match read "AppleInterfaceStyle" with
        | Text value when String.Equals(value, "Dark", StringComparison.OrdinalIgnoreCase) -> Appearance.Dark
        | _ -> Appearance.Light
