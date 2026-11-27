# Repository notes

Pulse is a showcase and acceptance application for the F# path of LibreWPF
(XSG + NativeAOT + ProGPU) on macOS.

## Ground rules

- Consume the published LibreWPF closure; do not add LibreWPF as a submodule.
- Pin one aligned `LibreWPF.Sdk` version in `global.json` and
  `eng/Versions.props`; keep them equal.
- The default local feed is `../OpenDevelop/artifacts/openavalon-feed`.
  `NuGet.github.config` is for CI and public contributors.
- Never hand-copy assemblies into the package cache or the app output to make a
  build pass. If a local fix is needed, build the tool/package explicitly and
  record it in `local.props` (git-ignored).
- Use `/usr/local/share/dotnet`, not a Homebrew .NET.
- All product logic is F#. XAML is the shell; do not add C# code-behind.
- XAML must not reference types defined in the same F# project. Put them in
  `Pulse.UI` or `Pulse.Metrics`.
- No XAML event attributes; attach handlers in F#.
- No reflection-based JSON, `Activator`, or `TypeDescriptor` in product hot
  paths. `check` must prove compiled bindings.
- Keep the hot path allocation-light: frozen brushes/pens, reused geometry,
  indexed ring buffers.

## Commits and pushes

Follow the machine-wide review policy (`commit-review-flow`). Do not push,
create a GitHub repository, or publish a release without the user's explicit
instruction for that external action.
