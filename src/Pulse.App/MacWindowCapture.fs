namespace Pulse.App

open System
open System.Globalization
open System.Runtime.InteropServices

/// Saves this process's own on-screen window as PNG. A process may capture its
/// own windows without Screen Recording permission; another process may not.
/// Plain P/Invoke into CoreGraphics/CoreFoundation/ImageIO so it works under
/// NativeAOT. Ported from LibreWPF's samples/XsgNativeAot.
module MacWindowCapture =
    [<Literal>]
    let private CoreGraphics =
        "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics"

    [<Literal>]
    let private CoreFoundation =
        "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation"

    [<Literal>]
    let private ImageIO =
        "/System/Library/Frameworks/ImageIO.framework/ImageIO"

    [<Literal>]
    let private Utf8 = 0x08000100u

    [<Struct; StructLayout(LayoutKind.Sequential)>]
    type CGRect =
        val X: double
        val Y: double
        val Width: double
        val Height: double

        new(x, y, width, height) =
            { X = x
              Y = y
              Width = width
              Height = height }

    [<DllImport(CoreGraphics)>]
    extern nativeint CGWindowListCopyWindowInfo(uint option, uint relativeToWindow)

    [<DllImport(CoreGraphics)>]
    extern nativeint CGWindowListCreateImage(CGRect bounds, uint listOption, uint windowId, uint imageOption)

    [<DllImport(CoreGraphics)>]
    extern unativeint CGImageGetWidth(nativeint image)

    [<DllImport(CoreGraphics)>]
    extern unativeint CGImageGetHeight(nativeint image)

    [<DllImport(CoreFoundation)>]
    extern nativeint CFArrayGetCount(nativeint array)

    [<DllImport(CoreFoundation)>]
    extern nativeint CFArrayGetValueAtIndex(nativeint array, nativeint index)

    [<DllImport(CoreFoundation)>]
    extern nativeint CFDictionaryGetValue(nativeint dictionary, nativeint key)

    [<DllImport(CoreFoundation)>]
    extern nativeint CFStringCreateWithCString(nativeint allocator, string text, uint encoding)

    [<DllImport(CoreFoundation)>]
    extern byte CFNumberGetValue(nativeint number, int numberType, int64& value)

    [<DllImport(CoreFoundation)>]
    extern byte CFStringGetCString(nativeint text, byte[] buffer, nativeint size, uint encoding)

    [<DllImport(CoreFoundation)>]
    extern nativeint CFURLCreateWithFileSystemPath(nativeint allocator, nativeint path, nativeint style, byte isDirectory)

    [<DllImport(CoreFoundation)>]
    extern void CFRelease(nativeint value)

    [<DllImport(CoreGraphics)>]
    extern nativeint CGColorSpaceCreateWithName(nativeint name)

    [<DllImport(CoreGraphics)>]
    extern void CGColorSpaceRelease(nativeint space)

    [<DllImport(CoreGraphics)>]
    extern nativeint CGBitmapContextCreate(
        nativeint data,
        unativeint width,
        unativeint height,
        unativeint bitsPerComponent,
        unativeint bytesPerRow,
        nativeint space,
        uint bitmapInfo
    )

    [<DllImport(CoreGraphics)>]
    extern void CGContextDrawImage(nativeint context, CGRect rect, nativeint image)

    [<DllImport(CoreGraphics)>]
    extern nativeint CGBitmapContextCreateImage(nativeint context)

    [<DllImport(CoreGraphics)>]
    extern void CGContextRelease(nativeint context)

    [<DllImport(CoreGraphics)>]
    extern void CGImageRelease(nativeint image)

    [<DllImport(ImageIO)>]
    extern nativeint CGImageDestinationCreateWithURL(nativeint url, nativeint imageType, unativeint count, nativeint options)

    [<DllImport(ImageIO)>]
    extern void CGImageDestinationAddImage(nativeint destination, nativeint image, nativeint properties)

    [<DllImport(ImageIO)>]
    extern byte CGImageDestinationFinalize(nativeint destination)

    let private withCFString (text: string) (action: nativeint -> 'a) =
        let value = CFStringCreateWithCString(0n, text, Utf8)

        try
            if value = 0n then None else Some(action value)
        finally
            if value <> 0n then CFRelease value

    let private number (dictionary: nativeint) (key: string) =
        if dictionary = 0n then
            None
        else
            withCFString key (fun cfKey ->
            let value = CFDictionaryGetValue(dictionary, cfKey)

            if value = 0n then
                None
            else
                let mutable result = 0L

                if CFNumberGetValue(value, 4, &result) <> 0uy then Some result else None)
            |> Option.bind id

    let private text (dictionary: nativeint) (key: string) =
        if dictionary = 0n then
            None
        else
            withCFString key (fun cfKey ->
            let value = CFDictionaryGetValue(dictionary, cfKey)

            if value = 0n then
                None
            else
                let buffer = Array.zeroCreate<byte> 512

                if CFStringGetCString(value, buffer, nativeint buffer.Length, Utf8) <> 0uy then
                    let length = Array.IndexOf(buffer, 0uy)
                    Some(Text.Encoding.UTF8.GetString(buffer, 0, length))
                else
                    None)
            |> Option.bind id

    /// The window number of this process's window titled `title`. The process
    /// owns several helper surfaces, so "the first window" is not enough.
    let private ownWindow (title: string) =
        let windows = CGWindowListCopyWindowInfo(0u, 0u)

        if windows = 0n then
            None
        else
            try
                let count = CFArrayGetCount windows
                let mutable found = None
                let mutable index = 0

                while found.IsNone && index < int count do
                    let info = CFArrayGetValueAtIndex(windows, nativeint index)

                    if info <> 0n then
                        let isOwn =
                            number info "kCGWindowOwnerPID" = Some(int64 Environment.ProcessId)

                        let isVisible = number info "kCGWindowIsOnscreen" = Some 1L
                        let isNormal = number info "kCGWindowLayer" = Some 0L
                        let name = text info "kCGWindowName"

                        if isOwn && isVisible && isNormal && name = Some title then
                            found <- number info "kCGWindowNumber" |> Option.map uint32

                    index <- index + 1

                found
            finally
                CFRelease windows

    /// Redraws the window image into an sRGB bitmap so a capture does not depend
    /// on the display's colour profile. Without this, captures of the same frozen
    /// scene can differ by a few levels from one run to the next.
    let private toSrgb (image: nativeint) =
        let width = CGImageGetWidth image
        let height = CGImageGetHeight image

        if width = 0un || height = 0un then
            None
        else
            let name = CFStringCreateWithCString(0n, "sRGB", Utf8)
            let space = if name = 0n then 0n else CGColorSpaceCreateWithName name

            let context =
                if space = 0n then
                    0n
                else
                    CGBitmapContextCreate(0n, width, height, 8un, width * 4un, space, 1u)

            try
                if context = 0n then
                    None
                else
                    CGContextDrawImage(
                        context,
                        CGRect(0.0, 0.0, float (uint64 width), float (uint64 height)),
                        image
                    )

                    let normalized = CGBitmapContextCreateImage context

                    if normalized = 0n then None else Some normalized
            finally
                if context <> 0n then CGContextRelease context
                if space <> 0n then CGColorSpaceRelease space
                if name <> 0n then CFRelease name

    /// Saves the window as PNG, returning its pixel size or the reason it could
    /// not be captured.
    let save (path: string) (title: string) =
        if not (OperatingSystem.IsMacOS()) then
            Error "not macOS"
        else
            match ownWindow title with
            | None -> Error(String.Format(CultureInfo.InvariantCulture, "no on-screen window titled '{0}'", title))
            | Some window ->
                let image =
                    CGWindowListCreateImage(
                        CGRect(Double.PositiveInfinity, Double.PositiveInfinity, 0.0, 0.0),
                        1u <<< 3,
                        window,
                        1u <<< 0
                    )

                if image = 0n then
                    Error "CGWindowListCreateImage returned no image"
                else
                    let width = CGImageGetWidth image
                    let height = CGImageGetHeight image
                    let normalized = toSrgb image
                    let output = match normalized with Some value -> value | None -> image
                    let imageType = CFStringCreateWithCString(0n, "public.png", Utf8)
                    let cfPath = CFStringCreateWithCString(0n, path, Utf8)

                    let url =
                        if cfPath = 0n then 0n
                        else CFURLCreateWithFileSystemPath(0n, cfPath, 0n, 0uy)

                    let destination =
                        if url = 0n || imageType = 0n then 0n
                        else CGImageDestinationCreateWithURL(url, imageType, 1un, 0n)

                    try
                        if imageType = 0n then
                            Error "could not create the PNG type"
                        elif cfPath = 0n then
                            Error "could not create the output path"
                        elif url = 0n then
                            Error "could not create the output URL"
                        elif destination = 0n then
                            Error "could not create the PNG destination"
                        else
                            CGImageDestinationAddImage(destination, output, 0n)
                            let saved = CGImageDestinationFinalize destination <> 0uy

                            if saved then
                                Ok(
                                    String.Format(
                                        CultureInfo.InvariantCulture,
                                        "{0}x{1}",
                                        width,
                                        height
                                    )
                                )
                            else
                                Error "could not write the PNG"
                    finally
                        if destination <> 0n then CFRelease destination
                        if url <> 0n then CFRelease url
                        if cfPath <> 0n then CFRelease cfPath
                        if imageType <> 0n then CFRelease imageType
                        match normalized with
                        | Some value -> CGImageRelease value
                        | None -> ()
                        CGImageRelease image
