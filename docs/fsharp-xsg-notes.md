# F# on the LibreWPF XSG path

Notes from building Pulse against LibreWPF's F# XAML support. The point is to
record what is a real constraint, what is a current gap, and what Pulse does
about it. Update this file as M0 discovers more.

## How the F# path works

XSG is a Roslyn source generator: it can run inside a C# or VB compilation but
not inside F#. `LibreWPF.Xaml.FSharp.Tool` therefore:

1. reads the project's `@(ReferencePath)` list;
2. builds a temporary C# compilation with no source of its own;
3. runs `XamlSourceGenerator` over the project's XAML files;
4. prints the generated C# object graph as F#;
5. writes `.g.fs` files and `compile.txt` (support, loose dictionaries,
   classes) into `obj/xsg/`;
6. the SDK inserts those files before the project's own `Compile` items,
   because F# is order-sensitive.

Each `x:Class` becomes an F# type that inherits the root element, declares the
`x:Name` fields, and builds the tree in its constructor.

## Consequence 1: XAML cannot see the project's own types

The temporary C# compilation contains only referenced assemblies. The F#
project's own source has not been compiled yet.

**Therefore** a type used from XAML must live in a referenced assembly:

- view models named by `x:DataType`;
- custom controls instantiated in XAML;
- converters, markup extensions, templates' `DataType`.

Pulse uses:

- `Pulse.Metrics` — no WPF;
- `Pulse.UI` — view models and custom controls, referenced by XAML;
- `Pulse.App` — XAML and entry point only;
- `Pulse.Theme` — XAML-only, no application types.

An App-project XAML file cannot instantiate another App-project type. Keep
views in one XAML file and toggle `Visibility`, or create them in F# and add
them to a `Grid`.

This is not a bug in XSG; it is the price of running the generator before the
F# compiler. A future "contract assembly" or a two-pass build could remove it,
but Pulse should not wait for that.

## Consequence 2: event handlers are reflection

The F# printer turns

```xml
<Button Click="OnOk"/>
```

into a run-time lookup:

```fsharp
this.__wireEvent(b, "Click", "OnOk")
```

which calls `Type.GetEvent`, `Type.GetMethod`, and `Delegate.CreateDelegate`.
It only works when `OnOk` exists on the runtime type (a subclass), and under
NativeAOT the method may be trimmed.

**Therefore Pulse writes no XAML event attributes.** The controller attaches
F# handlers:

```fsharp
window.Loaded.Add(fun _ -> ...)
button.MouseLeftButtonUp.Add(fun _ -> ...)
CompositionTarget.Rendering.Add(onRender)
```

This is also clearer in F# code and removes a reflection path from the AOT
image.

## Consequence 3: registration happens when a generated class is constructed

C# generated classes register themselves from a module initializer. F# has no
module initializer, so the printer:

- turns `RegisterComponent` / `RegisterDictionary` into an
  `[<XsgComponent>]` attribute on the generated class;
- calls `XsgSupport.registerComponents(assembly)` in that class's constructor.

The generated `Application` class is not a registered component. So creating
`App()` does **not** register the assembly.

**Therefore:**

- do not use `StartupUri` as the only way to create the first window;
- create a generated object before a resource path is looked up;
- for a theme or a dictionary needed during `App.xaml` loading, register it
  explicitly or avoid `Source=` in `App.xaml`.

Pulse's entry point creates `App`, then `Dashboard`, and the Dashboard
constructor registers the app assembly. App.xaml uses inline resources, not
`Source=`, so there is no lookup before registration.

`registerComponents` uses `Assembly.GetTypes()`, `GetCustomAttributes`, and
`Activator.CreateInstance`. It is the main AOT risk in the F# path. M0's
`check` exercises it; if ILC trims the attribute metadata or a constructor,
the fix is to generate a direct registration function rather than reflection.

## Consequence 4: the tool does not forward all XSG properties

`LibreWPF.Xaml.FSharp.Tool`'s `Options` provider currently supplies:

- `build_property.LibreWpfXsgOutputLanguage = FSharp`
- `build_property.UseLibreWpfXamlSourceGenerator = true`
- `build_property.MSBuildProjectDirectory`

It does not forward:

- `LibreWpfXsgResourceAssemblyName`
- `LibreWpfXsgAotStrict`
- `LibreWpfXsgExcludeTargetTypes`
- `LibreWpfCompiledBindings` (defaults on, so bindings compile)
- `LibreWpfLazyDictionaries` (defaults on)
- `LibreWpfSimplerXaml` / `LibreWpfCSharpExpressions` (defaults; F# forces C#
  expressions off)

Effects:

- an F# theme cannot register itself under `PresentationFramework.Aero2` via
  the property;
- AOT strict mode (uncompiled binding / unsupported construct as an error) is
  not active in F# projects;
- a theme cannot use `LibreWpfXsgExcludeTargetTypes`.

M0 avoids the theme (explicit `Window` style) and relies on `check` for the
binding assertions.

Fixed in LibreWPF commit `52ba6e5cc` on 2026-11-27:

1. `LibreWPF.Xaml.FSharp.Tool` gained `--properties <file>`; each
   `name=value` line becomes `build_property.name` for the generator.
2. `ProGPU.Wpf.Sdk.XamlSourceGeneratorFSharp.targets` writes the feature and
   theme properties to `obj/<configuration>/xsg-fsharp.properties` and passes
   it to the tool. The file is part of the incremental inputs, so changing a
   property regenerates; `WriteOnlyWhenDifferent` avoids needless rewrites.
3. `FSharpTranslationTests` verifies the printer's byte casts and that
   `LibreWpfXsgResourceAssemblyName` reaches a loose dictionary's
   `XsgComponent` attribute.

The published `0.1.0-preview.69.70.1` package predates this. Pulse's local
iteration packs the current SDK at the same version into
`artifacts/local-feed` with `tools/pack-local-sdk.sh`, so
`LibreWpfXsgAotStrict` and an F#-registered Aero2 theme are active now. The
public `NuGet.github.config` path still needs the next LibreWPF publish.

As a temporary workaround, a theme dictionary with `x:Class` can call the
public `XamlSourceGeneratedResources.RegisterDictionary(assemblyName, path,
factory)` directly and sidestep `registerComponents` entirely. That is useful
for a spike but not the shipping design.

## Consequence 5: no reflection JSON

`System.Text.Json`'s source generator is a C#/VB Roslyn generator. F# has no
source generator, so reflection-based `JsonSerializer` is not AOT-safe.

Pulse uses:

- `Utf8JsonWriter` for output (manual field order, no reflection);
- `JsonDocument` for input;
- plain F# records/DUs mapped by hand.

The same rule applies to any config or replay format added later.

## Consequence 6: F# compile order

The SDK inserts generated files before all user `Compile` items. In
`Pulse.App`:

1. SDK bootstrap (`ProGPU.Wpf.Sdk.PortableBootstrap.fs`);
2. `0-XsgSupport.g.fs`;
3. generated dictionary classes;
4. generated `x:Class` classes;
5. `DashboardController.fs`;
6. `Program.fs` (entry point, last).

`Program.fs` can reference generated classes and their `internal` named
fields. Do not put the entry point earlier.

## Consequence 7: `x:Code` and C# expressions

`x:Code` is C# and has no F# form; the tool fails the build rather than
emitting partial output. `{cs: ...}` expressions are off for F#. Do not use
either.

## What to test in `check`

- Window template applied (proves the theme/explicit style path).
- A named element exists (proves the generated fields).
- A `TextBlock` binding's `PropertyPath` contains early-bound parameters
  (proves compiled bindings, not reflection).
- A custom `FrameworkElement.OnRender` ran (proves drawing).
- A sensor read returns a snapshot (proves P/Invoke under AOT).
- `RuntimeFeature.IsDynamicCodeSupported` is false in the AOT build.

## NativeAOT findings (M0)

### `sprintf` / `printfn` are not AOT-safe

The first AOT run failed before the first window frame:

```text
System.NotSupportedException:
'Microsoft.FSharp.Core.PrintfImpl+Specializations`3[...].CaptureFinal1[System.Double](...)' is missing native code.
MethodInfo.MakeGenericMethod() is not compatible with AOT compilation.
  at Pulse.Metrics.Format.percent(Double value)
```

F# `sprintf`, `printfn`, and the `PrintfImpl` machinery use
`MethodInfo.MakeGenericMethod` at run time. Replace them in product code with
`String.Format(CultureInfo.InvariantCulture, "{0:F1} ...", value)` (or plain
`Console.WriteLine` with an already formatted string). `String.Format` has
fixed overloads and is AOT-safe.

This is not a tool bug; it is an F# language/runtime constraint that a
NativeAOT application has to respect. Add it to the review checklist.

### `Color.FromArgb` in generated F# takes ints

`<SolidColorBrush Color="#05070D"/>` is generated as:

```fsharp
Color.FromArgb(255, 5, 7, 13)
```

but `Color.FromArgb` takes four `byte` arguments; the F# compiler rejects the
generated code. M0 works around it by keeping colour values in
`Pulse.UI.Palette` and using `{x:Static ui:Palette.Background}`. A printer fix
should detect the `Color.FromArgb` call and cast the arguments to `byte`.

### `PublishAot` must be a publish-time switch

With `<PublishAot>true</PublishAot>` in the project, even `dotnet build`
produced a runtimeconfig with
`System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported=false`.
The JIT build then lied about being AOT. Keep the project JIT-capable and pass
`-p:PublishAot=true` only to `dotnet publish`.

### The AOT component registration path works

`Dashboard` construction calls `XsgSupport.registerComponents`, which uses
`Assembly.GetTypes`, custom attributes, and `Activator.CreateInstance`. The AOT
`check` passed, so the attribute metadata and constructors were retained in
this app. This is not a proof for every app; keep the check and revisit if a
generated class is trimmed.

### `ContentRendered` is not a portable contract

The window is shown by `Application.Run(window)` and gets a 1280x760 native
frame, but `Window.ContentRendered` did not fire in the portable run loop.
`SelfCheck` uses a dispatcher timer and inspects the live tree instead. Do not
build application logic on `ContentRendered` until the portable host raises it.

### The window captures itself

`MacWindowCapture` is a small F# port of the CoreGraphics/ImageIO capture from
`XsgNativeAot`; it works in JIT and AOT and needs no Screen Recording
permission. It found the window by PID + title + layer, as the sample does.

## Open M0 issue: live presentation on an inactive Space

`check` sees the view model and the `TextBlock.Text` properties update after
the first sample (for example `ui cpu='22%' memory='12.5 GB / 16.0 GB'`), so
INPC, compiled bindings, and the layout properties are working. In the
automated capture runs, the process stays alive and owns a window, but
`Pulse capture` and `screencapture` show the first rendered frame (CPU 0%,
chart flat at the first sample) several seconds later. The window is also not
visible in the screen captures even when System Events reports it frontmost,
which suggests the process window is on another Space in this headless
tooling setup. A continuous opacity animation did not change the captured
frame.

Do not call this a renderer bug yet. Verify on a normal, unlocked desktop with
the window on the active Space before changing LibreWPF/ProGPU. If it still
freezes there, isolate:

1. Is the window presented (native window number, process not a zombie) at
   5/10 seconds on the active Space?
2. Does a stock WPF `TextBlock` bound to a timer property update on screen in a
   minimal portable app?
3. Does a `DrawingVisual` without our `PulseLine` update?
4. Is the ProGPU managed compositor re-presenting after the initial frame, or
   only presenting on resize/focus?

Do not paper over this with a screenshot timer. A monitor whose values never
visually update is not a monitor.

## Packaging note

`LibreWPF.Sdk 0.1.0-preview.69.70.1` ships
`targets/ProGPU.Wpf.Sdk.XamlSourceGeneratorFSharp.targets` but **not**
`tools/xsg-fsharp/LibreWPF.Xaml.FSharp.Tool.dll`. The packaging project
declares the tool, so this is a build/packaging gap, not a design decision.

Until the next publish, build the tool from the LibreWPF checkout and point
`LibreWpfXsgFSharpTool` at it:

```bash
./tools/build-local-fsharp-tool.sh
```

The script writes a git-ignored `local.props`; `Directory.Build.props` imports
it when present.

The `LibreWPF.Xaml.FSharp.Tool` and
`ProGPU.Wpf.Sdk.XamlSourceGeneratorFSharp.targets` changes above are in the
same checkout. A local `LibreWPF.Sdk 0.1.0-preview.69.70.2` pack was built to
inspect the package contents (it contains the tool and the updated target),
but it is not a published artifact and is not referenced by this repository;
the closure packages it expects are still at 69.70.1. The next real publish
should carry both the tool and the target, then the local override can be
removed.
