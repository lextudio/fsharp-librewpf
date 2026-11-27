#!/usr/bin/env bash
# Local iteration: build LibreWPF's F# tool and pack LibreWPF.Sdk with the
# current targets, using the same version as global.json. The repo-local
# packages cache is cleared for that one package so NuGet extracts the local
# pack from artifacts/local-feed, not a previously cached copy.
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
wpf="${WPF_ROOT:-${repo}/../openavalon/LibreWPF}"
dotnet="${DOTNET:-/usr/local/share/dotnet/dotnet}"
version="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["msbuild-sdks"]["LibreWPF.Sdk"])' "${repo}/global.json")"

if [[ ! -d "${wpf}/packaging/ProGPU.Wpf.Sdk" ]]; then
  echo "LibreWPF checkout not found at ${wpf}" >&2
  exit 1
fi

mkdir -p "${repo}/artifacts/local-feed"

(cd "${wpf}" && "${dotnet}" build \
  src/LibreWPF.Xaml.FSharp.Tool/LibreWPF.Xaml.FSharp.Tool.csproj \
  -c Release -v:minimal)

# The pack includes PresentationBuildTasks; build it when a clean checkout
# has not produced it yet.
if [[ ! -f "${wpf}/artifacts/bin/PresentationBuildTasks/Release/net10.0/PresentationBuildTasks.dll" ]]; then
  (cd "${wpf}" && "${dotnet}" build \
    src/Microsoft.DotNet.Wpf/src/PresentationBuildTasks/PresentationBuildTasks.csproj \
    -c Release -v:minimal)
fi

(cd "${wpf}" && "${dotnet}" pack \
  packaging/ProGPU.Wpf.Sdk/ProGPU.Wpf.Sdk.ArchNeutral.csproj \
  -c Release \
  -p:Version="${version}" \
  -p:PackageVersion="${version}" \
  -p:ProGpuPackageVersion="${version}" \
  -p:ProGpuRuntimePackageVersion="${version}" \
  -o "${repo}/artifacts/local-feed" \
  -v:minimal)

# Only the repository-local cache: the shared cache and the source feeds are
# untouched. This makes the same version come from the local pack.
rm -rf "${repo}/packages/librewpf.sdk/${version}"

# The MSBuild SDK resolver finds an already-extracted SDK package in the
# global packages folder; install the local pack there through a normal
# PackageReference restore rather than copying files by hand.
restore_dir="${repo}/artifacts/sdk-restore"
rm -rf "${restore_dir}"
mkdir -p "${restore_dir}"
cat > "${restore_dir}/SdkRestore.csproj" <<PROJECT
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="LibreWPF.Sdk" Version="${version}" /></ItemGroup>
</Project>
PROJECT
cat > "${restore_dir}/NuGet.config" <<CONFIG
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config><add key="globalPackagesFolder" value="${repo}/packages" /></config>
  <packageSources><clear /><add key="local-sdk" value="${repo}/artifacts/local-feed" /></packageSources>
</configuration>
CONFIG

"${dotnet}" restore "${restore_dir}/SdkRestore.csproj" --configfile "${restore_dir}/NuGet.config" -v:minimal

(cd "${repo}" && "${dotnet}" restore src/Pulse.App/Pulse.App.fsproj --force -v:minimal)
echo "local LibreWPF.Sdk ${version} packed into artifacts/local-feed"
