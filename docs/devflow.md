# DevFlow

Pulse can host LibreWPF's DevFlow agent: a local HTTP service that exposes the
live WPF visual tree, screenshots, and automation hooks. It is opt-in so the
normal build has no DevFlow dependency.

## Package source

The agent comes from lextudio GitHub Packages:

- `LeXtudio.DevFlow.Agent.LibreWpf` `0.3.2-preview.13`
- `LeXtudio.DevFlow.Agent.Core` (transitive)
- its LibreWPF/ProGPU dependencies, resolved to the closure pinned by
  `LibreWPF.Sdk`

`NuGet.github.config` contains the `lextudio_github` source and maps
`LeXtudio.DevFlow.*` to it. The token needs `read:packages`:

```bash
gh auth refresh -h github.com -s read:packages
export GITHUB_TOKEN=$(gh auth token)
```

## JIT build

```bash
./tools/restore-devflow.sh
dotnet build src/Pulse.App -c Release -p:UseDevFlow=true --no-restore

PULSE_DEVFLOW=5123 \
  src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/Pulse.App
```

`UseDevFlow=true` defines `PULSE_DEVFLOW`; `Program.fs` starts the agent before
`Application.Run` when the environment variable names a port.

## AOT publish

```bash
export SDKROOT=$(xcrun --sdk macosx --show-sdk-path)
dotnet publish src/Pulse.App -c Release -r osx-arm64 \
  -p:PublishAot=true -p:UseDevFlow=true --no-restore

PULSE_DEVFLOW=5123 \
  src/Pulse.App/bin/Release/net10.0-windows/osx-arm64/publish/Pulse.App
```

The AOT path is the interesting one: the agent runs inside the native image, so
it must not depend on reflection-based serialization. Verified on 2026-11-27
with the 48 MB AOT binary: `0.3.2-preview.13` served both
`/api/v1/ui/tree` (HTTP 200) and `/api/v1/ui/screenshot` (HTTP 200, real PNG);
see `docs/screenshots/vitals-aot-devflow.png`. Its `/api/v1/agent/status` payload
is an anonymous type missing from its source-generated JSON context, a known
DevFlow-side gap. Prefer the tree/screenshot endpoints for automation.

## Endpoints

```bash
curl http://127.0.0.1:5123/api/v1/ui/tree
curl -o pulse-devflow.png http://127.0.0.1:5123/api/v1/ui/screenshot
```

The screenshot endpoint is useful here because `screencapture` and another
process may need Screen Recording permission, while the app's own agent can
capture the window it owns. It also works when the window is on an inactive
Space, which makes it the reliable way to inspect the dashboard in automated
sessions.

## What it is not

DevFlow is a development/diagnostic surface, not a product feature. The normal
build and release do not reference it. Do not commit the token, and do not make
DevFlow a required dependency of `check` or `capture`.
