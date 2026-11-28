namespace Pulse.UI

open System
open System.Globalization
open Pulse.Metrics

/// Text values for the shell. The chart controls receive their arrays
/// imperatively; only the labels go through bindings.
type DashboardVm() =
    inherit ObservableObject()

    let mutable cpuText = "—"
    let mutable memoryText = "—"
    let mutable loadText = "load —"
    let mutable statusText = "waiting for the first sample"
    let mutable fpsText = "— fps"
    let mutable frameText = "p50 —  p95 —  p99 —"
    let mutable runtimeText = "runtime —"
    let mutable runtimeBadge = "JIT"
    let mutable memoryDetail = "wired —  ·  compressed —"
    let mutable coreText = "— cores"
    let mutable startupText = "startup —"
    let mutable networkText = "network —"
    let mutable storageText = "storage —"
    let mutable pauseText = "LIVE"
    let mutable proofKeys = ""
    let mutable proofValues = "Runtime facts are collected after the first frame."
    let mutable proofHero = "—"
    let mutable siliconHero = "—"
    let mutable siliconText = "— cores"

    member this.CpuText
        with get () = cpuText
        and set value =
            if not (String.Equals(cpuText, value, StringComparison.Ordinal)) then
                cpuText <- value
                this.OnPropertyChanged "CpuText"

    member this.MemoryText
        with get () = memoryText
        and set value =
            if not (String.Equals(memoryText, value, StringComparison.Ordinal)) then
                memoryText <- value
                this.OnPropertyChanged "MemoryText"

    member this.LoadText
        with get () = loadText
        and set value =
            if not (String.Equals(loadText, value, StringComparison.Ordinal)) then
                loadText <- value
                this.OnPropertyChanged "LoadText"

    member this.StatusText
        with get () = statusText
        and set value =
            if not (String.Equals(statusText, value, StringComparison.Ordinal)) then
                statusText <- value
                this.OnPropertyChanged "StatusText"

    member this.FpsText
        with get () = fpsText
        and set value =
            if not (String.Equals(fpsText, value, StringComparison.Ordinal)) then
                fpsText <- value
                this.OnPropertyChanged "FpsText"

    member this.FrameText
        with get () = frameText
        and set value =
            if not (String.Equals(frameText, value, StringComparison.Ordinal)) then
                frameText <- value
                this.OnPropertyChanged "FrameText"

    member this.RuntimeText
        with get () = runtimeText
        and set value =
            if not (String.Equals(runtimeText, value, StringComparison.Ordinal)) then
                runtimeText <- value
                this.OnPropertyChanged "RuntimeText"

    member this.RuntimeBadge
        with get () = runtimeBadge
        and set value =
            if not (String.Equals(runtimeBadge, value, StringComparison.Ordinal)) then
                runtimeBadge <- value
                this.OnPropertyChanged "RuntimeBadge"

    member this.MemoryDetail
        with get () = memoryDetail
        and set value =
            if not (String.Equals(memoryDetail, value, StringComparison.Ordinal)) then
                memoryDetail <- value
                this.OnPropertyChanged "MemoryDetail"

    member this.CoreText
        with get () = coreText
        and set value =
            if not (String.Equals(coreText, value, StringComparison.Ordinal)) then
                coreText <- value
                this.OnPropertyChanged "CoreText"

    member this.SiliconText
        with get () = siliconText
        and set value =
            if not (String.Equals(siliconText, value, StringComparison.Ordinal)) then
                siliconText <- value
                this.OnPropertyChanged "SiliconText"

    member this.StartupText
        with get () = startupText
        and set value =
            if not (String.Equals(startupText, value, StringComparison.Ordinal)) then
                startupText <- value
                this.OnPropertyChanged "StartupText"

    member this.NetworkText
        with get () = networkText
        and set value =
            if not (String.Equals(networkText, value, StringComparison.Ordinal)) then
                networkText <- value
                this.OnPropertyChanged "NetworkText"

    member this.StorageText
        with get () = storageText
        and set value =
            if not (String.Equals(storageText, value, StringComparison.Ordinal)) then
                storageText <- value
                this.OnPropertyChanged "StorageText"

    member this.PauseText
        with get () = pauseText
        and set value =
            if not (String.Equals(pauseText, value, StringComparison.Ordinal)) then
                pauseText <- value
                this.OnPropertyChanged "PauseText"

    member this.ProofKeys
        with get () = proofKeys
        and set value =
            if not (String.Equals(proofKeys, value, StringComparison.Ordinal)) then
                proofKeys <- value
                this.OnPropertyChanged "ProofKeys"

    member this.ProofValues
        with get () = proofValues
        and set value =
            if not (String.Equals(proofValues, value, StringComparison.Ordinal)) then
                proofValues <- value
                this.OnPropertyChanged "ProofValues"

    member this.ProofHero
        with get () = proofHero
        and set value =
            if not (String.Equals(proofHero, value, StringComparison.Ordinal)) then
                proofHero <- value
                this.OnPropertyChanged "ProofHero"

    member this.SiliconHero
        with get () = siliconHero
        and set value =
            if not (String.Equals(siliconHero, value, StringComparison.Ordinal)) then
                siliconHero <- value
                this.OnPropertyChanged "SiliconHero"

    member this.Apply(snapshot: Snapshot) =
        let memory = snapshot.Memory
        let used = max 0L<B> (memory.TotalBytes - memory.FreeBytes - memory.InactiveBytes)

        this.CpuText <- Format.percent snapshot.Cpu.Total
        this.MemoryText <- String.Format(CultureInfo.InvariantCulture, "{0} / {1}", Format.bytes used, Format.bytes memory.TotalBytes)
        this.LoadText <- String.Format(CultureInfo.InvariantCulture, "load {0:F2}  {1:F2}  {2:F2}", snapshot.Load1, snapshot.Load5, snapshot.Load15)
        this.MemoryDetail <-
            String.Format(
                CultureInfo.InvariantCulture,
                "wired {0}  ·  compressed {1}",
                Format.bytes memory.WiredBytes,
                Format.bytes memory.CompressedBytes
            )
        this.CoreText <-
            if snapshot.Topology.EfficiencyCores > 0 then
                String.Format(
                    CultureInfo.InvariantCulture,
                    "{0} P + {1} E",
                    snapshot.Topology.PerformanceCores,
                    snapshot.Topology.EfficiencyCores
                )
            else
                String.Format(CultureInfo.InvariantCulture, "{0} cores", snapshot.Cpu.PerCore.Length)
        this.SiliconHero <- Format.percent snapshot.Cpu.Total
        this.SiliconText <-
            String.Format(
                CultureInfo.InvariantCulture,
                "{0} cores · {1} · {2} total",
                snapshot.Cpu.PerCore.Length,
                this.CoreText,
                Format.percent snapshot.Cpu.Total
            )
        this.NetworkText <-
            String.Format(
                CultureInfo.InvariantCulture,
                "↓ {0}   ↑ {1}",
                Format.rate snapshot.Network.ReceiveBytesPerSecond,
                Format.rate snapshot.Network.TransmitBytesPerSecond
            )
        this.StorageText <-
            String.Format(
                CultureInfo.InvariantCulture,
                "storage {0} free / {1}",
                Format.bytes snapshot.Storage.FreeBytes,
                Format.bytes snapshot.Storage.TotalBytes
            )
        this.StatusText <-
            String.Format(
                CultureInfo.InvariantCulture,
                "RSS {0} · last sample {1}",
                Format.bytes snapshot.ProcessRssBytes,
                snapshot.CapturedAt.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            )
